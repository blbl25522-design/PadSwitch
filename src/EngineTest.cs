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
                                    bool switched = L.English != startEnglish && find(L.English ? "All Xbox" : "الكل Xbox") != null
                                        && f.RightToLeft == (L.English ? RightToLeft.No : RightToLeft.Yes);
                                    Check("Window switches language and direction", switched, "");
                                    Button back = find(startEnglish ? "EN" : "AR");
                                    if (back != null) back.PerformClick();
                                    Application.DoEvents();
                                    Check("Window switches back", L.English == startEnglish && find(startEnglish ? "All Xbox" : "الكل Xbox") != null, "");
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
                Until(delegate { during = Cli("--dev-list"); return during.Contains("--dev-hide"); }, 10000);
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
    }
}
