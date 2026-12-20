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
        private static readonly IntPtr Invalid = new IntPtr(-1);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Get_Device_Interface_List_SizeW(out int len, ref Guid g, string id, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Get_Device_Interface_ListW(ref Guid g, string id, char[] buf, int len, uint flags);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr CreateFileW(string n, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool DeviceIoControl(IntPtr h, uint code, byte[] i, int il, byte[] o, int ol, out int ret, IntPtr ov);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);

        private IntPtr handle;
        private readonly byte[] input = { 0x01, 0x01, 0x00 };
        public readonly byte[] Raw = new byte[29];
        public readonly string Path;
        public static string Why = "";

        private XusbPad(IntPtr h, string path) { handle = h; Path = path; }

        // The XUSB interface of the device above an SDL "IG_" HID path, or null.
        public static XusbPad Open(string sdlPath)
        {
            try
            {
                string id = DeviceTree.InstanceId(sdlPath);
                if (id == null || id.IndexOf("IG_", StringComparison.OrdinalIgnoreCase) < 0) return null;
                bool isVirtual;
                List<string> chain = DeviceTree.Chain(id, out isVirtual);
                if (chain == null || chain.Count < 2) { Why = "no chain"; return null; }
                Why = string.Join(" <- ", chain.ToArray());
                string path = "";
                for (int i = 1; i < chain.Count && i <= 3 && path.Length == 0; i++)
                {
                    int len;
                    if (CM_Get_Device_Interface_List_SizeW(out len, ref XusbGuid, chain[i], 0) != 0 || len <= 1) continue;
                    char[] buf = new char[len];
                    if (CM_Get_Device_Interface_ListW(ref XusbGuid, chain[i], buf, len, 0) == 0) path = new string(buf).Split('\0')[0];
                }
                if (path.Length == 0) { Why += " | no xusb interface"; return null; }
                IntPtr h = CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                if (h == Invalid) { Why += " | open err " + Marshal.GetLastWin32Error() + " " + path; return null; }
                XusbPad pad = new XusbPad(h, path);
                if (!pad.Read()) { Why += " | read err " + Marshal.GetLastWin32Error(); pad.Dispose(); return null; }
                return pad;
            }
            catch (Exception) { return null; }
        }

        public bool Read()
        {
            int got;
            return handle != Invalid && DeviceIoControl(handle, GetState, input, input.Length, Raw, Raw.Length, out got, IntPtr.Zero) && got >= 17;
        }

        public string Hex() { return BitConverter.ToString(Raw); }

        public void Dispose()
        {
            if (handle != Invalid) { CloseHandle(handle); handle = Invalid; }
        }
    }
}
