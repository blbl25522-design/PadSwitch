using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace PadSwitch
{
    // Runs the whole engine without real pads: a virtual PS4 pad with its own product id
    // stands in for a physical one. Leaves HidHide and the user's saved settings alone.
    internal static class EngineTest
    {
        [DllImport("xinput1_4.dll")] private static extern int XInputGetState(uint index, byte[] state);
        [DllImport("xinput1_4.dll")] private static extern int XInputSetState(uint index, ref uint motors);
        private const ushort TestProduct = 0x09CC;
        private static readonly StringBuilder Log = new StringBuilder();
        private static int failed;

        private static void Check(string name, bool ok, string note)
        {
            if (!ok) failed++;
            Log.AppendLine((ok ? "PASS  " : "FAIL  ") + name + (note.Length > 0 ? "  [" + note + "]" : ""));
        }

        private static bool Until(Func<bool> test, int ms)
        {
            DateTime end = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < end) { if (test()) return true; Thread.Sleep(20); }
            return test();
        }

        // Slots where the given buttons (XInput bits) show up right now.
        private static int SlotWith(ushort buttons)
        {
            for (uint i = 0; i < 4; i++)
            {
                byte[] s = new byte[16];
                if (XInputGetState(i, s) == 0 && BitConverter.ToUInt16(s, 4) == buttons) return (int)i;
            }
            return -1;
        }

        private static int Connected()
        {
            int n = 0;
            for (uint i = 0; i < 4; i++) if (XInputGetState(i, new byte[16]) == 0) n++;
            return n;
        }

        // Motion round trip: a virtual PS4 pad gets known gyro and accelerometer values
        // through the extended report, and SDL must read the same values back.
        public static bool MotionRoundTrip(VigemBus bus, out string note)
        {
            note = "";
            Sdl.Start();
            try
            {
                HashSet<uint> before = new HashSet<uint>(Sdl.Gamepads());
                using (VirtualPad pad = bus.Plug(PadMode.Ps4, TestProduct))
                {
                    Motion m = new Motion { GX = 1600, GY = -3200, GZ = 4800, AX = 820, AY = 8192, AZ = -1640 };
                    PadState cross = new PadState();
                    cross.Buttons = 1u << 0;
                    Thread.Sleep(500);
                    int sent = pad.Submit(cross, m, 70);
                    if (sent != 0) { note = "extended report refused, code " + sent; return false; }
                    uint id = 0;
                    Until(delegate { Sdl.SDL_UpdateGamepads(); id = Sdl.Gamepads().FirstOrDefault(i => !before.Contains(i)); return id != 0; }, 8000);
                    if (id == 0) { note = "virtual pad not seen"; return false; }
                    IntPtr h = Sdl.SDL_OpenGamepad(id);
                    bool has = Sdl.EnableMotion(h);
                    float[] g = new float[3], a = new float[3];
                    Motion back = new Motion();
                    bool same = Until(delegate
                    {
                        pad.Submit(cross, m, 70);
                        Sdl.SDL_UpdateGamepads();
                        Sdl.ReadMotionRaw(h, g, a);
                        back = Motion.FromSdl(g, a);
                        return Math.Abs(back.GX - m.GX) <= 40 && Math.Abs(back.GY - m.GY) <= 40 && Math.Abs(back.GZ - m.GZ) <= 40
                            && Math.Abs(back.AX - m.AX) <= 80 && Math.Abs(back.AY - m.AY) <= 80 && Math.Abs(back.AZ - m.AZ) <= 80;
                    }, 3000);
                    bool button = Sdl.SDL_GetGamepadButton(h, 0);
                    note = "has gyro " + has + ", cross " + button + ", sdl gyro " + g[0].ToString("0.000") + " " + g[1].ToString("0.000") + " " + g[2].ToString("0.000")
                        + " accel " + a[0].ToString("0.00") + " " + a[1].ToString("0.00") + " " + a[2].ToString("0.00")
                        + " -> " + back.GX + " " + back.GY + " " + back.GZ + " / " + back.AX + " " + back.AY + " " + back.AZ;
                    Sdl.SDL_CloseGamepad(h);
                    return has && same && button;
                }
            }
            finally { Sdl.SDL_Quit(); }
        }

        public static int GyroProbe(string output)
        {
            try
            {
                using (VigemBus bus = new VigemBus())
                {
                    string note;
                    Check("Gyro and accelerometer reach a virtual PS4 pad and read back the same", MotionRoundTrip(bus, out note), note);
                }
            }
            catch (Exception e) { Check("Unexpected error", false, e.ToString()); }
            return Finish(output);
        }

        public static int Run(string output)
        {
            VigemBus bus = null;
            VirtualPad source = null;
            Engine engine = null;
            try
            {
                Settings();
                Log.AppendLine("XInput pads before test: " + Connected());
                bus = new VigemBus();
                source = bus.Plug(PadMode.Ps4, TestProduct);
                source.Submit(new PadState());
                engine = new Engine();
                engine.UseSavedCalibration = false;
                engine.TestSource = path => path.IndexOf("PID_09CC", StringComparison.OrdinalIgnoreCase) >= 0;
                engine.Start();
                PadInfo pad = null;
                Until(delegate { pad = engine.Snapshot.FirstOrDefault(p => p.CanConvert && p.Type == 5); return pad != null; }, 8000);
                Check("Engine finds the stand-in pad", pad != null, engine.Error);
                if (pad == null) return Finish(output);
                uint id = pad.Id;

                // Green card indicator
                PadState cross = new PadState();
                cross.Buttons = 1u << 0;
                source.Submit(cross);
                bool lit = Until(delegate { return (engine.LiveInputs(id) & 1u) != 0; }, 2000);
                source.Submit(new PadState());
                bool off = Until(delegate { return engine.LiveInputs(id) == 0; }, 2000);
                Check("Pressed button lights the card, release clears it", lit && off, "");
                PadState l2 = new PadState();
                l2.LT = 32767;
                source.Submit(l2);
                Check("Trigger also lights the card", Until(delegate { return (engine.LiveInputs(id) & (1u << Remap.LT)) != 0; }, 2000), "");
                source.Submit(new PadState());

                // Remap reaches the game through the converted pad
                int before = Connected();
                Remap swap = new Remap();
                swap.Target[0] = 1; swap.Target[1] = 0;
                engine.SetRemap(id, swap);
                engine.SetMode(id, PadMode.Xbox);
                bool converted = Until(delegate { PadInfo p = engine.Snapshot.FirstOrDefault(x => x.Id == id); return p != null && p.Converted && p.Remap != null; }, 4000);
                Check("Remapped PS4 pad is converted to Xbox", converted, engine.Error);
                bool slot = Until(delegate { return Connected() > before; }, 5000);
                if (!slot) Log.AppendLine("SKIP  remap and rumble through XInput: no free XInput slot");
                else
                {
                    source.Submit(cross);
                    int b = -1;
                    bool gotB = Until(delegate { b = SlotWith(0x2000); return b >= 0; }, 3000); // XInput B
                    Check("Cross arrives in the game as B after swapping A and B", gotB, "slot " + b);
                    source.Submit(new PadState());
                    if (gotB)
                    {
                        // Game rumble on the converted pad must reach the source pad
                        uint motors = 0x80004000;
                        XInputSetState((uint)b, ref motors);
                        bool felt = Until(delegate { return source.Rumble != 0; }, 3000);
                        Check("Game rumble reaches the pad", felt, "0x" + source.Rumble.ToString("X4"));
                        motors = 0;
                        XInputSetState((uint)b, ref motors);
                        Check("Rumble stops when the game stops it", Until(delegate { return source.Rumble == 0; }, 3000), "0x" + source.Rumble.ToString("X4"));

                        // Rumble turned off in the pad's settings: the game's rumble is dropped
                        engine.SetOptions(id, new PadOptions { Rumble = 0 });
                        Thread.Sleep(200);
                        motors = 0xFFFFFFFF;
                        XInputSetState((uint)b, ref motors);
                        // Watch the whole time: a rumble that came and went would also be a failure.
                        int seen = 0;
                        Until(delegate { seen |= source.Rumble; return false; }, 1200);
                        Check("Rumble off in settings keeps the pad still", seen == 0, "0x" + seen.ToString("X4"));
                        // Half strength: a game rumble of 0xC0 reaches the pad as about 0x60
                        engine.SetOptions(id, new PadOptions { Rumble = 50 });
                        Thread.Sleep(200);
                        motors = 0xC000C000;
                        XInputSetState((uint)b, ref motors);
                        int felt50 = 0;
                        bool weaker = Until(delegate { felt50 = source.Rumble; return felt50 != 0; }, 3000);
                        int big = felt50 >> 8, small = felt50 & 255;
                        // Either the game's earlier 0xFF rumble re-sent at half (0x7F) or the new 0xC0 at half (0x60).
                        Func<int, bool> half = v => (v >= 0x58 && v <= 0x62) || (v >= 0x7A && v <= 0x82);
                        Check("Half strength halves the rumble", weaker && half(big) && half(small), "0x" + felt50.ToString("X4"));
                        motors = 0;
                        XInputSetState((uint)b, ref motors);
                        Until(delegate { return source.Rumble == 0; }, 3000);
                        engine.SetOptions(id, new PadOptions());
                        PadInfo after = null;
                        Until(delegate { after = engine.Snapshot.FirstOrDefault(x => x.Id == id); return after != null && after.HasLight; }, 2000);
                        Check("PlayStation pad offers light control", after != null && after.HasLight, "");
                    }

                    // Short drop of the source: the converted pad stays for a few seconds
                    source.Dispose();
                    source = null;
                    Thread.Sleep(1500);
                    Check("Converted pad survives a short disconnect", Connected() > before, "");
                    Check("Converted pad goes after the grace period", Until(delegate { return Connected() == before; }, 7000), "");
                }
                engine.SetMode(id, PadMode.Original);
                Until(delegate { PadInfo p = engine.Snapshot.FirstOrDefault(x => x.Id == id); return p == null || !p.Converted; }, 3000);

                // ViGEmBus not running: the chosen type stays, and applies once it is back
                if (source == null) { source = bus.Plug(PadMode.Ps4, TestProduct); source.Submit(new PadState()); }
                PadInfo again = null;
                Until(delegate { again = engine.Snapshot.FirstOrDefault(p => p.CanConvert && p.Type == 5); return again != null; }, 8000);
                if (again != null)
                {
                    // The re-plugged stand-in gets its old id back, so its saved Xbox choice applies: undo that first.
                    engine.SetRemap(again.Id, null);
                    engine.SetMode(again.Id, PadMode.Original);
                    Until(delegate { PadInfo p = engine.Snapshot.FirstOrDefault(x => x.Id == again.Id); return p != null && !p.Converted; }, 3000);
                    VigemBus.TestMissing = true;
                    engine.SetMode(again.Id, PadMode.Xbox);
                    PadInfo waiting = null;
                    bool kept = Until(delegate { waiting = engine.Snapshot.FirstOrDefault(x => x.Id == again.Id);
                        return waiting != null && waiting.Mode == PadMode.Xbox && !waiting.Converted && waiting.Note.Contains("ViGEmBus"); }, 3000);
                    Check("Without ViGEmBus the Xbox choice is kept and explained", kept, waiting == null ? "" : waiting.Mode + " | converted " + waiting.Converted + " | " + waiting.Note + " | " + engine.Error);
                    VigemBus.TestMissing = false;
                    bool applied = Until(delegate { PadInfo p = engine.Snapshot.FirstOrDefault(x => x.Id == again.Id); return p != null && p.Converted && p.Note.Length == 0; }, 9000);
                    Check("Once ViGEmBus is back the Xbox choice applies by itself", applied, "");
                    engine.SetMode(again.Id, PadMode.Original);
                }

                // Brawlhalla profile and motion: two stand-ins become PS4 pads with their own ids,
                // and the gyro of a stand-in reaches its converted pad.
                if (source == null) { source = bus.Plug(PadMode.Ps4, TestProduct); source.Submit(new PadState()); }
                using (VirtualPad second = bus.Plug(PadMode.Ps4, TestProduct))
                {
                    second.Submit(new PadState());
                    Until(delegate { return engine.Snapshot.Count(p => p.CanConvert && p.Type == 5) >= 2; }, 8000);
                    List<PadInfo> two = engine.Snapshot.Where(p => p.CanConvert && p.Type == 5).ToList();
                    Check("Stand-ins report a gyro", two.Count >= 2 && two.All(p => p.HasMotion), string.Join(", ", two.Select(p => p.Id + ":" + p.HasMotion).ToArray()));
                    foreach (PadInfo p in two) { engine.SetRemap(p.Id, null); engine.SetOptions(p.Id, new PadOptions()); }
                    engine.ApplyProfile(PadProfile.Brawlhalla());
                    bool both = Until(delegate { return engine.Snapshot.Count(p => p.Converted && p.Mode == PadMode.Ps4) >= 2; }, 6000);
                    List<string> ids = null;
                    bool own = Until(delegate { ids = HidPaths("vid_054c&pid_05c4").Concat(HidPaths("vid_054c&pid_05c5")).ToList(); return HidPaths("vid_054c&pid_05c4").Count > 0 && HidPaths("vid_054c&pid_05c5").Count > 0; }, 5000);
                    Check("Brawlhalla profile: every pad becomes PS4 with its own product id (05C4, 05C5)", both && own && engine.Profile == PadProfile.BrawlhallaId,
                        "converted " + engine.Snapshot.Count(p => p.Converted) + ", hid " + (ids == null ? 0 : ids.Count));

                    // Which converted pad belongs to which stand-in is not fixed (and a real pad may be
                    // converted too), so look at every converted PS4 pad: one must carry the turn.
                    Motion turn = new Motion { GX = 1600, GY = -3200, GZ = 4800, AX = 820, AY = 8192, AZ = -1640 };
                    List<byte[]> got = null;
                    Func<List<byte[]>> reports = delegate
                    {
                        source.Submit(new PadState(), turn, 80); second.Submit(new PadState(), turn, 80);
                        List<byte[]> all = new List<byte[]>();
                        for (ushort pid = 0x05C4; pid <= 0x05C7; pid++)
                            foreach (string path in HidPaths("vid_054c&pid_" + pid.ToString("x4")))
                            {
                                byte[] r = LatestReport(path, 250);
                                if (r != null) all.Add(r);
                            }
                        return all;
                    };
                    bool arrived = Until(delegate { got = reports(); return got.Count(r => Near(r, turn, 60)) >= 2; }, 6000);
                    Check("Gyro and accelerometer reach the converted PS4 pads", arrived, got == null ? "no report" : string.Join(" / ", got.Select(ReportText).ToArray()));
                    // Motion off in the pad's settings: the converted pads' sensors rest.
                    foreach (PadInfo p in two) engine.SetOptions(p.Id, new PadOptions { Motion = false });
                    bool still = Until(delegate { got = reports(); return got.Count(r => Near(r, Motion.Still, 60)) >= 2 && !got.Any(r => Near(r, turn, 60)); }, 6000);
                    Check("Motion off keeps the converted pads' sensors at rest", still, got == null ? "no report" : string.Join(" / ", got.Select(ReportText).ToArray()));
                    foreach (PadInfo p in two) engine.SetOptions(p.Id, new PadOptions());

                    // Pause: virtual pads go (nothing would stay hidden); Resume brings the setup back.
                    engine.SetPaused(true);
                    bool gone = Until(delegate { return engine.Snapshot.All(p => !p.Converted) && HidPaths("vid_054c&pid_05c5").Count == 0; }, 6000);
                    engine.SetPaused(false);
                    bool back = Until(delegate { return engine.Snapshot.Count(p => p.Converted) >= 2 && HidPaths("vid_054c&pid_05c5").Count > 0; }, 6000);
                    Check("Pause removes the virtual pads, Resume brings them back", gone && back, "gone " + gone + ", back " + back);

                    // A pad button combination fires its profile shortcut, also with the window in the background.
                    uint fired = 0, combo = (1u << 5) | (1u << 11); // Home/PS + up
                    engine.ComboPressed += delegate(uint c) { fired = c; };
                    engine.SetCombos(new[] { combo });
                    PadState hold = new PadState();
                    hold.Buttons = 1u << 5;
                    source.Submit(hold);
                    Thread.Sleep(150);
                    bool early = fired != 0;
                    hold.Buttons = combo;
                    source.Submit(hold);
                    bool firedOk = Until(delegate { return fired == combo; }, 3000);
                    source.Submit(new PadState());
                    engine.CombosOff = true;
                    fired = 0;
                    Thread.Sleep(100);
                    source.Submit(hold);
                    Thread.Sleep(300);
                    bool muted = fired == 0;
                    source.Submit(new PadState());
                    engine.CombosOff = false;
                    engine.SetCombos(new uint[0]);
                    Check("Holding a pad button combination fires its shortcut (not one button alone, not while recording)", firedOk && !early && muted, "fired " + firedOk + ", early " + early + ", muted " + muted);
                    foreach (PadInfo p in two) engine.SetOptions(p.Id, new PadOptions());
                    // Live motion for the settings window's motion test.
                    float[] live = null;
                    bool liveOk = Until(delegate
                    {
                        source.Submit(new PadState(), turn, 80); second.Submit(new PadState(), turn, 80);
                        live = engine.LiveMotion(two[0].Id);
                        return live != null && Math.Abs(live[0] - 1.705f) < 0.1f && Math.Abs(live[4] - 10.0f) < 0.3f;
                    }, 3000);
                    Check("Settings window can show the pad's live motion", liveOk, live == null ? "none" : live[0].ToString("0.000") + " " + live[4].ToString("0.00"));

                    // Shortcut pressed twice: on, then back to the setup from before.
                    engine.ApplyProfile(PadProfile.All(PadMode.Xbox), true);
                    bool xOn = Until(delegate { return engine.Profile == PadProfile.XboxId && engine.Snapshot.Count(p => p.Converted && p.Mode == PadMode.Xbox) >= 2; }, 6000);
                    engine.RevertProfile();
                    bool backToBrawl = Until(delegate { return engine.Profile == PadProfile.BrawlhallaId && engine.UniqueIds
                        && engine.Snapshot.Count(p => p.Converted && p.Mode == PadMode.Ps4) >= 2; }, 6000);
                    engine.RevertProfile();
                    bool allOff = Until(delegate { return engine.Profile == PadProfile.OriginalId && engine.Snapshot.All(p => !p.Converted); }, 6000);
                    Check("Shortcut again turns its profile off: back to the setup before, else all original", xOn && backToBrawl && allOff,
                        "on " + xOn + ", back " + backToBrawl + ", off " + allOff);
                    engine.ApplyProfile(PadProfile.All(PadMode.Original));
                    Check("All original: the converted pads go", Until(delegate { return engine.Snapshot.All(p => !p.Converted) && HidPaths("vid_054c&pid_05c5").Count == 0; }, 6000), "");
                }
            }
            catch (Exception e) { Check("Unexpected error", false, e.ToString()); }
            finally
            {
                if (engine != null) engine.Dispose();
                if (source != null) source.Dispose();
                if (bus != null) bus.Dispose();
            }
            return Finish(output);
        }


        // ------------------------------------------------ reading a pad's HID reports directly
        [DllImport("hid.dll")] private static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("setupapi.dll", SetLastError = true)] private static extern IntPtr SetupDiGetClassDevsW(ref Guid g, IntPtr e, IntPtr w, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)] private static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr dev, ref Guid g, uint index, ref IfData data);
        [DllImport("setupapi.dll", SetLastError = true)] private static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr set, ref IfData data, IntPtr detail, int size, out int needed, IntPtr dev);
        [DllImport("setupapi.dll")] private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [StructLayout(LayoutKind.Sequential)] private struct IfData { public int Size; public Guid Guid; public int Flags; public IntPtr Reserved; }

        private static List<string> HidPaths(string match)
        {
            List<string> found = new List<string>();
            Guid g;
            HidD_GetHidGuid(out g);
            IntPtr set = SetupDiGetClassDevsW(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (set == new IntPtr(-1)) return found;
            try
            {
                IfData d = new IfData();
                d.Size = Marshal.SizeOf(typeof(IfData));
                for (uint i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d); i++)
                {
                    int needed;
                    SetupDiGetDeviceInterfaceDetailW(set, ref d, IntPtr.Zero, 0, out needed, IntPtr.Zero);
                    if (needed <= 0) continue;
                    IntPtr detail = Marshal.AllocHGlobal(needed);
                    try
                    {
                        Marshal.WriteInt32(detail, 8);
                        if (!SetupDiGetDeviceInterfaceDetailW(set, ref d, detail, needed, out needed, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(IntPtr.Add(detail, 4));
                        if (path.IndexOf(match, StringComparison.OrdinalIgnoreCase) >= 0) found.Add(path);
                    }
                    finally { Marshal.FreeHGlobal(detail); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return found;
        }

        // The newest input report the pad sent within the time, or null.
        private static byte[] LatestReport(string path, int ms)
        {
            byte[] last = null;
            try
            {
                using (FileStream f = new FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle(
                    CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero), true), FileAccess.ReadWrite, 64, true))
                {
                    DateTime end = DateTime.UtcNow.AddMilliseconds(ms);
                    while (DateTime.UtcNow < end)
                    {
                        byte[] buf = new byte[64];
                        IAsyncResult r = f.BeginRead(buf, 0, 64, null, null);
                        if (!r.AsyncWaitHandle.WaitOne(Math.Max(1, (int)(end - DateTime.UtcNow).TotalMilliseconds))) break;
                        if (f.EndRead(r) >= 25 && buf[0] == 0x01) last = buf;
                    }
                }
            }
            catch (Exception) { }
            return last;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr CreateFileW(string n, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr t);

        // HID report: id byte, then the DS4 report; motion at 13..24.
        private static bool Near(byte[] r, Motion m, int tolerance)
        {
            short[] want = { m.GX, m.GY, m.GZ, m.AX, m.AY, m.AZ };
            for (int i = 0; i < 6; i++) if (Math.Abs(BitConverter.ToInt16(r, 13 + i * 2) - want[i]) > tolerance) return false;
            return true;
        }

        private static string ReportText(byte[] r)
        {
            StringBuilder b = new StringBuilder("motion");
            for (int i = 0; i < 6; i++) b.Append(" " + BitConverter.ToInt16(r, 13 + i * 2));
            return b.ToString();
        }

        // The language line must not wipe the saved modes or the hide option, and back.
        private static void Settings()
        {
            string real = SettingsStore.File_;
            string temp = Path.Combine(Path.GetTempPath(), "padswitch-settings-test.txt");
            bool english = L.English;
            try
            {
                if (File.Exists(temp)) File.Delete(temp);
                SettingsStore.File_ = temp;
                Check("No settings file: hiding on, Arabic", SettingsStore.LoadHide() && !SettingsStore.LoadEnglish(), "");
                Dictionary<string, PadMode> modes = new Dictionary<string, PadMode>();
                modes["HID\\X\\1"] = PadMode.Ps4;
                L.English = false;
                SettingsStore.Save(false, modes);
                SettingsStore.SaveEnglish(true);
                Check("Language saved without losing modes and hide", SettingsStore.LoadEnglish() && !SettingsStore.LoadHide()
                    && SettingsStore.LoadModes().ContainsKey("HID\\X\\1"), File.ReadAllText(temp).Replace("\r\n", " | "));
                L.English = true;
                SettingsStore.Save(false, modes);
                Check("Engine save keeps the language", SettingsStore.LoadEnglish(), "");
            }
            finally
            {
                SettingsStore.File_ = real;
                L.English = english;
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        // Opens the real window, switches the language both ways and closes it.
        public static int Window(string output)
        {
            bool startEnglish = L.English, startDark = Theme.Dark;
            string savedTheme = SettingsStore.LoadValue("theme");
            byte[] savedFile = File.Exists(SettingsStore.File_) ? File.ReadAllBytes(SettingsStore.File_) : null;
            try
            {
                using (MainForm f = new MainForm())
                {
                    f.Shown += delegate
                    {
                        f.BeginInvoke((Action)delegate
                        {
                            try
                            {
                                Application.DoEvents();
                                Func<string, Button> find = text => All(f).OfType<Button>().FirstOrDefault(b => b.Text == text);
                                Button toEnglish = find(startEnglish ? "AR" : "EN");
                                Check("AR / EN switch is at the top", toEnglish != null && find("AR") != null && find("EN") != null, "");
                                if (toEnglish != null)
                                {
                                    toEnglish.PerformClick();
                                    Application.DoEvents();
                                    bool switched = L.English != startEnglish && All(f).OfType<Button>().Any(b => b.Text.StartsWith(L.English ? "Profile:" : "البروفايل:"))
                                        && f.RightToLeft == (L.English ? RightToLeft.No : RightToLeft.Yes);
                                    Check("Window switches language and direction", switched, "");
                                    Button back = find(startEnglish ? "EN" : "AR");
                                    if (back != null) back.PerformClick();
                                    Application.DoEvents();
                                    Check("Window switches back", L.English == startEnglish && All(f).OfType<Button>().Any(b => b.Text.StartsWith(startEnglish ? "Profile:" : "البروفايل:")), "");
                                }
                                // Light and dark mode
                                Color darkBack = f.BackColor;
                                Button other = find(startDark ? "☀" : "☾");
                                Check("Sun / moon switch is at the top", other != null && find("☀") != null && find("☾") != null, "");
                                if (other != null)
                                {
                                    other.PerformClick();
                                    Application.DoEvents();
                                    Check("Window switches theme", Theme.Dark != startDark && f.BackColor != darkBack && f.BackColor == Theme.Back, "");
                                    Button again = find(startDark ? "☾" : "☀");
                                    if (again != null) again.PerformClick();
                                    Application.DoEvents();
                                    Check("Window switches theme back", Theme.Dark == startDark && f.BackColor == darkBack, "");
                                }
                                // Without HidHide: the box says so, and ticking it offers the download page
                                bool asked = false; int opened = 0;
                                f.AskDownload = delegate { asked = true; return true; };
                                f.OpenDownloadPage = delegate { opened++; };
                                HidHide.TestMissing = true;
                                Button lang = find(L.English ? "AR" : "EN");
                                lang.PerformClick(); Application.DoEvents();               // rebuilds the window
                                find(L.English ? "AR" : "EN").PerformClick(); Application.DoEvents();
                                CheckBox box = All(f).OfType<CheckBox>().FirstOrDefault(c => c.Text.Contains("HidHide"));
                                LinkLabel link = All(f).OfType<LinkLabel>().FirstOrDefault();
                                Check("Hide box says HidHide is needed, with a download link", box != null && !box.Checked && link != null, box == null ? "" : box.Text);
                                if (box != null)
                                {
                                    box.Checked = true;
                                    Application.DoEvents();
                                    Check("Ticking it without HidHide offers the download and stays off", asked && opened == 1 && !box.Checked, "");
                                }
                                if (link != null)
                                {
                                    typeof(LinkLabel).GetMethod("OnLinkClicked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                                        .Invoke(link, new object[] { new LinkLabelLinkClickedEventArgs(link.Links.Count > 0 ? link.Links[0] : null) });
                                    Check("Download link opens the page", opened == 2, "");
                                }
                                HidHide.TestMissing = false;
                                find(L.English ? "AR" : "EN").PerformClick(); Application.DoEvents();
                                find(L.English ? "AR" : "EN").PerformClick(); Application.DoEvents();
                                Check("With HidHide installed there is no download link", !All(f).OfType<LinkLabel>().Any(), "");
                            }
                            catch (Exception e) { Check("Window error", false, e.ToString()); }
                            f.Close();
                        });
                    };
                    Application.Run(f);
                }
                Check("Saved language is unchanged afterwards", SettingsStore.LoadEnglish() == startEnglish, "");
            }
            catch (Exception e) { Check("Unexpected error", false, e.ToString()); }
            finally
            {
                if (SettingsStore.LoadEnglish() != startEnglish) SettingsStore.SaveEnglish(startEnglish);
                if (SettingsStore.LoadValue("theme") != savedTheme) SettingsStore.SaveValue("theme", savedTheme.Length > 0 ? savedTheme : "dark");
                // Put the user's settings file back exactly as it was.
                if (savedFile != null) File.WriteAllBytes(SettingsStore.File_, savedFile);
            }
            return Finish(output);
        }

        private static IEnumerable<Control> All(Control c)
        {
            foreach (Control child in c.Controls)
            {
                yield return child;
                foreach (Control d in All(child)) yield return d;
            }
        }

        // ---- Hidden pads come back after a forced close -------------------------------
        private const string CliPath = @"C:\Program Files\Nefarius Software Solutions\HidHide\x64\HidHideCLI.exe";

        private static string Cli(string args)
        {
            System.Diagnostics.ProcessStartInfo i = new System.Diagnostics.ProcessStartInfo(CliPath, args);
            i.UseShellExecute = false; i.CreateNoWindow = true; i.RedirectStandardOutput = true;
            using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(i)) { string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(); return o; }
        }

        // Child: behaves like the real app (safety net on), hides a stand-in pad, then waits to be killed.
        public static int CrashChild(string ready)
        {
            VigemBus bus = new VigemBus();
            VirtualPad source = bus.Plug(PadMode.Ps4, TestProduct);
            source.Submit(new PadState());
            HidHide.Guard = true;
            Engine engine = new Engine();
            engine.UseSavedCalibration = false;
            engine.TestSource = path => path.IndexOf("PID_09CC", StringComparison.OrdinalIgnoreCase) >= 0;
            engine.Start();
            PadInfo pad = null;
            Until(delegate { pad = engine.Snapshot.FirstOrDefault(p => p.CanConvert && p.Type == 5); return pad != null; }, 8000);
            if (pad == null) { File.WriteAllText(ready, "no pad"); return 1; }
            engine.SetHide(true);
            engine.SetMode(pad.Id, PadMode.Xbox);
            bool hidden = Until(delegate { return File.Exists(HidHide.JournalPath) && File.ReadAllText(HidHide.JournalPath).Contains("dev="); }, 10000);
            File.WriteAllText(ready, hidden ? "ready" : "not hidden: " + engine.Error);
            Thread.Sleep(Timeout.Infinite);
            return 0;
        }

        public static int Crash(string output)
        {
            if (!HidHide.Installed) { Log.AppendLine("SKIP  HidHide is not installed"); return Finish(output); }
            if (System.Diagnostics.Process.GetProcessesByName("PadSwitch").Any(x => x.Id != System.Diagnostics.Process.GetCurrentProcess().Id)) { Log.AppendLine("SKIP  close PadSwitch first"); return Finish(output); }
            string exe = Application.ExecutablePath;
            string before = Cli("--cloak-state --dev-list --app-list");
            for (int round = 0; round < 2; round++)
            {
                bool viaScript = round == 0;
                string ready = Path.Combine(Path.GetTempPath(), "padswitch-crash-ready.txt");
                if (File.Exists(ready)) File.Delete(ready);
                System.Diagnostics.Process child = System.Diagnostics.Process.Start(exe, "--crash-child \"" + ready + "\"");
                bool ok = Until(delegate { return File.Exists(ready) && new FileInfo(ready).Length > 0; }, 25000);
                string state = ok ? File.ReadAllText(ready) : "timeout";
                Check((viaScript ? "Script" : "Watchdog") + " round: child hid the pad", state == "ready", state);
                if (state != "ready") { try { child.Kill(); } catch (Exception) { } continue; }
                // The journal is written before HidHide is asked, so wait for the hiding itself.
                string during = "";
                DateTime hideStart = DateTime.Now;
                Until(delegate { during = Cli("--dev-list"); return during.Contains("--dev-hide"); }, 30000);
                Log.AppendLine("      hidden after " + (int)(DateTime.Now - hideStart).TotalMilliseconds + " ms");
                string scriptPath = Path.Combine(Path.GetDirectoryName(HidHide.JournalPath), "restore-hidden-pads.cmd");
                object runOnce = null;
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\RunOnce"))
                    if (k != null) runOnce = k.GetValue("PadSwitchRestore");
                Check((viaScript ? "Script" : "Watchdog") + " round: sign-in restore is armed while hidden", HidHide.SafetyNetPresent && during.Contains("--dev-hide"),
                    "script " + File.Exists(scriptPath) + ", runonce " + (runOnce != null) + ", hidden " + during.Contains("--dev-hide"));
                if (viaScript)
                {
                    // Power cut: no watchdog survives either; Windows runs the script at the next sign-in.
                    foreach (System.Diagnostics.Process w in System.Diagnostics.Process.GetProcessesByName(System.Diagnostics.Process.GetCurrentProcess().ProcessName))
                        if (w.Id != child.Id && w.Id != System.Diagnostics.Process.GetCurrentProcess().Id) try { w.Kill(); w.WaitForExit(3000); } catch (Exception) { }
                }
                child.Kill(); // forced close
                child.WaitForExit(5000);
                if (viaScript)
                {
                    string script = Path.Combine(Path.GetDirectoryName(HidHide.JournalPath), "restore-hidden-pads.cmd");
                    System.Diagnostics.ProcessStartInfo s = new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c \"\"" + script + "\"\"");
                    s.UseShellExecute = false; s.CreateNoWindow = true;
                    using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(s)) p.WaitForExit(20000);
                }
                bool restored = Until(delegate { return !File.Exists(HidHide.JournalPath) && Cli("--cloak-state --dev-list --app-list") == before; }, 20000);
                Check((viaScript ? "Sign-in script" : "Watchdog") + " shows the hidden pad again after a forced close", restored, Cli("--cloak-state --dev-list").Replace("\r\n", " "));
                if (!viaScript) Check("Nothing is left to run at the next sign-in", !HidHide.SafetyNetPresent, "");
                if (!restored) { new HidHide().Recover(); break; }
            }
            return Finish(output);
        }

        private static int Finish(string output)
        {
            Log.AppendLine("FAILED: " + failed);
            File.WriteAllText(output, Log.ToString(), Encoding.UTF8);
            return failed == 0 ? 0 : 1;
        }
    
        // Six virtual Xbox 360 pads hold both triggers; SDL reads them with or without GameInput.
        // Shows which pads still get two separate triggers and what device path each has.
        // Real pads: every Xbox pad buzzes for half a second through its own driver, one after
        // the other, while PadSwitch is in the background. Logs which pads took it.
        public static int RumbleProbe(string output)
        {
            StringBuilder log = new StringBuilder();
            try
            {
                Sdl.Start();
                Thread.Sleep(1500);
                uint[] ids = Sdl.Gamepads();
                log.AppendLine("gamepads " + ids.Length);
                foreach (uint id in ids)
                {
                    string path = Sdl.PathOf(id);
                    string line = Sdl.NameOf(id) + " | ";
                    using (XusbPad x = XusbPad.Open(path))
                    {
                        if (x == null) line += "no xbox driver: " + XusbPad.Why;
                        else
                        {
                            bool on = x.Vibrate(0x90, 0x90);
                            Thread.Sleep(500);
                            bool off = x.Vibrate(0, 0);
                            line += "vibrate " + on + ", stop " + off + " | XInput node " + x.Owner;
                        }
                    }
                    log.AppendLine(line);
                    Thread.Sleep(300);
                }
            }
            catch (Exception e) { log.AppendLine("ERROR " + e); }
            File.WriteAllText(output, log.ToString(), Encoding.UTF8);
            return 0;
        }

        public static int TriggerProbe(string output, bool gameInput)
        {
            StringBuilder log = new StringBuilder();
            List<VirtualPad> made = new List<VirtualPad>();
            try
            {
                using (VigemBus bus = new VigemBus())
                {
                    for (int i = 0; i < 6; i++) made.Add(bus.Plug(PadMode.Xbox));
                    PadState both = new PadState { LT = 32767, RT = 20000, Buttons = 1 };
                    Thread.Sleep(2500);
                    foreach (VirtualPad v in made) v.Submit(both);
                    Sdl.GameInput = gameInput;
                    Sdl.Start();
                    Thread.Sleep(2500);
                    foreach (VirtualPad v in made) v.Submit(both);
                    Thread.Sleep(500);
                    uint[] ids = Sdl.Gamepads();
                    log.AppendLine("GameInput " + gameInput + " | gamepads " + ids.Length + " | submit " + made[0].Submit(both));
                    IntPtr[] open = ids.Select(i => Sdl.SDL_OpenGamepad(i)).ToArray();
                    // Each pad holds its own values: LX tells SDL's reading which virtual pad it is.
                    for (int k = 0; k < 60; k++)
                    {
                        for (int v = 0; v < made.Count; v++)
                            made[v].Submit(new PadState { LX = (short)(v * 5000 + (k % 2)), LT = (short)(2000 + v * 5000), RT = (short)(31000 - v * 5000), Buttons = 1u << v });
                        Thread.Sleep(30);
                        Sdl.SDL_UpdateGamepads();
                    }
                    int good = 0, xusb = 0;
                    for (int n = 0; n < ids.Length; n++)
                    {
                        uint id = ids[n];
                        PadState st = open[n] == IntPtr.Zero ? new PadState() : Sdl.Read(open[n]);
                        int v = (int)Math.Round(st.LX / 5000.0);
                        string line = "#" + id + " pad " + v + " | sdl LT " + st.LT + " RT " + st.RT + " buttons " + st.Buttons;
                        using (XusbPad x = XusbPad.Open(Sdl.PathOf(id)))
                        {
                            if (x == null) line += " | xusb none: " + XusbPad.Why;
                            else
                            {
                                xusb++;
                                int lt = x.Raw[13], rt = x.Raw[14], lx = BitConverter.ToInt16(x.Raw, 15), btn = BitConverter.ToUInt16(x.Raw, 11);
                                int wantLt = (2000 + v * 5000) * 255 / 32767, wantRt = (31000 - v * 5000) * 255 / 32767;
                                bool ok = Math.Abs(lt - wantLt) <= 1 && Math.Abs(rt - wantRt) <= 1 && Math.Abs(lx - v * 5000) <= 1;
                                if (ok) good++;
                                line += " | xusb LT " + lt + " RT " + rt + " LX " + lx + " btn " + btn.ToString("X4") + (ok ? " OK" : " WRONG want " + wantLt + "/" + wantRt);
                            }
                        }
                        log.AppendLine(line);
                    }
                    log.AppendLine("xusb opened " + xusb + " of " + ids.Length + ", matching its own pad: " + good);
                    foreach (IntPtr pad in open) if (pad != IntPtr.Zero) Sdl.SDL_CloseGamepad(pad);
                    Sdl.SDL_Quit();
                    foreach (VirtualPad v in made) v.Dispose();
                }
            }
            catch (Exception e) { log.AppendLine("ERROR " + e); }
            File.WriteAllText(output, log.ToString(), Encoding.UTF8);
            return 0;
        }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] private static extern int XInputState(uint index, byte[] state);

        // LX of the XInput slot, or null when the slot is empty.
        private static short? SlotLX(int slot)
        {
            byte[] st = new byte[16];
            return XInputState((uint)slot, st) == 0 ? (short?)BitConverter.ToInt16(st, 8) : null;
        }

        // Three pads become Xbox pads; the XInput slots must follow the player order, also after
        // the order is turned around. Each source pad holds its own stick value, so the slot
        // that shows it proves which pad sits there.
        public static int OrderTest(string output)
        {
            List<VirtualPad> made = new List<VirtualPad>();
            Engine engine = null;
            string realOrder = PlayerOrderStore.File_;
            PlayerOrderStore.File_ = Path.Combine(Path.GetTempPath(), "padswitch-order-test.txt");
            if (File.Exists(PlayerOrderStore.File_)) File.Delete(PlayerOrderStore.File_);
            Engine.SaveOrderInTests = true;
            try
            {
                for (int i = 0; i < 4; i++)
                    if (SlotLX(i).HasValue) { Log.AppendLine("SKIP  XInput slot " + (i + 1) + " is taken by another pad; unplug Xbox pads first"); return Finish(output); }
                using (VigemBus bus = new VigemBus())
                {
                    short[] lx = { 9000, 18000, 27000 };
                    for (int i = 0; i < 3; i++) made.Add(bus.Plug(PadMode.Ps4, TestProduct));
                    Thread.Sleep(1500);
                    Action hold = delegate { for (int i = 0; i < 3; i++) made[i].Submit(new PadState { LX = lx[i] }); };
                    hold();
                    engine = new Engine();
                    engine.UseSavedCalibration = false;
                    engine.TestSource = path => path.IndexOf("PID_09CC", StringComparison.OrdinalIgnoreCase) >= 0;
                    engine.Start();
                    List<PadInfo> found = null;
                    Until(delegate { found = engine.Snapshot.Where(x => x.CanConvert && x.Type == 5).ToList(); return found.Count >= 3; }, 10000);
                    Check("Engine finds the three pads", found != null && found.Count == 3, found == null ? "" : found.Count.ToString());
                    if (found == null || found.Count != 3) return Finish(output);
                    engine.ApplyProfile(PadProfile.All(PadMode.Xbox));
                    // Which source pad (by its stick) sits in each slot, against the shown players.
                    Func<List<string>, string> slotsMatch = delegate(List<string> keys)
                    {
                        hold();
                        List<PadInfo> now = engine.Snapshot.Where(x => x.Type == 5).OrderBy(x => x.Player).ToList();
                        string bad = "";
                        for (int i = 0; i < keys.Count; i++)
                        {
                            PadInfo pi = now.FirstOrDefault(x => x.Key == keys[i]);
                            short want = engine.LiveState(pi == null ? 0 : pi.Id).LX;
                            short? got = SlotLX(i);
                            if (pi == null || pi.Player != i + 1 || pi.Slot != i || !got.HasValue || Math.Abs(got.Value - want) > 300)
                                bad += "player " + (i + 1) + ": shown " + (pi == null ? "-" : pi.Player + "/slot " + pi.Slot) + " stick " + want + " slot stick " + got + "; ";
                        }
                        return bad;
                    };
                    List<string> first = found.OrderBy(x => x.Id).Select(x => x.Key).ToList();
                    engine.SetOrder(first);
                    string why = "";
                    bool ok1 = Until(delegate { why = slotsMatch(first); return why.Length == 0; }, 10000);
                    Check("XInput slots follow the player order", ok1, why);
                    List<string> back = new List<string>(first);
                    back.Reverse();
                    engine.SetOrder(back);
                    bool ok2 = Until(delegate { why = slotsMatch(back); return why.Length == 0; }, 10000);
                    Check("Turning the order around moves every pad to its new XInput slot", ok2, why);
                    Check("The order is saved", File.Exists(PlayerOrderStore.File_) && File.ReadAllLines(PlayerOrderStore.File_).Take(3).SequenceEqual(back), "");
                    engine.Dispose();
                    engine = null;
                    foreach (VirtualPad v in made) v.Dispose();
                }
            }
            catch (Exception e) { Check("Unexpected error", false, e.ToString()); }
            finally
            {
                if (engine != null) engine.Dispose();
                try { if (File.Exists(PlayerOrderStore.File_)) File.Delete(PlayerOrderStore.File_); } catch (Exception) { }
                PlayerOrderStore.File_ = realOrder;
                Engine.SaveOrderInTests = false;
            }
            return Finish(output);
        }

        // Brawlhalla profile with eight pads: each converted PS4 pad gets its own id, and every one
        // of those ids is one SDL knows as a PS4 controller (so SDL games see all eight as gamepads).
        // PADSWITCH_TEST_HOLD_MS keeps the pads plugged that long at the end, for a check from outside.
        public static int UniqueTest(string output)
        {
            List<VirtualPad> made = new List<VirtualPad>();
            Engine engine = null;
            try
            {
                using (VigemBus bus = new VigemBus())
                {
                    for (int i = 0; i < 8; i++) made.Add(bus.Plug(PadMode.Xbox));
                    Thread.Sleep(1500);
                    foreach (VirtualPad v in made) v.Submit(new PadState());
                    engine = new Engine();
                    engine.UseSavedCalibration = false;
                    engine.TestSource = path => path.IndexOf("PID_028E", StringComparison.OrdinalIgnoreCase) >= 0;
                    engine.Start();
                    List<PadInfo> found = null;
                    Until(delegate { found = engine.Snapshot.Where(p => p.Product == 0x028E).ToList(); return found.Count >= 8; }, 10000);
                    Check("Engine finds eight stand-in pads", found != null && found.Count >= 8, found == null ? "" : found.Count.ToString());
                    engine.ApplyProfile(PadProfile.Brawlhalla());
                    int converted = 0;
                    bool all = Until(delegate { converted = engine.Snapshot.Count(p => p.Converted && p.Mode == PadMode.Ps4); return converted >= 8; }, 10000);
                    Check("Brawlhalla profile converts all eight to PS4", all, converted.ToString());

                    // What SDL makes of the converted pads (virtual ones the engine itself skips).
                    HashSet<uint> wanted = new HashSet<uint>(Engine.UniquePs4Ids.Take(8));
                    Dictionary<uint, int> types = null;
                    string seen = "";
                    bool sdlOk = Until(delegate
                    {
                        types = new Dictionary<uint, int>();
                        seen = "";
                        foreach (uint id in Sdl.Gamepads())
                        {
                            uint vp = ((uint)Sdl.SDL_GetGamepadVendorForID(id) << 16) | Sdl.SDL_GetGamepadProductForID(id);
                            int type = Sdl.SDL_GetRealGamepadTypeForID(id);
                            seen += vp.ToString("X8") + ":" + type + " ";
                            if (wanted.Contains(vp)) types[vp] = types.ContainsKey(vp) ? -1 : type; // -1: id used twice
                        }
                        return types.Count == 8 && types.Values.All(t => t == 5);
                    }, 10000);
                    Check("SDL sees the eight converted pads as PS4 gamepads, each with its own id", sdlOk, seen.Trim());

                    int hold;
                    if (int.TryParse(Environment.GetEnvironmentVariable("PADSWITCH_TEST_HOLD_MS") ?? "", out hold) && hold > 0)
                    {
                        Log.AppendLine("Holding the pads for " + hold + " ms");
                        DateTime end = DateTime.UtcNow.AddMilliseconds(hold);
                        while (DateTime.UtcNow < end) { foreach (VirtualPad v in made) v.Submit(new PadState()); Thread.Sleep(200); }
                    }
                    engine.Dispose();
                    engine = null;
                    foreach (VirtualPad v in made) v.Dispose();
                }
            }
            catch (Exception e) { Check("Unexpected error", false, e.ToString()); }
            finally { if (engine != null) engine.Dispose(); }
            return Finish(output);
        }

        // Six Xbox pads (more than XInput's four) each hold both triggers at their own levels;
        // the engine must see both triggers apart on every one of them.
        public static int TriggerTest(string output)
        {
            List<VirtualPad> made = new List<VirtualPad>();
            Engine engine = null;
            try
            {
                using (VigemBus bus = new VigemBus())
                {
                    for (int i = 0; i < 6; i++) made.Add(bus.Plug(PadMode.Xbox));
                    Thread.Sleep(1500);
                    string realReport = Engine.PadReport;
                    Engine.PadReport = Path.Combine(Path.GetTempPath(), "padswitch-pads-test.txt");
                    Engine.ReportInTests = true;
                    Engine.SkipDriverRefresh = true;
                    if (File.Exists(Engine.PadReport)) File.Delete(Engine.PadReport);
                    engine = new Engine();
                    engine.UseSavedCalibration = false;
                    engine.TestSource = path => path.IndexOf("PID_028E", StringComparison.OrdinalIgnoreCase) >= 0;
                    engine.Start();
                    List<PadInfo> found = null;
                    Until(delegate { found = engine.Snapshot.Where(p => p.Product == 0x028E).ToList(); return found.Count >= 6; }, 10000);
                    Check("Engine finds six Xbox pads", found != null && found.Count >= 6, found == null ? "" : found.Count.ToString());
                    string detail = "";
                    int good = 0;
                    Until(delegate
                    {
                        for (int v = 0; v < made.Count; v++)
                            made[v].Submit(new PadState { LX = (short)(v * 5000 + 1), LT = (short)(4000 + v * 5000), RT = (short)(30000 - v * 5000) });
                        good = 0;
                        detail = "";
                        foreach (PadInfo p in found)
                        {
                            PadState st = engine.LiveState(p.Id);
                            int v = (int)Math.Round(st.LX / 5000.0);
                            bool ok = Math.Abs(st.LT - (4000 + v * 5000)) < 400 && Math.Abs(st.RT - (30000 - v * 5000)) < 400;
                            if (ok) good++;
                            detail += v + ":" + st.LT + "/" + st.RT + " ";
                        }
                        return good == found.Count;
                    }, 6000);
                    Check("Both triggers pressed together read apart on every Xbox pad, past four", found != null && good == found.Count && good >= 6, detail);
                    Thread.Sleep(1500);
                    string rep = File.Exists(Engine.PadReport) ? File.ReadAllText(Engine.PadReport) : "";
                    int fromDriver = System.Text.RegularExpressions.Regex.Matches(rep, "triggers from Xbox driver: yes").Count, together = System.Text.RegularExpressions.Regex.Matches(rep, "pressed together: yes").Count;
                    Check("Pad report lists every Xbox pad, read from the driver, with both triggers seen together", fromDriver >= 6 && together >= 6, fromDriver + " / " + together);
                    int xinputNodes = System.Text.RegularExpressions.Regex.Matches(rep, @"hide: [^\r\n]*\(XInput node ").Count;
                    Check("Every Xbox pad's hide list names the node XInput opens", xinputNodes >= 6, xinputNodes.ToString());
                    // The rumble button goes through the Xbox driver, so it reaches pads past the
                    // fourth, and stops by itself after its time.
                    for (int v = 0; v < made.Count; v++) made[v].Submit(new PadState());
                    int buzzed = 0;
                    foreach (PadInfo p in found)
                    {
                        engine.Identify(p.Id);
                        Until(delegate { return made.Any(m => m.Rumble != 0); }, 1500);
                        if (made.Count(m => m.Rumble == 0xA0A0) == 1) buzzed++;
                        Until(delegate { return made.All(m => m.Rumble == 0); }, 2000);
                    }
                    Check("Rumble button reaches every Xbox pad through the driver, past four", buzzed >= 6, buzzed + " of " + found.Count);
                    Check("Driver rumble stops after its time", made.All(m => m.Rumble == 0), string.Join(",", made.Select(m => m.Rumble.ToString("X")).ToArray()));
                    Thread.Sleep(600);
                    rep = File.Exists(Engine.PadReport) ? File.ReadAllText(Engine.PadReport) : "";
                    Engine.PadReport = realReport;
                    Engine.ReportInTests = false;
                    Engine.SkipDriverRefresh = false;
                    engine.Dispose();
                    engine = null;
                    foreach (VirtualPad v in made) v.Dispose();
                }
            }
            catch (Exception e) { Check("Unexpected error", false, e.ToString()); }
            finally { if (engine != null) engine.Dispose(); }
            return Finish(output);
        }
}
}
