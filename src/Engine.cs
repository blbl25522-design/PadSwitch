using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace PadSwitch
{
    internal enum PadMode { Original, Xbox, Ps4 }

    internal struct PadState
    {
        public uint Buttons; // bit n = SDL_GamepadButton n
        public short LX, LY, RX, RY, LT, RT;

        public bool Same(PadState o)
        {
            return Buttons == o.Buttons && LX == o.LX && LY == o.LY && RX == o.RX && RY == o.RY && LT == o.LT && RT == o.RT;
        }
    }

    // Gyro and accelerometer as the virtual DualShock 4 sends them.
    internal struct Motion
    {
        public short GX, GY, GZ, AX, AY, AZ;

        public bool Same(Motion o) { return GX == o.GX && GY == o.GY && GZ == o.GZ && AX == o.AX && AY == o.AY && AZ == o.AZ; }

        // ViGEmBus's virtual pad carries its own calibration, which SDL and Steam apply when they read it.
        // Measured: SDL value = (raw - 0) * slope + offset, per axis. Encoding with the inverse makes
        // the game see the same turn rate and tilt as the real pad.
        private static readonly double[] GyroSlope = { 0.0010663926, 0.0010606920, 0.0010597974 };
        private static readonly double[] GyroOffset = { -0.0010663926, 0, 0 };
        private static readonly double[] AccelSlope = { 0.0012100253, 0.0012145962, 0.0012267515 };
        private static readonly double[] AccelOffset = { 0.3593775, 0.05101304, 0.6280967 };

        private static short Clamp(double v) { return (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(v))); }
        private static short Gyro(float[] v, int i) { return Clamp((v[i] - GyroOffset[i]) / GyroSlope[i]); }
        private static short Accel(float[] v, int i) { return Clamp((v[i] - AccelOffset[i]) / AccelSlope[i]); }

        // Sensors at rest: what SDL reads as zero turn and zero acceleration.
        public static readonly Motion Still = FromSdl(new float[3], new float[3]);

        public static Motion FromSdl(float[] gyro, float[] accel)
        {
            Motion m = new Motion();
            m.GX = Gyro(gyro, 0); m.GY = Gyro(gyro, 1); m.GZ = Gyro(gyro, 2);
            m.AX = Accel(accel, 0); m.AY = Accel(accel, 1); m.AZ = Accel(accel, 2);
            return m;
        }
    }

    internal static class Mapper
    {
        // Index = SDL button: south, east, west, north, back, guide, start, L3, R3, L1, R1, up, down, left, right
        private static readonly ushort[] Xbox = {
            0x1000, 0x2000, 0x4000, 0x8000, 0x0020, 0x0400, 0x0010, 0x0040, 0x0080, 0x0100, 0x0200, 0x0001, 0x0002, 0x0004, 0x0008 };
        private static readonly ushort[] Ds4 = {
            0x0020, 0x0040, 0x0010, 0x0080, 0x1000, 0, 0x2000, 0x4000, 0x8000, 0x0100, 0x0200 };

        private static bool On(PadState s, int button) { return (s.Buttons & (1u << button)) != 0; }
        private static short Flip(short v) { return v == short.MinValue ? short.MaxValue : (short)(-v); }
        private static byte Trigger(short v) { return (byte)(Math.Max((short)0, v) >> 7); }
        private static byte Stick(short v) { return (byte)((v + 32768) >> 8); }

        public static byte[] ToXbox(PadState s)
        {
            ushort buttons = 0;
            for (int i = 0; i < Xbox.Length; i++) if (On(s, i)) buttons |= Xbox[i];
            byte[] r = new byte[12];
            BitConverter.GetBytes(buttons).CopyTo(r, 0);
            r[2] = Trigger(s.LT);
            r[3] = Trigger(s.RT);
            BitConverter.GetBytes(s.LX).CopyTo(r, 4);
            BitConverter.GetBytes(Flip(s.LY)).CopyTo(r, 6); // XInput: up is positive
            BitConverter.GetBytes(s.RX).CopyTo(r, 8);
            BitConverter.GetBytes(Flip(s.RY)).CopyTo(r, 10);
            return r;
        }

        public static byte[] ToDs4(PadState s)
        {
            ushort buttons = 0;
            for (int i = 0; i < Ds4.Length; i++) if (On(s, i)) buttons |= Ds4[i];
            byte lt = Trigger(s.LT), rt = Trigger(s.RT);
            if (lt > 0) buttons |= 0x0400;
            if (rt > 0) buttons |= 0x0800;
            int x = (On(s, 14) ? 1 : 0) - (On(s, 13) ? 1 : 0);
            int y = (On(s, 12) ? 1 : 0) - (On(s, 11) ? 1 : 0);
            int[] hat = { 7, 0, 1, 6, 8, 2, 5, 4, 3 }; // rows: up, middle, down
            buttons |= (ushort)hat[(y + 1) * 3 + x + 1];
            byte[] r = new byte[10];
            r[0] = Stick(s.LX); r[1] = Stick(s.LY); r[2] = Stick(s.RX); r[3] = Stick(s.RY);
            BitConverter.GetBytes(buttons).CopyTo(r, 4);
            // PS button; touchpad click, or the Share button of newer Xbox pads
            r[6] = (byte)((On(s, 5) ? 1 : 0) | (On(s, 20) || On(s, 15) ? 2 : 0));
            r[7] = lt;
            r[8] = rt;
            return r;
        }

        // DS4_REPORT_EX: the plain report, then timestamp, motion, battery and an untouched touchpad.
        public static byte[] ToDs4Ex(PadState s, Motion m, ushort stamp, int battery)
        {
            byte[] r = new byte[63];
            Array.Copy(ToDs4(s), r, 9);
            BitConverter.GetBytes(stamp).CopyTo(r, 9);
            BitConverter.GetBytes(m.GX).CopyTo(r, 12);
            BitConverter.GetBytes(m.GY).CopyTo(r, 14);
            BitConverter.GetBytes(m.GZ).CopyTo(r, 16);
            BitConverter.GetBytes(m.AX).CopyTo(r, 18);
            BitConverter.GetBytes(m.AY).CopyTo(r, 20);
            BitConverter.GetBytes(m.AZ).CopyTo(r, 22);
            // Low 4 bits: level 0..10; bit 4: on a cable (then 11 means full).
            r[29] = battery >= 0 ? (byte)Math.Min(10, battery / 10) : (byte)0x1B;
            r[32] = 1;                                   // one touchpad packet
            foreach (int finger in new[] { 34, 38, 43, 47, 52, 56 }) r[finger] = 0x80; // no finger down
            return r;
        }

        // SDL types: 2 = Xbox 360, 3 = Xbox One/Series, 5 = PS4
        // A corrected stick or remapped buttons only reach games through a virtual pad,
        // even of the same type.
        public static bool NeedsVirtual(int type, PadMode mode, bool changed)
        {
            if (changed && mode != PadMode.Original) return true;
            if (mode == PadMode.Xbox) return type != 2 && type != 3;
            if (mode == PadMode.Ps4) return type != 5;
            return false;
        }
    }

    // Changes HidHide only while the user has the option on, and undoes only its own changes.
    internal sealed class HidHide
    {
        public static readonly string Cli = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            @"Nefarius Software Solutions\HidHide\x64\HidHideCLI.exe");
        private static readonly string Journal = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"PadSwitch\hidhide-changes.txt");
        private readonly object gate = new object();
        private HashSet<string> applied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool appAdded, cloakTurnedOn;
        // Other programs that read the real pads next to PadSwitch (Console Mode: its menu over a game)
        private readonly HashSet<string> companions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> companionsAdded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> companionsLive = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public void AddCompanion(string exe) { lock (gate) companions.Add(exe); }
        public string[] LiveCompanions { get { lock (gate) return companionsLive.ToArray(); } }

        public const string DownloadPage = "https://github.com/nefarius/HidHide/releases/latest";
        public static bool TestMissing; // tests: act as if HidHide were not installed
        public static bool Installed { get { return !TestMissing && File.Exists(Cli); } }

        public static string Run(string args)
        {
            ProcessStartInfo info = new ProcessStartInfo(Cli, args);
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            StringBuilder text = new StringBuilder();
            using (Process p = new Process())
            {
                p.StartInfo = info;
                DataReceivedEventHandler add = delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) lock (text) text.AppendLine(e.Data); };
                p.OutputDataReceived += add;
                p.ErrorDataReceived += add;
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(10000))
                {
                    p.Kill();
                    throw new TimeoutException(L.T("HidHide لم يستجب.", "HidHide did not respond."));
                }
                p.WaitForExit();
                string output;
                lock (text) output = text.ToString();
                if (p.ExitCode != 0) throw new InvalidOperationException(Busy(output) ? BusyMessage : "HidHide: " + output.Trim());
                return output;
            }
        }

        // HidHide lets one program at a time talk to it: while its own window is open,
        // every other call is refused with "Access is denied" (error 0x0005).
        public static bool Busy(string output)
        {
            return output != null && (output.IndexOf("0x0005", StringComparison.OrdinalIgnoreCase) >= 0
                || output.IndexOf("Access is denied", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public static string BusyMessage
        {
            get
            {
                return L.T("نافذة HidHide مفتوحة، فلا يستطيع PadSwitch إخفاء الأيادي أو إظهارها. أغلق نافذة HidHide وسيكمل PadSwitch وحده.",
                    "The HidHide window is open, so PadSwitch can't hide or show pads. Close the HidHide window and PadSwitch will carry on by itself.");
            }
        }

        public static HashSet<string> Parse(string text, string option)
        {
            HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(text, Regex.Escape(option) + "\\s+\"([^\"]+)\"")) set.Add(m.Groups[1].Value);
            return set;
        }

        public static string JournalPath { get { return Journal; } }
        private static readonly string Script = Path.Combine(Path.GetDirectoryName(Journal), "restore-hidden-pads.cmd");
        private const string RunOnceKey = @"Software\Microsoft\Windows\CurrentVersion\RunOnce", RunOnceName = "PadSwitchRestore";
        public static bool Guard; // the window turns this on: watchdog and sign-in restore; tests leave it off
        private bool watchdogStarted;

        private void Save()
        {
            if (applied.Count == 0 && !appAdded && !cloakTurnedOn && companionsAdded.Count == 0)
            {
                if (File.Exists(Journal)) File.Delete(Journal);
                RemoveSafetyNet();
                return;
            }
            List<string> lines = new List<string>();
            if (appAdded) lines.Add("app=" + System.Windows.Forms.Application.ExecutablePath);
            if (cloakTurnedOn) lines.Add("cloak");
            foreach (string c in companionsAdded) lines.Add("comp=" + c);
            foreach (string d in applied) lines.Add("dev=" + d);
            Directory.CreateDirectory(Path.GetDirectoryName(Journal));
            File.WriteAllLines(Journal, lines.ToArray(), Encoding.UTF8);
            if (Guard) WriteSafetyNet();
        }

        // While pads are hidden, two things make sure they come back even if PadSwitch
        // never gets to undo it: a watchdog process for a crash or a forced close, and a
        // script Windows runs at the next sign-in for a power cut. The script needs only
        // HidHide, so it still works after PadSwitch itself was deleted.
        private void WriteSafetyNet()
        {
            try
            {
                StringBuilder s = new StringBuilder();
                s.AppendLine("@echo off");
                s.AppendLine("chcp 65001 >nul");
                s.AppendLine("rem Written by PadSwitch while it hides controllers; shows them again if PadSwitch could not.");
                s.AppendLine("tasklist /FI \"IMAGENAME eq PadSwitch.exe\" 2>nul | find /I \"PadSwitch.exe\" >nul && exit /b 0");
                s.AppendLine("if not exist \"" + Cli + "\" goto done");
                StringBuilder args = new StringBuilder();
                foreach (string d in applied) args.Append(" --dev-unhide \"" + d + "\"");
                if (appAdded) args.Append(" --app-unreg \"" + System.Windows.Forms.Application.ExecutablePath + "\"");
                foreach (string c in companionsAdded) args.Append(" --app-unreg \"" + c + "\"");
                if (args.Length > 0) s.AppendLine("\"" + Cli + "\"" + args);
                if (cloakTurnedOn)
                    s.AppendLine("\"" + Cli + "\" --dev-list | find \"--dev-hide\" >nul || \"" + Cli + "\" --cloak-off");
                s.AppendLine(":done");
                s.AppendLine("del \"" + Journal + "\" >nul 2>&1");
                s.AppendLine("(goto) 2>nul & del \"%~f0\"");
                File.WriteAllText(Script, s.ToString(), new UTF8Encoding(false));
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunOnceKey))
                    k.SetValue(RunOnceName, "cmd /c \"\"" + Script + "\"\"");
            }
            catch (Exception) { }
            if (watchdogStarted) return;
            try
            {
                ProcessStartInfo w = new ProcessStartInfo(System.Windows.Forms.Application.ExecutablePath,
                    "--watchdog " + Process.GetCurrentProcess().Id);
                w.UseShellExecute = false;
                w.CreateNoWindow = true;
                Process.Start(w);
                watchdogStarted = true;
            }
            catch (Exception) { }
        }

        private static void RemoveSafetyNet()
        {
            try { if (File.Exists(Script)) File.Delete(Script); } catch (Exception) { }
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunOnceKey, true))
                    if (k != null && k.GetValue(RunOnceName) != null) k.DeleteValue(RunOnceName, false);
            }
            catch (Exception) { }
        }

        public static bool SafetyNetPresent
        {
            get
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunOnceKey))
                    return File.Exists(Script) && k != null && k.GetValue(RunOnceName) != null;
            }
        }

        // Runs in a second, windowless PadSwitch: waits for the app to end, and if it
        // ended without showing the pads again, shows them.
        public static int Watchdog(int pid)
        {
            try
            {
                Process app;
                try { app = Process.GetProcessById(pid); } catch (ArgumentException) { app = null; }
                if (app != null) app.WaitForExit();
                if (!File.Exists(Journal)) return 0; // closed normally
                using (System.Threading.Mutex m = new System.Threading.Mutex(false, "PadSwitch.SingleInstance"))
                {
                    bool mine;
                    try { mine = m.WaitOne(0); } catch (System.Threading.AbandonedMutexException) { mine = true; }
                    if (!mine) return 0; // PadSwitch was opened again and restores by itself
                    try { new HidHide().Recover(); }
                    finally { m.ReleaseMutex(); }
                }
            }
            catch (Exception) { return 1; }
            return 0;
        }

        // Undo what an earlier run left behind (for example after a power cut).
        public void Recover()
        {
            lock (gate)
            {
                if (!Installed || !File.Exists(Journal)) return;
                string app = null;
                foreach (string line in File.ReadAllLines(Journal, Encoding.UTF8))
                {
                    if (line.StartsWith("app=")) { appAdded = true; app = line.Substring(4); }
                    else if (line == "cloak") cloakTurnedOn = true;
                    else if (line.StartsWith("comp=")) companionsAdded.Add(line.Substring(5));
                    else if (line.StartsWith("dev=")) applied.Add(line.Substring(4));
                }
                Restore(app);
            }
        }

        public void Apply(HashSet<string> wanted)
        {
            lock (gate)
            {
                if (wanted.Count == 0) { Restore(null); return; }
                if (!Installed) throw new InvalidOperationException(L.T("HidHide غير مثبت.", "HidHide is not installed."));
                string state = Run("--cloak-state --inv-state --dev-list --app-list");
                if (state.Contains("--inv-on"))
                    throw new InvalidOperationException("أوقف خيار Inverse في HidHide أولًا.");
                HashSet<string> hidden = Parse(state, "--dev-hide");
                string exe = System.Windows.Forms.Application.ExecutablePath;
                List<string> remove = applied.Where(d => !wanted.Contains(d)).ToList();
                // Go by what HidHide really hides, not by our own record: if an earlier call failed,
                // the pad is in the record but not hidden, and must be asked for again.
                List<string> add = wanted.Where(d => !hidden.Contains(d)).ToList();
                HashSet<string> registered = Parse(state, "--app-reg");
                bool addApp = !registered.Contains(exe);
                List<string> addCompanions = companions.Where(c => !registered.Contains(c)).ToList();
                companionsLive = new HashSet<string>(companions.Where(c => registered.Contains(c)), StringComparer.OrdinalIgnoreCase);
                bool cloakOff = state.Contains("--cloak-off");
                if (remove.Count == 0 && add.Count == 0 && !addApp && addCompanions.Count == 0 && !cloakOff) return;

                // Record first, so a crash in the middle can still be undone.
                appAdded |= addApp;
                cloakTurnedOn |= cloakOff;
                foreach (string d in add) applied.Add(d);
                foreach (string c in addCompanions) companionsAdded.Add(c);
                Save();

                StringBuilder args = new StringBuilder();
                if (addApp) args.Append("--app-reg \"" + exe + "\" ");
                foreach (string c in addCompanions) args.Append("--app-reg \"" + c + "\" ");
                foreach (string d in remove) args.Append("--dev-unhide \"" + d + "\" ");
                foreach (string d in add) args.Append("--dev-hide \"" + d + "\" ");
                if (cloakOff) args.Append("--cloak-on");
                Run(args.ToString());
                foreach (string c in addCompanions) companionsLive.Add(c);
                foreach (string d in remove) applied.Remove(d);
                Save();
            }
        }

        private void Restore(string app)
        {
            companionsLive.Clear();
            if (applied.Count == 0 && !appAdded && !cloakTurnedOn && companionsAdded.Count == 0) return;
            HashSet<string> others = Parse(Run("--dev-list"), "--dev-hide");
            others.ExceptWith(applied);
            StringBuilder args = new StringBuilder();
            foreach (string d in applied) args.Append("--dev-unhide \"" + d + "\" ");
            if (appAdded) args.Append("--app-unreg \"" + (app ?? System.Windows.Forms.Application.ExecutablePath) + "\" ");
            foreach (string c in companionsAdded) args.Append("--app-unreg \"" + c + "\" ");
            // Leave hiding on if something else has started to rely on it.
            if (cloakTurnedOn && others.Count == 0) args.Append("--cloak-off");
            if (args.Length > 0) Run(args.ToString());
            applied.Clear();
            companionsAdded.Clear();
            appAdded = cloakTurnedOn = false;
            Save();
        }
    }

    internal sealed class PadInfo
    {
        public uint Id;
        public string Name;
        public int Type, Battery, Power, Connection;
        public PadMode Mode;
        public bool Converted, CanConvert, Calibrated;
        public Remap Remap; // null when the buttons are unchanged
        public bool DirectRumble; // an Xbox wireless pad reachable past the XInput slots
        public PadOptions Options = new PadOptions();
        public bool HasLight;     // PlayStation light bar or Xbox wireless button light
        public bool HasMotion;    // the pad has a gyro that SDL can read
        public ushort Vendor, Product;
        public string Key;        // stable id of the physical pad, for profiles
        public int Player;        // 1, 2, 3... in the saved player order
        public int Slot = -1;     // XInput slot (0-3) of its virtual Xbox pad, -1 when none
        public string Note = "";
    }

    internal sealed class Engine : IDisposable
    {
        private sealed class Pad
        {
            public uint Id;
            public IntPtr Handle;
            public XusbPad Xusb; // Xbox pads: both triggers read apart from the driver
            public string XusbWhy = "", Path = "";
            public bool BothTriggers; // LT and RT seen pressed together
            public int Slot = -1;       // XInput slot of its virtual Xbox pad
            public int PlayerSent = -1; // player number last shown on the pad's own lights
            public string Key, Name, CalibrationKey, Note = "";
            public Calibration Calibration;
            public Remap Remap;
            public PadOptions Options = new PadOptions();
            public bool LightSent;
            public long RetryAt;        // when to try plugging the virtual pad again
            public bool WaitingForBus;  // the chosen type is kept while ViGEmBus is not there
            public Measurement Measuring;
            public int Type, Battery = -1, Power, Connection, LastRumble;
            public ushort Vendor, Product;
            public long PressAt = -1;   // last button press seen by SDL (Clock.Now)
            public uint PressBits;
            public string WgiKey;       // the WGI controller this pad was matched to
            public string Gip;          // wireless address of an Xbox pad, for direct rumble
            public bool CanConvert, Sent;
            public bool HasMotion, MotionFailed, ExUsed;
            public Motion LastMotion;
            public long MotionAt, PluggedAt;
            public bool SendFailed;
            public int SendCode;
            public List<string> Nodes;
            public VirtualPad Virtual;
            public PadState Last;
            public long RumbleAt;
            public long XusbStopAt;   // when a timed rumble sent to the Xbox driver must stop
            public bool XusbRumbles;
            public string RumbleRoute = "not used yet";
        }

        [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint ms);

        private readonly object gate = new object();
        private readonly Queue<Action> commands = new Queue<Action>();
        private readonly Dictionary<uint, Pad> pads = new Dictionary<uint, Pad>();
        private readonly Dictionary<string, PadMode> modes = new Dictionary<string, PadMode>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> nodesInUse = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<string>> nodesByKey = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private readonly HidHide hidHide = new HidHide();
        private Dictionary<string, Calibration> calibrations = new Dictionary<string, Calibration>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, Remap> remaps = new Dictionary<string, Remap>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, PadOptions> options = new Dictionary<string, PadOptions>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<uint, PadState> live = new Dictionary<uint, PadState>(); // what each pad does right now, for the window
        private readonly Dictionary<uint, float[]> liveMotion = new Dictionary<uint, float[]>(); // gyro rad/s x,y,z then accel m/s2 x,y,z
        public bool UseSavedCalibration = true; // tests turn this off
        private readonly AutoResetEvent hideSignal = new AutoResetEvent(false);
        private readonly Thread loop, hideLoop;
        private HashSet<string> hideWanted = new HashSet<string>();
        private List<PadInfo> snapshot = new List<PadInfo>();
        private volatile bool stop, hideOriginals;
        private volatile string error = "", hideError = "";
        private VigemBus bus;
        private int busSkip;

        // Several ViGEmBus copies can be installed; when the one in use fails, try the others.
        private VirtualPad PlugOnAnyBus(PadMode mode, ushort product, ushort vendor)
        {
            int copies = Math.Max(1, DriverCheck.CountBuses());
            Exception last = null;
            for (int tries = 0; tries < copies; tries++)
            {
                try
                {
                    if (bus == null) bus = new VigemBus(busSkip);
                    return bus.Plug(mode, product, vendor);
                }
                catch (Exception e)
                {
                    last = e;
                    if (bus != null) { bus.Dispose(); bus = null; }
                    busSkip = (busSkip + 1) % copies;
                }
            }
            throw last;
        }
        private WgiBattery wgi;
        public bool Persist; // only the window saves settings; tests leave them alone
        private PadMode defaultMode = PadMode.Original; // for pads the active profile does not name
        private bool uniqueIds;                          // every PS4 pad gets its own product id (Brawlhalla)
        private volatile string profile = "";
        public string Profile { get { return profile; } }
        public bool UniqueIds { get { return uniqueIds; } }

        // Paused: no virtual pads and nothing hidden; the chosen types wait until resumed.
        private volatile bool paused;
        public bool Paused { get { return paused; } }

        // Another program lets PadSwitch know it reads the real pads too; they are shown to it while PadSwitch hides them.
        public void AddCompanion(string exe) { hidHide.AddCompanion(exe); hideSignal.Set(); }
        public string[] Companions { get { return hidHide.LiveCompanions; } }

        // Console Mode's menu is open over a game: the virtual pads stay at rest, so the game behind does not move.
        private volatile bool muted;
        public bool Muted { get { return muted; } set { muted = value; } }

        public void SetPaused(bool on)
        {
            Post(delegate
            {
                if (paused == on) return;
                paused = on;
                if (on)
                {
                    foreach (Pad p in pads.Values) { Release(p); p.WaitingForBus = false; p.Note = ""; }
                    DropOrphans(true);
                    nodesByKey.Clear();
                    UpdateHidden();
                }
                else ApplyInOrder(pads.Values);
            });
        }

        // Button combinations that switch profiles (bits of SDL buttons). Fires on the engine
        // thread when a pad starts holding all buttons of one; the pad gives a short buzz.
        private volatile uint[] combos = new uint[0];
        public bool CombosOff;  // while a shortcut is being recorded
        public event Action<uint> ComboPressed;
        public void SetCombos(IEnumerable<uint> list) { combos = list.Where(c => c != 0).ToArray(); }

        private PadMode ModeFor(Pad p)
        {
            PadMode m;
            return modes.TryGetValue(p.Key, out m) ? m : defaultMode;
        }
        public Func<string, bool> TestSource; // tests: a virtual pad that may act as a real one

        // A virtual pad whose source dropped out briefly (wireless hiccup, battery swap).
        // Keeping it a few seconds means games do not see a disconnect.
        private sealed class Orphan { public VirtualPad Pad; public long Until; }
        private readonly Dictionary<string, Orphan> orphans = new Dictionary<string, Orphan>(StringComparer.OrdinalIgnoreCase);

        public Engine()
        {
            loop = new Thread(Loop);
            loop.IsBackground = true;
            loop.Priority = ThreadPriority.AboveNormal;
            hideLoop = new Thread(HideLoop);
            hideLoop.IsBackground = true;
        }

        public void Start() { hideLoop.Start(); loop.Start(); }
        public static string SendError(int code)
        {
            return L.T("تعذر إرسال الأزرار إلى اليد الافتراضية (رمز ", "Could not send input to the virtual pad (code ") + code + ").";
        }

        public string Error
        {
            get
            {
                string a = error, b = hideError;
                return a.Length > 0 && b.Length > 0 ? b + "  \u2022  " + a : a.Length > 0 ? a : b;
            }
        }
        public List<PadInfo> Snapshot { get { lock (gate) return snapshot; } }
        private void Post(Action a) { lock (gate) commands.Enqueue(a); }

        public void SetMode(uint id, PadMode mode)
        {
            Post(delegate { Pad p; if (pads.TryGetValue(id, out p)) { ApplyMode(p, mode); profile = ""; SaveSettings(); } });
        }

        // The pads keep their types; the setup is just no longer called by a profile's name.
        public void ForgetProfile() { Post(delegate { profile = ""; SaveSettings(); }); }

        public void SetAll(PadMode mode) { ApplyProfile(PadProfile.All(mode)); }

        // A profile sets the type of the pads it names, and of every other pad when it says so.
        // The setup from before a shortcut switched profiles, so pressing it again goes back.
        private sealed class Setup
        {
            public Dictionary<string, PadMode> Modes;
            public PadMode Default;
            public bool Unique;
            public string Profile;
        }
        private Setup beforeShortcut;

        public void ApplyProfile(PadProfile pr) { ApplyProfile(pr, false); }

        public void ApplyProfile(PadProfile pr, bool fromShortcut)
        {
            Post(delegate
            {
                if (!fromShortcut) beforeShortcut = null;
                else if (beforeShortcut == null)
                    beforeShortcut = new Setup { Modes = new Dictionary<string, PadMode>(modes, StringComparer.OrdinalIgnoreCase),
                        Default = defaultMode, Unique = uniqueIds, Profile = profile };
                UseProfileNow(pr);
            });
        }

        // Second press of a shortcut: back to the setup from before, or to all original.
        public void RevertProfile()
        {
            Post(delegate
            {
                Setup b = beforeShortcut;
                beforeShortcut = null;
                if (b == null) { UseProfileNow(PadProfile.All(PadMode.Original)); return; }
                PadProfile back = new PadProfile { Id = b.Profile ?? "", Others = b.Default, UniqueIds = b.Unique };
                foreach (KeyValuePair<string, PadMode> kv in b.Modes) back.Pads[kv.Key] = kv.Value;
                UseProfileNow(back);
            });
        }

        private void UseProfileNow(PadProfile pr)
        {
            {
                if (pr.Others.HasValue)
                {
                    modes.Clear();
                    nodesByKey.Clear();
                    defaultMode = pr.Others.Value;
                    if (defaultMode == PadMode.Original) DropOrphans(true);
                }
                foreach (KeyValuePair<string, PadMode> kv in pr.Pads) modes[kv.Key] = kv.Value;
                if (uniqueIds != pr.UniqueIds)
                {
                    // New product ids need new virtual pads.
                    uniqueIds = pr.UniqueIds;
                    foreach (Pad p in pads.Values) Release(p);
                    DropOrphans(true);
                }
                ApplyInOrder(pads.Values);
                profile = pr.Id;
                SaveSettings();
            }
        }

        public void SetHide(bool on) { Post(delegate { hideOriginals = on; UpdateHidden(); SaveSettings(); }); }

        // ---------------------------------------------------------------- player order
        // Pads named in the order come first, in that order; the rest follow as they were found.
        // Virtual pads are plugged in this order, so XInput slots and the order DirectInput
        // games list pads follow it too.
        private List<string> order = PlayerOrderStore.Load();
        public static bool SaveOrderInTests;

        private int Rank(Pad p)
        {
            int i = order.FindIndex(k => string.Equals(k, p.Key, StringComparison.OrdinalIgnoreCase));
            return i < 0 ? int.MaxValue : i;
        }

        private List<Pad> InOrder(IEnumerable<Pad> list) { return list.OrderBy(Rank).ThenBy(x => x.Id).ToList(); }

        // Applies each pad's type in player order; a new virtual Xbox pad is given a moment
        // to get its XInput slot before the next one is plugged, so the slots come out in order.
        private void ApplyInOrder(IEnumerable<Pad> list)
        {
            foreach (Pad p in InOrder(list))
            {
                bool had = p.Virtual != null;
                ApplyMode(p, ModeFor(p));
                if (had || p.Virtual == null || p.Virtual.Mode != PadMode.Xbox) continue;
                // XInput hands out slots in arrival order; a short gap keeps the arrivals in order.
                long gap = Clock.Now + 400;
                while (Clock.Now < gap && p.Virtual.XInputSlot() < 0) Thread.Sleep(15);
            }
        }

        // keys: the pads in the wanted player order. Re-plugs the virtual pads in that order.
        public void SetOrder(List<string> keys)
        {
            Post(delegate
            {
                List<string> next = new List<string>(keys);
                foreach (string k in order) if (!next.Contains(k, StringComparer.OrdinalIgnoreCase)) next.Add(k);
                order = next;
                if (Persist || SaveOrderInTests)
                {
                    try { PlayerOrderStore.Save(order); }
                    catch (Exception e) { error = L.T("تعذر حفظ ترتيب اللاعبين: ", "Could not save the player order: ") + e.Message; }
                }
                foreach (Pad p in pads.Values) Release(p);
                DropOrphans(true);
                if (!paused) ApplyInOrder(pads.Values);
            });
        }

        private void SaveSettings()
        {
            if (!Persist) return;
            try { SettingsStore.Save(hideOriginals, modes, defaultMode, uniqueIds, profile); }
            catch (Exception e) { error = L.T("تعذر حفظ الإعدادات: ", "Could not save settings: ") + e.Message; }
        }

        private void DropOrphans(bool all)
        {
            long now = Clock.Now;
            foreach (KeyValuePair<string, Orphan> kv in orphans.ToList())
            {
                if (!all && now < kv.Value.Until) continue;
                kv.Value.Pad.Dispose();
                orphans.Remove(kv.Key);
            }
        }

        // The rumble button always works, so a pad can be found even with game rumble off.
        public void Identify(uint id)
        {
            Post(delegate { Pad p; if (pads.TryGetValue(id, out p)) Rumble(p, 0xA000, 0xA000, 400); });
        }

        // Lets the settings window try a strength before saving it.
        public void TryRumble(uint id, int percent)
        {
            Post(delegate
            {
                Pad p;
                if (!pads.TryGetValue(id, out p)) return;
                ushort v = (ushort)(0xFFFF * Math.Max(0, Math.Min(100, percent)) / 100);
                if (v > 0) Rumble(p, v, v, 500);
            });
        }

        public void TryLight(uint id, int percent, int color)
        {
            Post(delegate
            {
                Pad p;
                if (!pads.TryGetValue(id, out p)) return;
                PadOptions o = p.Options.Copy();
                o.Color = color;
                ApplyLight(p, percent, o);
            });
        }

        public void SetOptions(uint id, PadOptions o)
        {
            Post(delegate
            {
                Pad p;
                if (!pads.TryGetValue(id, out p)) return;
                p.Options = o.Copy();
                string key = OptionsKey(p);
                if (p.Options.IsDefault) options.Remove(key); else options[key] = p.Options;
                if (UseSavedCalibration)
                {
                    try { PadOptionsStore.Save(options); }
                    catch (Exception e) { p.Note = L.T("تعذر حفظ الإعدادات: ", "Could not save settings: ") + e.Message; }
                }
                p.LastRumble = -1; // resend the current game rumble at the new strength
                p.LightSent = false;
            });
        }

        private static string OptionsKey(Pad p) { return p.CalibrationKey != null && p.CalibrationKey.Length > 0 ? p.CalibrationKey : p.Key; }

        private bool CanLight(Pad p) { return p.Type == 4 || p.Type == 5 || p.Type == 6 || (wgi != null && wgi.HasGip(p.Gip)); }

        // PlayStation pads get a dimmed blue light bar; Xbox wireless pads a dimmed button light.
        private void ApplyLight(Pad p, int percent) { ApplyLight(p, percent, p.Options); }

        private void ApplyLight(Pad p, int percent, PadOptions o)
        {
            if (percent < 0) return;
            if (p.Type == 4 || p.Type == 5 || p.Type == 6)
            {
                int c = o.Shown(percent);
                Sdl.SDL_SetGamepadLED(p.Handle, (byte)(c >> 16), (byte)(c >> 8), (byte)c);
                p.LightSent = true;
            }
            else if (wgi != null && p.Gip != null)
            {
                p.LightSent = true; // one try per change; the note says if Windows refused
                bool ok = wgi.Light(p.Gip, percent);
                p.Note = ok ? "" : L.T("Windows رفض تغيير سطوع زر Xbox (", "Windows refused to change the Xbox button light (") + wgi.LightError + ")";
            }
        }

        public void Calibrate(uint id)
        {
            Post(delegate
            {
                Pad p;
                if (!pads.TryGetValue(id, out p) || !p.CanConvert) return;
                p.Note = L.T("جارٍ القياس، لا تلمس العصوين", "Measuring, do not touch the sticks");
                p.Measuring = new Measurement();
            });
        }

        // r == null or an unchanged layout restores the pad's own buttons.
        public void SetRemap(uint id, Remap r)
        {
            Post(delegate
            {
                Pad p;
                if (!pads.TryGetValue(id, out p) || !p.CanConvert) return;
                p.Remap = r == null || r.IsIdentity ? null : r.Copy();
                p.Sent = false;
                if (p.Remap == null) remaps.Remove(p.CalibrationKey);
                else remaps[p.CalibrationKey] = p.Remap;
                if (UseSavedCalibration)
                {
                    try { RemapStore.Save(remaps); }
                    catch (Exception e) { p.Note = L.T("تعذر حفظ تعيين الأزرار: ", "Could not save the button layout: ") + e.Message; }
                }
                ApplyMode(p, ModeFor(p));
            });
        }

        // Inputs the pad holds right now: bits 0..20 buttons, 21 and 22 the triggers.
        public uint LiveInputs(uint id)
        {
            PadState s = LiveState(id);
            return s.Buttons | (s.LT > 9830 ? 1u << Remap.LT : 0) | (s.RT > 9830 ? 1u << Remap.RT : 0);
        }

        // The pad as the player holds it (sticks corrected), before any remapping.
        public PadState LiveState(uint id)
        {
            PadState s;
            lock (gate) return live.TryGetValue(id, out s) ? s : new PadState();
        }

        // The pad's gyro and accelerometer right now (SDL units), or null without a sensor.
        public float[] LiveMotion(uint id)
        {
            float[] m;
            lock (gate) return liveMotion.TryGetValue(id, out m) ? (float[])m.Clone() : null;
        }

        public void ClearCalibration(uint id)
        {
            Post(delegate { Pad p; if (pads.TryGetValue(id, out p)) { p.Measuring = null; SetCalibration(p, null); } });
        }

        private void SetCalibration(Pad p, Calibration c)
        {
            p.Calibration = c;
            p.Note = "";
            p.Sent = false;
            if (c == null) calibrations.Remove(p.CalibrationKey);
            else calibrations[p.CalibrationKey] = c;
            if (UseSavedCalibration)
            {
                try { CalibrationStore.Save(calibrations); }
                catch (Exception e) { p.Note = L.T("تعذر حفظ المعايرة: ", "Could not save the calibration: ") + e.Message; }
            }
            ApplyMode(p, ModeFor(p));
        }

        private void Measure(Pad p, long now)
        {
            if (p.Measuring == null) return;
            if (p.Measuring.EndsAt < 0) p.Measuring.EndsAt = now + 1500;
            p.Measuring.Add(ReadPad(p));
            if (now < p.Measuring.EndsAt) return;
            string problem;
            Calibration c = p.Measuring.Finish(out problem);
            p.Measuring = null;
            if (c != null) SetCalibration(p, c);
            else p.Note = problem; // keep any earlier calibration
        }

        private void ApplyMode(Pad p, PadMode mode)
        {
            bool need = p.CanConvert && (Mapper.NeedsVirtual(p.Type, mode, p.Calibration != null || p.Remap != null)
                || (uniqueIds && mode == PadMode.Ps4));
            if (mode != PadMode.Original && !p.CanConvert) return;
            if (paused)
            {
                Release(p);
                modes[p.Key] = mode;
                nodesByKey.Remove(p.Key);
                UpdateHidden();
                return;
            }
            if (p.Virtual != null && (!need || p.Virtual.Mode != mode)) Release(p);
            modes[p.Key] = mode;
            nodesByKey.Remove(p.Key);
            if (need && p.Virtual == null)
            {
                try
                {
                    uint id = uniqueIds && mode == PadMode.Ps4 ? FreeProduct() : 0;
                    p.Virtual = PlugOnAnyBus(mode, (ushort)id, (ushort)(id >> 16));
                    p.Sent = false;
                    p.ExUsed = p.MotionFailed = false;
                    p.PluggedAt = Clock.Now;
                    error = "";
                }
                catch (Exception e)
                {
                    // Keep the chosen type (and its saved setting): try again shortly,
                    // for example once ViGEmBus has started.
                    if (bus != null) { bus.Dispose(); bus = null; }
                    p.WaitingForBus = true;
                    p.RetryAt = Clock.Now + 5000;
                    p.Note = L.T("بانتظار ViGEmBus لتطبيق ", "Waiting for ViGEmBus to apply ") + (mode == PadMode.Xbox ? "Xbox" : "PS4");
                    error = e.Message;
                }
                if (p.Virtual != null && p.WaitingForBus)
                {
                    p.WaitingForBus = false;
                    p.Note = "";
                }
            }
            if (!need && p.WaitingForBus) { p.WaitingForBus = false; p.Note = ""; }
            if (p.Virtual != null) nodesByKey[p.Key] = p.Nodes;
            UpdateHidden();
        }

        // Brawlhalla's engine mixes up pads that share a product id, so each gets its own.
        // SDL (and so most games) treats a pad as a PS4 controller only for ids on its list,
        // so these are all DualShock 4 ids from SDL's controller_list.h: Sony's own first, then
        // Razer's licensed DS4 pads (wired ones; 1009/100A would be read as Bluetooth). 0BA0 (the
        // Sony dongle) is left out: SDL drops it after a few idle seconds. 09CC comes last because
        // the engine tests plug their stand-in pads as 09CC. Beyond the list: 05C6, 05C7, ...
        // (still unique, but SDL sees those as a plain joystick).
        public static readonly uint[] UniquePs4Ids =
        {
            0x054C05C4, 0x054C05C5, 0x15321000, 0x15321004, 0x15321007, 0x15321008, 0x15321100, 0x15320401, 0x054C09CC
        };

        private uint FreeProduct()
        {
            HashSet<uint> used = new HashSet<uint>(pads.Values.Where(x => x.Virtual != null).Select(x => x.Virtual)
                .Concat(orphans.Values.Select(o => o.Pad)).Select(v => ((uint)v.Vendor << 16) | v.Product));
            foreach (uint id in UniquePs4Ids) if (!used.Contains(id)) return id;
            uint next = 0x054C05C6;
            while (used.Contains(next)) next++;
            return next;
        }

        private static void Release(Pad p)
        {
            if (p.Virtual == null) return;
            p.Virtual.Dispose();
            p.Virtual = null;
            p.LastRumble = 0;
        }

        private void UpdateHidden()
        {
            nodesInUse.Clear();
            if (hideOriginals) foreach (List<string> nodes in nodesByKey.Values) nodesInUse.UnionWith(nodes);
            lock (gate) hideWanted = new HashSet<string>(nodesInUse, StringComparer.OrdinalIgnoreCase);
            hideSignal.Set();
        }

        // HidHide's tool takes a moment to run, so it must not delay the input loop.
        private void HideLoop()
        {
            Guard(hidHide.Recover);
            while (!stop)
            {
                // After a failed HidHide call, try again shortly instead of waiting for a change.
                hideSignal.WaitOne(hideError.Length > 0 ? 3000 : Timeout.Infinite);
                if (stop) break;
                HashSet<string> wanted;
                lock (gate) wanted = hideWanted;
                Guard(delegate { hidHide.Apply(wanted); });
            }
            Guard(delegate { hidHide.Apply(new HashSet<string>()); });
        }

        private void Guard(Action a)
        {
            try { a(); hideError = ""; }
            catch (Exception e) { hideError = e.Message; }
        }

        private void Loop()
        {
            bool started = false;
            timeBeginPeriod(1);
            try
            {
                // A damaged settings file must not stop PadSwitch: start without that file.
                if (UseSavedCalibration) { calibrations = CalibrationStore.Load(); remaps = RemapStore.Load(); options = PadOptionsStore.Load(); }
                if (Persist)
                {
                    foreach (KeyValuePair<string, PadMode> kv in SettingsStore.LoadModes()) modes[kv.Key] = kv.Value;
                    PadMode d;
                    if (Enum.TryParse(SettingsStore.LoadValue("default"), out d)) defaultMode = d;
                    uniqueIds = SettingsStore.LoadValue("unique") == "1";
                    profile = SettingsStore.LoadValue("profile");
                }
                try { Sdl.Start(); }
                catch (DllNotFoundException) { throw new InvalidOperationException(SdlMissing); }
                catch (BadImageFormatException) { throw new InvalidOperationException(SdlMissing); }
                catch (EntryPointNotFoundException) { throw new InvalidOperationException(SdlMissing); }
                started = true;
                wgi = new WgiBattery();
                Stopwatch clock = Stopwatch.StartNew();
                long nextScan = 0, nextPress = 0;
                while (!stop)
                {
                    try { Step(clock, ref nextScan, ref nextPress); }
                    catch (Exception e)
                    {
                        // One bad moment (a pad unplugged mid-read, say) must not stop the engine.
                        error = L.T("حدث خطأ وتابع البرنامج العمل: ", "Something went wrong, PadSwitch kept running: ") + e.Message;
                        Thread.Sleep(200);
                    }
                }
            }
            catch (Exception e) { error = e.Message; }
            finally
            {
                LoopCleanup(started);
            }
        }

        public static string SdlMissing
        {
            get
            {
                return L.T("الملف SDL3.dll ناقص أو تالف. فك ضغط ملف PadSwitch كاملًا، واترك SDL3.dll بجانب PadSwitch.exe.",
                    "SDL3.dll is missing or damaged. Unzip the whole PadSwitch download and keep SDL3.dll next to PadSwitch.exe.");
            }
        }

        private void Step(Stopwatch clock, ref long nextScan, ref long nextPress)
        {
                {
                    Sdl.SDL_UpdateGamepads();
                    while (true)
                    {
                        Action a = null;
                        lock (gate) if (commands.Count > 0) a = commands.Dequeue();
                        if (a == null) break;
                        a();
                        nextScan = 0;
                    }
                    long now = clock.ElapsedMilliseconds;
                    if (now >= nextScan)
                    {
                        Scan();
                        Sdl.SDL_FlushEvents(0, 0xFFFF);
                        nextScan = now + 500;
                    }
                    bool sample = now >= nextPress;
                    if (sample) nextPress = now + 10;
                    foreach (Pad p in pads.Values)
                    {
                        Measure(p, now);
                        Forward(p, now);
                        if (sample) NotePress(p);
                    }
                    Thread.Sleep(1);
                }
        }

        private void LoopCleanup(bool started)
        {
            try { DropOrphans(true); } catch (Exception) { }
            if (wgi != null) wgi.Dispose();
            foreach (Pad p in pads.Values)
            {
                try { Release(p); } catch (Exception) { }
                if (p.Xusb != null) p.Xusb.Dispose();
                if (started && p.Handle != IntPtr.Zero) Sdl.SDL_CloseGamepad(p.Handle);
            }
            pads.Clear();
            lock (gate) snapshot = new List<PadInfo>();
            if (bus != null) bus.Dispose();
            if (started) Sdl.SDL_Quit();
            timeEndPeriod(1);
        }

        // SDL's reading, with the triggers taken from the Xbox driver when there is one: through
        // RawInput both triggers share one axis and cancel out when pressed together.
        private PadState ReadPad(Pad p)
        {
            PadState s = Sdl.Read(p.Handle);
            if (p.Xusb != null && p.Xusb.Read())
            {
                if (!p.Xusb.Agrees(s.LX, s.RX))
                {
                    p.Xusb.Dispose();
                    p.Xusb = null;
                    p.XusbWhy += " | dropped: sticks did not match";
                    reportDue = true;
                    return s;
                }
                s.LT = (short)(p.Xusb.Raw[13] * 32767 / 255);
                s.RT = (short)(p.Xusb.Raw[14] * 32767 / 255);
            }
            if (!p.BothTriggers && s.LT > 3000 && s.RT > 3000) { p.BothTriggers = true; reportDue = true; }
            return s;
        }

        private bool reportDue;
        public static bool ReportInTests;
        public void ReportSoon() { reportDue = true; }
        private const string DriversMark = "{drivers}";
        private static readonly object ReportGate = new object();
        public static bool SkipDriverRefresh; // tests: no HidHide tool runs
        public static string PadReport = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"PadSwitch\pads.txt");

        // A plain text list of the pads and how each one is read, for bug reports.
        private void WriteReport()
        {
            reportDue = false;
            if (TestSource != null && !ReportInTests) return;
            try
            {
                StringBuilder b = new StringBuilder();
                b.AppendLine("PadSwitch " + typeof(Engine).Assembly.GetName().Version + " pad report, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                b.AppendLine("Windows " + Environment.OSVersion.Version + ", pads: " + pads.Count);
                b.AppendLine(DriversMark);
                b.AppendLine("ViGEm bus in use: copy " + (busSkip + 1));
                int n = 1;
                foreach (Pad p in pads.Values.OrderBy(x => x.Id))
                {
                    b.AppendLine();
                    b.AppendLine(n++ + ". " + p.Name + "  VID " + p.Vendor.ToString("X4") + " PID " + p.Product.ToString("X4") + "  SDL type " + p.Type + "  mode " + ModeFor(p));
                    b.AppendLine("   player " + (Rank(p) == int.MaxValue ? "(not ordered)" : (Rank(p) + 1).ToString()) + ", XInput slot " + (p.Slot >= 0 ? (p.Slot + 1).ToString() : "-"));
                    b.AppendLine("   path: " + p.Path);
                    b.AppendLine("   triggers from Xbox driver: " + (p.Xusb != null ? "yes" : "no"));
                    b.AppendLine("   LT+RT seen pressed together: " + (p.BothTriggers ? "yes" : "not yet"));
                    b.AppendLine("   hide: " + (p.Nodes == null ? "-" : string.Join(" + ", p.Nodes.ToArray())) + (p.Xusb != null && p.Xusb.Owner.Length > 0 ? "  (XInput node " + p.Xusb.Owner + ")" : ""));
                    b.AppendLine("   rumble: " + p.RumbleRoute);
                    b.AppendLine("   search: " + p.XusbWhy);
                }
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PadReport));
                string text = b.ToString(), file = PadReport;
                // HidHide's tool takes a moment, so the fresh driver state is filled in off the input thread.
                new Thread(delegate ()
                {
                    string drivers = "";
                    try
                    {
                        DriverCheck.Result check = SkipDriverRefresh ? DriverCheck.Last : DriverCheck.Run(HidHide.Cli);
                        if (check != null) drivers = string.Join(Environment.NewLine, check.Report.ToArray());
                    }
                    catch (Exception e) { drivers = "Driver check failed: " + e.Message; }
                    lock (ReportGate)
                    {
                        try { System.IO.File.WriteAllText(file, text.Replace(DriversMark, drivers), new UTF8Encoding(false)); }
                        catch (Exception) { }
                    }
                }) { IsBackground = true }.Start();
            }
            catch (Exception) { }
        }

        private void Forward(Pad p, long now)
        {
            if (p.Virtual == null) return;
            PadState s = ReadPad(p);
            if (p.Calibration != null) s = p.Calibration.Apply(s);
            if (p.Remap != null) s = p.Remap.Apply(s);
            if (muted) s = new PadState();
            // Motion goes only to a virtual PS4 pad, and only while the option is on. Once a pad has
            // had motion it keeps the long report, with the sensors at rest, so nothing stays stuck.
            bool ps4 = p.Virtual.Mode == PadMode.Ps4;
            bool motion = ps4 && p.HasMotion && p.Options.Motion && !p.MotionFailed;
            bool ex = motion || (ps4 && p.ExUsed && !p.MotionFailed);
            Motion m = motion && !muted ? Sdl.ReadMotion(p.Handle) : Motion.Still;
            bool moved = ex && !m.Same(p.LastMotion) && now - p.MotionAt >= 4;
            if (!p.Sent || !s.Same(p.Last) || moved)
            {
                int result = ex ? p.Virtual.Submit(s, m, p.Battery) : p.Virtual.Submit(s);
                if (result == 0)
                {
                    if (p.SendFailed) { p.SendFailed = false; if (error == SendError(p.SendCode)) error = ""; }
                    p.Last = s; p.Sent = true;
                    if (ex) { p.LastMotion = m; p.MotionAt = now; p.ExUsed = true; }
                }
                else if (ex)
                {
                    // Right after plugging, the pad is not ready yet; later, an old ViGEmBus refuses motion.
                    if (Clock.Now - p.PluggedAt > 1500)
                    {
                        p.MotionFailed = true;
                        p.Sent = false;
                        p.Note = L.T("ViGEmBus قديم لا يدعم الحركة (Gyro)، حدّثه لتعمل.", "ViGEmBus is too old for motion (gyro); update it.");
                    }
                }
                else if (Clock.Now - p.PluggedAt > 1500)
                {
                    p.SendFailed = true;
                    p.SendCode = result;
                    p.Sent = false; // keep trying, so the message goes once it works
                    error = SendError(result);
                }
            }
            // SDL stops a rumble after its duration, so renew it while a game keeps it on.
            int r = p.Virtual.Rumble;
            if (r != p.LastRumble || (r != 0 && now - p.RumbleAt > 1000))
            {
                ushort low = p.Options.Scale((ushort)((r >> 8) * 257)), high = p.Options.Scale((ushort)((r & 255) * 257));
                if (r == 0 || low > 0 || high > 0 || p.LastRumble > 0) Rumble(p, low, high, r == 0 || (low == 0 && high == 0) ? 0u : 2000u);
                p.LastRumble = r;
                p.RumbleAt = now;
            }
        }

        // SDL reaches an Xbox pad's motors only through its XInput slot, so pads past
        // the fourth need the direct GIP route. Both are sent; they set the same levels.
        // The Xbox driver route comes first: it reaches every pad, also with PadSwitch in the
        // background (Windows.Gaming.Input only vibrates for the window in front).
        private void Rumble(Pad p, ushort low, ushort high, uint ms)
        {
            if (p.Xusb != null && p.Xusb.Vibrate((byte)(low >> 8), (byte)(high >> 8)))
            {
                p.XusbRumbles = low != 0 || high != 0;
                if (p.XusbRumbles) p.RumbleRoute = "Xbox driver";
                p.XusbStopAt = p.XusbRumbles && ms > 0 ? Clock.Now + ms : 0;
                return;
            }
            Sdl.SDL_RumbleGamepad(p.Handle, low, high, ms);
            bool viaWgi = wgi != null && p.Gip != null;
            if (viaWgi) wgi.Rumble(p.Gip, low >> 8, high >> 8, (int)ms);
            if (low != 0 || high != 0) p.RumbleRoute = viaWgi ? "SDL + Windows.Gaming.Input" : "SDL";
        }

        // The driver has no duration, so a timed rumble is stopped here.
        private void StopTimedRumble(Pad p, long now)
        {
            if (!p.XusbRumbles || p.XusbStopAt == 0 || now < p.XusbStopAt || p.Xusb == null) return;
            p.Xusb.Vibrate(0, 0);
            p.XusbRumbles = false;
            p.XusbStopAt = 0;
        }

        // The pad's wireless address: last part of its USB node, e.g. ...\01&00&0000014E3688ED7E
        // Steam Input's virtual Xbox pad (Valve 28DE:11FF), which Steam makes from a real pad.
        public static bool IsSteamVirtual(ushort vendor, ushort product, string name)
        {
            return (vendor == 0x28DE && product == 0x11FF) || (name != null && name.IndexOf("Steam Virtual Gamepad", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public static string GipAddress(List<string> chain)
        {
            if (chain == null) return null;
            foreach (string node in chain)
            {
                if (!node.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase) || node.IndexOf("&IG_", StringComparison.OrdinalIgnoreCase) < 0) continue;
                string tail = node.Substring(node.LastIndexOf('\\') + 1);
                string address = tail.Substring(tail.LastIndexOf('&') + 1);
                if (address.Length >= 12) return address;
            }
            return null;
        }

        // Button presses are what link a pad to its WGI battery reading.
        private void NotePress(Pad p)
        {
            PadState s = ReadPad(p);
            uint bits = s.Buttons;
            PadState shown = p.Calibration != null ? p.Calibration.Apply(s) : s;
            float[] motion = null;
            if (p.HasMotion)
            {
                motion = new float[6];
                float[] g = new float[3], a = new float[3];
                Sdl.ReadMotionRaw(p.Handle, g, a);
                Array.Copy(g, motion, 3);
                Array.Copy(a, 0, motion, 3, 3);
            }
            lock (gate)
            {
                live[p.Id] = shown;
                if (motion != null) liveMotion[p.Id] = motion;
            }
            if (bits == p.PressBits) return;
            uint before = p.PressBits;
            if (!CombosOff)
                foreach (uint c in combos)
                    if ((bits & c) == c && (before & c) != c)
                    {
                        Action<uint> fire = ComboPressed;
                        Rumble(p, 0x7000, 0x7000, 180);
                        if (fire != null) fire(c);
                    }
            if (bits != 0) p.PressAt = Clock.Now;
            p.PressBits = bits;
        }

        private static int Model(ushort vendor, ushort product) { return (vendor << 16) | product; }

        // SDL gets an Xbox pad's battery only through one of the four XInput slots.
        // WGI has it for every pad but names pads differently, so match them:
        // a press seen on one pad in each list at the same moment, the last
        // unmatched pad of a model, or a level that every unmatched pad shares.
        private void MatchBattery(long now)
        {
            List<WgiPad> all = wgi == null ? new List<WgiPad>() : wgi.Snapshot;
            List<WgiPad> w = all.Where(x => x.Percent >= 0).ToList();
            HashSet<string> present = new HashSet<string>(w.Select(x => x.Key));
            HashSet<string> taken = new HashSet<string>();
            foreach (Pad p in pads.Values)
                if (p.WgiKey != null && (!present.Contains(p.WgiKey) || !taken.Add(p.WgiKey))) p.WgiKey = null;

            foreach (Pad p in pads.Values)
            {
                if (p.WgiKey != null || p.PressAt < 0 || now - p.PressAt > 3000) continue;
                Pad me = p;
                bool alone = !pads.Values.Any(q => q != me && q.PressAt >= 0 && Math.Abs(q.PressAt - me.PressAt) <= 120);
                List<WgiPad> hits = w.Where(x => !taken.Contains(x.Key) && Model(x.Vendor, x.Product) == Model(me.Vendor, me.Product)
                    && x.PressAt >= 0 && Math.Abs(x.PressAt - me.PressAt) <= 120).ToList();
                if (alone && hits.Count == 1) { p.WgiKey = hits[0].Key; taken.Add(p.WgiKey); }
            }

            Dictionary<Pad, WgiPad> shared = new Dictionary<Pad, WgiPad>();
            foreach (IGrouping<int, Pad> g in pads.Values.GroupBy(p => Model(p.Vendor, p.Product)))
            {
                List<Pad> open = g.Where(p => p.WgiKey == null).ToList();
                List<WgiPad> free = w.Where(x => !taken.Contains(x.Key) && Model(x.Vendor, x.Product) == g.Key).ToList();
                if (open.Count == 0 || free.Count == 0) continue;
                if (open.Count == 1 && free.Count == 1) { open[0].WgiKey = free[0].Key; taken.Add(free[0].Key); continue; }
                if (free.Count >= open.Count && free.All(x => x.Percent == free[0].Percent && x.Power == free[0].Power))
                    foreach (Pad p in open) shared[p] = free[0];
            }

            Dictionary<string, WgiPad> byKey = w.ToDictionary(x => x.Key);
            foreach (Pad p in pads.Values)
            {
                p.Power = Sdl.SDL_GetGamepadPowerInfo(p.Handle, out p.Battery);
                if (p.Battery >= 0) continue; // SDL's own reading wins
                WgiPad source;
                if (p.WgiKey == null || !byKey.TryGetValue(p.WgiKey, out source)) shared.TryGetValue(p, out source);
                if (source == null) continue;
                p.Battery = source.Percent;
                p.Power = source.Power;
            }
        }

        private void Scan()
        {
            HashSet<uint> present = new HashSet<uint>(Sdl.Gamepads());
            foreach (Pad p in pads.Values.Where(x => !present.Contains(x.Id) || !Sdl.SDL_GamepadConnected(x.Handle)).ToList())
            {
                if (p.Virtual != null)
                {
                    Orphan old;
                    if (orphans.TryGetValue(p.Key, out old)) old.Pad.Dispose();
                    p.Virtual.Submit(new PadState()); // let go of every button
                    orphans[p.Key] = new Orphan { Pad = p.Virtual, Until = Clock.Now + 5000 };
                    p.Virtual = null;
                }
                if (p.Xusb != null) p.Xusb.Dispose();
                Sdl.SDL_CloseGamepad(p.Handle);
                pads.Remove(p.Id);
                lock (gate) { live.Remove(p.Id); liveMotion.Remove(p.Id); }
                reportDue = true;
            }
            DropOrphans(false);
            foreach (Pad p in pads.Values.Where(x => x.WaitingForBus && Clock.Now >= x.RetryAt).ToList()) ApplyMode(p, ModeFor(p));
            List<Pad> fresh = new List<Pad>();
            foreach (uint id in present)
            {
                if (pads.ContainsKey(id)) continue;
                string path = Sdl.PathOf(id);
                bool isVirtual;
                List<string> chain = DeviceTree.Chain(DeviceTree.InstanceId(path), out isVirtual);
                if (isVirtual && (TestSource == null || !TestSource(path))) continue; // never feed a virtual pad back into itself
                // Steam Input's own virtual pad: converting it again would show every pad twice.
                if (IsSteamVirtual(Sdl.SDL_GetGamepadVendorForID(id), Sdl.SDL_GetGamepadProductForID(id), Sdl.NameOf(id))) continue;
                IntPtr handle = Sdl.SDL_OpenGamepad(id);
                if (handle == IntPtr.Zero) continue;
                Pad p = new Pad();
                p.Id = id;
                p.Handle = handle;
                p.Key = chain != null ? chain[0] : "sdl-" + id;
                p.Name = Sdl.NameOf(id);
                p.Type = Sdl.SDL_GetRealGamepadTypeForID(id);
                p.Vendor = Sdl.SDL_GetGamepadVendorForID(id);
                p.Product = Sdl.SDL_GetGamepadProductForID(id);
                p.CanConvert = chain != null; // unknown origin could be a virtual pad
                p.HasMotion = Sdl.EnableMotion(handle);
                p.Path = path;
                if (!isVirtual || TestSource != null) p.Xusb = XusbPad.Open(path, out p.XusbWhy);
                reportDue = true;
                p.Nodes = DeviceTree.NodesToHide(chain);
                p.Gip = GipAddress(chain);
                // The parent node carries the pad's own address, so pads are not mixed up.
                p.CalibrationKey = string.Join("|", p.Nodes.ToArray());
                // XInput opens the node that holds the XUSB interface; on wired Xbox 360 pads it
                // sits above the two nodes hidden for HID, so games would still see the pad.
                if (p.Xusb != null && p.Xusb.Owner.Length > 0 && !p.Nodes.Contains(p.Xusb.Owner, StringComparer.OrdinalIgnoreCase))
                    p.Nodes.Add(p.Xusb.Owner);
                if (p.CanConvert)
                {
                    calibrations.TryGetValue(p.CalibrationKey, out p.Calibration);
                    remaps.TryGetValue(p.CalibrationKey, out p.Remap);
                }
                PadOptions saved0;
                if (options.TryGetValue(OptionsKey(p), out saved0)) p.Options = saved0.Copy();
                pads[id] = p;
                PadMode saved = ModeFor(p);
                Orphan back;
                if (orphans.TryGetValue(p.Key, out back))
                {
                    orphans.Remove(p.Key);
                    if (back.Pad.Mode == saved && saved != PadMode.Original) { p.Virtual = back.Pad; p.ExUsed = true; } // same virtual pad again
                    else back.Pad.Dispose();
                }
                if (saved != PadMode.Original) fresh.Add(p);
            }
            ApplyInOrder(fresh);
            MatchBattery(Clock.Now);
            List<PadInfo> list = new List<PadInfo>();
            int player = 0;
            // Original Xbox pads were there first and hold the low XInput slots.
            int realXbox = pads.Values.Count(x => x.Virtual == null && (x.Type == 2 || x.Type == 3));
            int xboxBefore = Math.Min(4, realXbox);
            foreach (Pad p in InOrder(pads.Values))
            {
                player++;
                // The driver may not say which slot it gave; then the plug order tells.
                p.Slot = p.Virtual == null || p.Virtual.Mode != PadMode.Xbox ? -1 : p.Virtual.XInputSlot();
                if (p.Slot < 0 && p.Virtual != null && p.Virtual.Mode == PadMode.Xbox && xboxBefore < 4) p.Slot = xboxBefore;
                if (p.PlayerSent != player) { Sdl.SDL_SetGamepadPlayerIndex(p.Handle, player - 1); p.PlayerSent = player; }
                string slotNote = "";
                if (p.Virtual != null && p.Virtual.Mode == PadMode.Xbox)
                {
                    if (p.Slot >= 0 && realXbox > 0 && p.Slot != player - 1)
                        slotNote = L.T("ألعاب XInput تراها اللاعب " + (p.Slot + 1) + " لأن يد Xbox أصلية تسبقها؛ حوّل تلك اليد إلى Xbox أيضًا ليثبت الترتيب",
                            "XInput games see it as player " + (p.Slot + 1) + " because an original Xbox pad comes first; convert that pad to Xbox too to keep the order");
                    xboxBefore++;
                }
                p.Connection = Sdl.SDL_GetGamepadConnectionState(p.Handle);
                PadInfo info = new PadInfo();
                info.Id = p.Id; info.Name = p.Name; info.Type = p.Type;
                info.Battery = p.Battery; info.Power = p.Power; info.Connection = p.Connection;
                info.Mode = ModeFor(p);
                info.Key = p.Key;
                info.Vendor = p.Vendor; info.Product = p.Product;
                info.HasMotion = p.HasMotion;
                info.Converted = p.Virtual != null;
                info.CanConvert = p.CanConvert;
                info.Calibrated = p.Calibration != null;
                info.Remap = p.Remap == null ? null : p.Remap.Copy();
                info.DirectRumble = wgi != null && wgi.HasGip(p.Gip);
                info.Options = p.Options.Copy();
                info.HasLight = CanLight(p);
                // The light is set once the pad is known (Xbox pads need their GIP link first).
                if (!p.LightSent && p.Options.Light >= 0 && info.HasLight) ApplyLight(p, p.Options.Light);
                info.Note = p.Note.Length > 0 ? p.Note : slotNote;
                info.Player = player;
                info.Slot = p.Slot;
                list.Add(info);
            }
            lock (gate) snapshot = list;
            foreach (Pad sp in pads.Values) StopTimedRumble(sp, Clock.Now);
            if (reportDue) WriteReport();
        }

        public void Dispose()
        {
            stop = true;
            hideSignal.Set();
            if (loop.IsAlive) loop.Join(5000);
            if (hideLoop.IsAlive) hideLoop.Join(25000);
        }
    }
}
