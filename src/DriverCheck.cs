using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace PadSwitch
{
    // Looks at the drivers and tools PadSwitch depends on, once at start, for the pad report and
    // for one plain warning in the window when something is likely to break conversion.
    internal static class DriverCheck
    {
        private static Guid BusGuid = new Guid("96E42B22-F5E9-42F8-B043-ED0F932F014F");

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Get_Device_Interface_List_SizeW(out int len, ref Guid g, string id, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Get_Device_Interface_ListW(ref Guid g, string id, char[] buf, int len, uint flags);

        public static readonly Version Recommended = new Version(1, 21);

        public sealed class Result
        {
            public int Buses;
            public Version Vigem;           // the ViGEmBus.sys Windows loads; null if missing
            public Version HidHide;         // null if missing
            public bool HidHideBusy;          // HidHide refused us: its window is open
            public string HidHideState = ""; // "cloak on/off, inverse on/off, PadSwitch allowed yes/no"
            public bool Inverse;
            public List<string> Tools = new List<string>();
            public List<string> Report = new List<string>();
            public string Warning = "";     // one line for the window, empty when all is well
        }

        public static volatile Result Last;

        // Bus copies: a ViGEmBus that was installed again by different programs leaves several.
        public static int CountBuses()
        {
            int len;
            if (CM_Get_Device_Interface_List_SizeW(out len, ref BusGuid, null, 0) != 0 || len <= 1) return 0;
            char[] buf = new char[len];
            if (CM_Get_Device_Interface_ListW(ref BusGuid, null, buf, len, 0) != 0) return 0;
            int n = 0;
            foreach (string s in new string(buf).Split('\0')) if (s.Length > 0) n++;
            return n;
        }

        private static Version FileVersionOf(string driver)
        {
            try
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"drivers\" + driver);
                if (!File.Exists(path)) return null;
                FileVersionInfo v = FileVersionInfo.GetVersionInfo(path);
                return new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart);
            }
            catch (Exception) { return null; }
        }

        // Programs that also take over pads; two of them at once usually means doubled or dead pads.
        private static readonly string[][] OtherTools = {
            new[] { "DS4Windows", "DS4Windows" },
            new[] { "xdc06serv", "reWASD (its service)" },
            new[] { "x360ce", "x360ce" },
            new[] { "InputMapper", "InputMapper" },
            new[] { "DSX", "DualSenseX" },
            new[] { "steam", "Steam (Steam Input can convert pads again)" },
        };

        public static Result Run(string hidHideCli)
        {
            Result r = new Result();
            r.Buses = CountBuses();
            r.Vigem = FileVersionOf("ViGEmBus.sys");
            r.HidHide = FileVersionOf("HidHide.sys");
            if (r.HidHide != null && File.Exists(hidHideCli))
            {
                string state = RunCli(hidHideCli, "--cloak-state --inv-state --app-list");
                r.Inverse = state.Contains("--inv-on");
                bool allowed = state.IndexOf(System.Windows.Forms.Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0;
                r.HidHideBusy = HidHide.Busy(state);
                // While HidHide is busy nothing can be read, so say only that.
                r.HidHideState = r.HidHideBusy && !state.Contains("--cloak-") ? "busy: the HidHide window is open, close it"
                    : (state.Contains("--cloak-on") ? "hiding on" : state.Contains("--cloak-off") ? "hiding off" : "state unknown")
                    + ", inverse " + (r.Inverse ? "ON" : "off") + ", PadSwitch allowed: " + (allowed ? "yes" : "not yet");
            }
            foreach (string[] t in OtherTools)
                try { if (Process.GetProcessesByName(t[0]).Length > 0) r.Tools.Add(t[1]); }
                catch (Exception) { }

            r.Report.Add("ViGEmBus: " + (r.Vigem == null ? "not installed" : "driver " + r.Vigem) + ", bus copies: " + r.Buses
                + (r.Buses > 1 ? "  <- should be 1" : "") + (r.Vigem != null && r.Vigem < Recommended ? "  <- older than " + Recommended : ""));
            r.Report.Add("HidHide: " + (r.HidHide == null ? "not installed" : "driver " + r.HidHide + (r.HidHideState.Length > 0 ? ", " + r.HidHideState : "")));
            r.Report.Add("Other pad tools running: " + (r.Tools.Count == 0 ? "none" : string.Join(", ", r.Tools.ToArray())));

            r.Warning = WarningFor(r);
            Last = r;
            return r;
        }

        public static string WarningFor(Result r)
        {
            if (r.Vigem == null) return "";
            if (r.Inverse)
                return L.T("خيار Inverse مفعّل في HidHide، فلن يعمل الإخفاء. أطفئه من برنامج HidHide.",
                    "HidHide's Inverse option is on, so hiding will not work. Turn it off in the HidHide app.");
            foreach (string t in r.Tools)
                if (!t.StartsWith("Steam") && !t.StartsWith("reWASD")) // these two run all the time once installed
                    return L.T(t + " يعمل الآن، وقد تظهر الأيادي مرتين أو لا تعمل. أغلقه أثناء استخدام PadSwitch.",
                        t + " is running, so pads may show twice or stop working. Close it while using PadSwitch.");
            if (r.Buses > 1)
                return L.T("ViGEmBus مثبت " + r.Buses + " مرات، والصحيح مرة واحدة. أعد تثبيت آخر إصدار منه إذا لم تعمل الأيادي الافتراضية.",
                    "ViGEmBus is installed " + r.Buses + " times; it should be once. Reinstall its latest version if virtual pads do not work.");
            if (r.Vigem < Recommended)
                return L.T("إصدار ViGEmBus قديم (" + r.Vigem + "). ثبّت آخر إصدار منه ثم أعد تشغيل الجهاز.",
                    "ViGEmBus is old (" + r.Vigem + "). Install its latest version, then restart the PC.");
            return "";
        }

        private static string RunCli(string cli, string args)
        {
            try
            {
                ProcessStartInfo si = new ProcessStartInfo(cli, args);
                si.UseShellExecute = false;
                si.CreateNoWindow = true;
                si.RedirectStandardOutput = true;
                si.RedirectStandardError = true;
                si.StandardOutputEncoding = Encoding.UTF8;
                using (Process p = Process.Start(si))
                {
                    System.Threading.Tasks.Task<string> err = p.StandardError.ReadToEndAsync();
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(5000);
                    return output + err.Result;
                }
            }
            catch (Exception) { return ""; }
        }
    }
}
