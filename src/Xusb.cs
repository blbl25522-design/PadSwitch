using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace PadSwitch
{
    // Reads an Xbox pad straight from its XUSB driver, the way XInput does inside, but for any
    // number of pads and for exactly the pad SDL found (through the device tree, no guessing).
    // SDL reads wired and wireless-adapter Xbox pads through RawInput, where both triggers share
    // one axis and cancel out when pressed together; SDL fixes that only for the pads it manages
    // to match with an XInput slot. These readings give the two triggers apart.
    internal sealed class XusbPad : IDisposable
    {
        private static Guid XusbGuid = new Guid("EC87F1E3-C13B-4100-B5F7-8B84D54260CB");
        private const uint GetState = 0x8000E00C;
        private const uint SetState = 0x8000A010;
        private static readonly IntPtr Invalid = new IntPtr(-1);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Get_Device_Interface_List_SizeW(out int len, ref Guid g, string id, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Get_Device_Interface_ListW(ref Guid g, string id, char[] buf, int len, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
        [DllImport("cfgmgr32.dll")] private static extern int CM_Get_Child(out uint child, uint node, uint flags);
        [DllImport("cfgmgr32.dll")] private static extern int CM_Get_Sibling(out uint sibling, uint node, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Get_Device_IDW(uint node, StringBuilder buf, int len, uint flags);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr CreateFileW(string n, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool DeviceIoControl(IntPtr h, uint code, byte[] i, int il, byte[] o, int ol, out int ret, IntPtr ov);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);

        private IntPtr handle;
        private readonly byte[] input = { 0x01, 0x01, 0x00 };
        public readonly byte[] Raw = new byte[29];
        public readonly string Path;
        public string Owner = "";   // device node that holds the XUSB interface (what XInput opens)
        public static string Why = "";
        private int disagree;

        private XusbPad(IntPtr h, string path) { handle = h; Path = path; }

        public static XusbPad Open(string sdlPath) { string why; return Open(sdlPath, out why); }
        internal static XusbPad ForTest() { return new XusbPad(Invalid, ""); }

        // The XUSB interface that belongs to the pad of an SDL "IG_" HID path, or null.
        // Going up the device tree from the pad, the first branch that holds exactly one
        // XUSB interface is the pad's own (above it, below it or beside it), as long as that
        // branch holds no other Xbox pad. A branch shared with another pad stops the search.
        public static XusbPad Open(string sdlPath, out string why)
        {
            why = "";
            try
            {
                string id = DeviceTree.InstanceId(sdlPath);
                if (id == null || id.IndexOf("IG_", StringComparison.OrdinalIgnoreCase) < 0) { why = "not an XInput pad"; return Done(why, null); }
                bool isVirtual;
                List<string> chain = DeviceTree.Chain(id, out isVirtual);
                if (chain == null || chain.Count < 1) { why = "no device tree"; return Done(why, null); }
                why = string.Join(" <- ", chain.ToArray());
                string path = "", owner = "";
                for (int i = 0; i < chain.Count && i <= 5 && path.Length == 0; i++)
                {
                    uint node;
                    if (CM_Locate_DevNodeW(out node, chain[i], 0) != 0) break;
                    List<string> found = new List<string>(), owners = new List<string>();
                    int pads = 0;
                    Walk(node, 0, found, owners, ref pads);
                    if (pads > 1) { why += " | shared at " + i; break; }
                    if (found.Count == 1) { path = found[0]; owner = owners[0]; why += " | xusb at " + i; }
                    else if (found.Count > 1) { why += " | " + found.Count + " xusb at " + i; break; }
                }
                if (path.Length == 0) { why += " | no xusb interface"; return Done(why, null); }
                IntPtr h = CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                if (h == Invalid) { why += " | open err " + Marshal.GetLastWin32Error() + " " + path; return Done(why, null); }
                XusbPad pad = new XusbPad(h, path);
                pad.Owner = owner;
                if (!pad.Read()) { why += " | read err " + Marshal.GetLastWin32Error(); pad.Dispose(); return Done(why, null); }
                why += " | ok";
                return Done(why, pad);
            }
            catch (Exception e) { why += " | " + e.GetType().Name; return Done(why, null); }
        }

        private static XusbPad Done(string why, XusbPad pad) { Why = why; return pad; }

        // Every XUSB interface and Xbox pad ("HID\...IG_") at or below a node, a few levels deep.
        private static void Walk(uint node, int depth, List<string> found, List<string> owners, ref int pads)
        {
            StringBuilder id = new StringBuilder(512);
            if (CM_Get_Device_IDW(node, id, id.Capacity, 0) != 0) return;
            string s = id.ToString();
            if (s.StartsWith(@"HID\", StringComparison.OrdinalIgnoreCase) && s.IndexOf("IG_", StringComparison.OrdinalIgnoreCase) >= 0) pads++;
            int len;
            if (CM_Get_Device_Interface_List_SizeW(out len, ref XusbGuid, s, 0) == 0 && len > 1)
            {
                char[] buf = new char[len];
                if (CM_Get_Device_Interface_ListW(ref XusbGuid, s, buf, len, 0) == 0)
                    foreach (string one in new string(buf).Split('\0')) if (one.Length > 0) { found.Add(one); owners.Add(s); }
            }
            if (depth >= 4) return;
            uint child;
            if (CM_Get_Child(out child, node, 0) != 0) return;
            do Walk(child, depth + 1, found, owners, ref pads);
            while (CM_Get_Sibling(out child, child, 0) == 0);
        }

        public bool Read()
        {
            int got;
            return handle != Invalid && DeviceIoControl(handle, GetState, input, input.Length, Raw, Raw.Length, out got, IntPtr.Zero) && got >= 17;
        }

        // Sets the motors through the driver, like XInputSetState but for any pad and while
        // PadSwitch is in the background. large: left (low-frequency) motor, small: right.
        public bool Vibrate(byte large, byte small)
        {
            int got;
            byte[] b = { 0x00, 0x00, large, small, 0x02 };
            return handle != Invalid && DeviceIoControl(handle, SetState, b, b.Length, null, 0, out got, IntPtr.Zero);
        }

        public short LX { get { return BitConverter.ToInt16(Raw, 15); } }
        public short RX { get { return BitConverter.ToInt16(Raw, 19); } }

        // A safety net: the sticks SDL reads must agree with the driver's. If they keep
        // disagreeing while a stick is pushed, this is not the same pad and is dropped.
        public bool Agrees(short sdlLX, short sdlRX)
        {
            int d = Math.Max(Math.Abs(sdlLX - LX), Math.Abs(sdlRX - RX));
            bool pushed = Math.Max(Math.Max(Math.Abs((int)sdlLX), Math.Abs((int)sdlRX)), Math.Max(Math.Abs((int)LX), Math.Abs((int)RX))) > 16000;
            if (d > 12000 && pushed) disagree++;
            else if (pushed) disagree = 0;
            return disagree < 60;
        }

        public string Hex() { return BitConverter.ToString(Raw); }

        public void Dispose()
        {
            if (handle != Invalid) { CloseHandle(handle); handle = Invalid; }
        }
    }
}
