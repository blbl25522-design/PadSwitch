using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace PadSwitch
{
    // ---------------------------------------------------------------- SDL3
    internal static class Sdl
    {
        private const string Dll = "SDL3.dll";
        private const CallingConvention C = CallingConvention.Cdecl;
        public const uint InitGamepad = 0x2000;

        [DllImport(Dll, CallingConvention = C)] public static extern void SDL_SetMainReady();
        [DllImport(Dll, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool SDL_Init(uint flags);
        [DllImport(Dll, CallingConvention = C)] public static extern void SDL_Quit();
        [DllImport(Dll, CallingConvention = C)] public static extern int SDL_GetVersion();
        [DllImport(Dll, CallingConvention = C)] private static extern IntPtr SDL_GetError();
        [DllImport(Dll, CallingConvention = C, CharSet = CharSet.Ansi)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_SetHint(string name, string value);
        [DllImport(Dll, CallingConvention = C)] public static extern void SDL_free(IntPtr p);
        [DllImport(Dll, CallingConvention = C)] public static extern void SDL_UpdateGamepads();
        [DllImport(Dll, CallingConvention = C)] public static extern void SDL_FlushEvents(uint min, uint max);
        [DllImport(Dll, CallingConvention = C)] public static extern void SDL_SetGamepadEventsEnabled([MarshalAs(UnmanagedType.I1)] bool enabled);
        [DllImport(Dll, CallingConvention = C)] public static extern void SDL_SetJoystickEventsEnabled([MarshalAs(UnmanagedType.I1)] bool enabled);
        [DllImport(Dll, CallingConvention = C)] private static extern IntPtr SDL_GetGamepads(out int count);
        [DllImport(Dll, CallingConvention = C)] private static extern IntPtr SDL_GetGamepadPathForID(uint id);
        [DllImport(Dll, CallingConvention = C)] private static extern IntPtr SDL_GetGamepadNameForID(uint id);
        [DllImport(Dll, CallingConvention = C)] public static extern ushort SDL_GetGamepadVendorForID(uint id);
        [DllImport(Dll, CallingConvention = C)] public static extern ushort SDL_GetGamepadProductForID(uint id);
        [DllImport(Dll, CallingConvention = C)] public static extern int SDL_GetRealGamepadTypeForID(uint id);
        [DllImport(Dll, CallingConvention = C)] public static extern IntPtr SDL_OpenGamepad(uint id);
        [DllImport(Dll, CallingConvention = C)] public static extern void SDL_CloseGamepad(IntPtr pad);
        [DllImport(Dll, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool SDL_GamepadConnected(IntPtr pad);
        [DllImport(Dll, CallingConvention = C)] public static extern short SDL_GetGamepadAxis(IntPtr pad, int axis);
        [DllImport(Dll, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool SDL_GetGamepadButton(IntPtr pad, int button);
        [DllImport(Dll, CallingConvention = C)] public static extern int SDL_GetGamepadPowerInfo(IntPtr pad, out int percent);
        [DllImport(Dll, CallingConvention = C)] public static extern int SDL_GetGamepadConnectionState(IntPtr pad);
        [DllImport(Dll, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool SDL_RumbleGamepad(IntPtr pad, ushort low, ushort high, uint ms);
        [DllImport(Dll, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool SDL_SetGamepadLED(IntPtr pad, byte red, byte green, byte blue);
        [DllImport(Dll, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool SDL_SetGamepadPlayerIndex(IntPtr pad, int index);
        [DllImport(Dll, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_GamepadHasSensor(IntPtr pad, int type);
        [DllImport(Dll, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_SetGamepadSensorEnabled(IntPtr pad, int type, [MarshalAs(UnmanagedType.I1)] bool enabled);
        [DllImport(Dll, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SDL_GetGamepadSensorData(IntPtr pad, int type, [Out] float[] data, int count);
        private const int SensorAccel = 1, SensorGyro = 2;

        // Turns on the pad's motion sensors; false when it has no gyro.
        public static bool EnableMotion(IntPtr pad)
        {
            if (!SDL_GamepadHasSensor(pad, SensorGyro) || !SDL_SetGamepadSensorEnabled(pad, SensorGyro, true)) return false;
            if (SDL_GamepadHasSensor(pad, SensorAccel)) SDL_SetGamepadSensorEnabled(pad, SensorAccel, true);
            return true;
        }

        // SDL gives rad/s and m/s^2 in its own axes, which are the DualShock 4's axes.
        public static Motion ReadMotion(IntPtr pad)
        {
            float[] g = new float[3], a = new float[3];
            SDL_GetGamepadSensorData(pad, SensorGyro, g, 3);
            SDL_GetGamepadSensorData(pad, SensorAccel, a, 3);
            return Motion.FromSdl(g, a);
        }

        public static void ReadMotionRaw(IntPtr pad, float[] gyro, float[] accel)
        {
            SDL_GetGamepadSensorData(pad, SensorGyro, gyro, 3);
            SDL_GetGamepadSensorData(pad, SensorAccel, accel, 3);
        }

        public static string Utf8(IntPtr p)
        {
            if (p == IntPtr.Zero) return "";
            int n = 0;
            while (Marshal.ReadByte(p, n) != 0) n++;
            byte[] b = new byte[n];
            Marshal.Copy(p, b, 0, n);
            return Encoding.UTF8.GetString(b);
        }

        public static string PathOf(uint id) { return Utf8(SDL_GetGamepadPathForID(id)); }
        public static string NameOf(uint id) { return Utf8(SDL_GetGamepadNameForID(id)); }

        public static uint[] Gamepads()
        {
            int n;
            IntPtr p = SDL_GetGamepads(out n);
            if (p == IntPtr.Zero) return new uint[0];
            uint[] ids = new uint[n];
            for (int i = 0; i < n; i++) ids[i] = unchecked((uint)Marshal.ReadInt32(p, i * 4));
            SDL_free(p);
            return ids;
        }

        public static bool GameInput = false;
        public static Dictionary<string, string> ExtraHints = new Dictionary<string, string>(); // probes only

        public static void Start()
        {
            SDL_SetMainReady();
            // Keep reading while a game has the focus.
            SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
            SDL_SetHint("SDL_JOYSTICK_THREAD", "1");
            // RawInput exposes a device path and is not limited to four pads.
            SDL_SetHint("SDL_JOYSTICK_RAWINPUT", "1");
            SDL_SetHint("SDL_JOYSTICK_WGI", "0");
            SDL_SetHint("SDL_JOYSTICK_GAMEINPUT", GameInput ? "1" : "0");
            // Full Sony reports: needed for the battery level over Bluetooth.
            SDL_SetHint("SDL_JOYSTICK_ENHANCED_REPORTS", "1");
            foreach (KeyValuePair<string, string> h in ExtraHints) SDL_SetHint(h.Key, h.Value);
            if (!SDL_Init(InitGamepad)) throw new InvalidOperationException("SDL: " + Utf8(SDL_GetError()));
            SDL_SetGamepadEventsEnabled(false);
            SDL_SetJoystickEventsEnabled(false);
        }

        public static PadState Read(IntPtr pad)
        {
            PadState s = new PadState();
            for (int i = 0; i <= 20; i++)
                if (SDL_GetGamepadButton(pad, i)) s.Buttons |= 1u << i;
            s.LX = SDL_GetGamepadAxis(pad, 0);
            s.LY = SDL_GetGamepadAxis(pad, 1);
            s.RX = SDL_GetGamepadAxis(pad, 2);
            s.RY = SDL_GetGamepadAxis(pad, 3);
            s.LT = SDL_GetGamepadAxis(pad, 4);
            s.RT = SDL_GetGamepadAxis(pad, 5);
            return s;
        }
    }

    // ------------------------------------------------- Windows device tree
    internal static class DeviceTree
    {
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
        [DllImport("cfgmgr32.dll")] private static extern int CM_Get_Parent(out uint parent, uint node, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Get_Device_IDW(uint node, StringBuilder buf, int len, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Get_DevNode_Registry_PropertyW(uint node, uint prop, IntPtr type, StringBuilder buf, ref int bytes, uint flags);
        private const uint ServiceProperty = 5;

        // \\?\HID#VID_x#instance#{guid}  ->  HID\VID_x\instance
        public static string InstanceId(string path)
        {
            if (string.IsNullOrEmpty(path) || !(path.StartsWith(@"\\?\") || path.StartsWith(@"\\.\"))) return null;
            string s = path.Substring(4);
            int brace = s.IndexOf("#{", s.IndexOf('#') + 1, StringComparison.Ordinal);
            if (brace > 0) s = s.Substring(0, brace);
            return s.Replace('#', '\\').ToUpperInvariant();
        }

        // Returns null when Windows does not know the device.
        public static List<string> Chain(string instanceId, out bool isVirtual)
        {
            isVirtual = false;
            uint node;
            if (instanceId == null || CM_Locate_DevNodeW(out node, instanceId, 0) != 0) return null;
            List<string> chain = new List<string>();
            for (int depth = 0; depth < 16; depth++)
            {
                StringBuilder id = new StringBuilder(512);
                if (CM_Get_Device_IDW(node, id, id.Capacity, 0) == 0) chain.Add(id.ToString());
                StringBuilder service = new StringBuilder(256);
                int bytes = 512;
                if (CM_Get_DevNode_Registry_PropertyW(node, ServiceProperty, IntPtr.Zero, service, ref bytes, 0) == 0
                    && string.Equals(service.ToString(), "ViGEmBus", StringComparison.OrdinalIgnoreCase))
                    isVirtual = true;
                uint parent;
                if (CM_Get_Parent(out parent, node, 0) != 0) break;
                node = parent;
            }
            return chain;
        }

        // XInput opens the parent of "IG_" devices, so both nodes must be hidden.
        public static List<string> NodesToHide(List<string> chain)
        {
            List<string> nodes = new List<string>();
            if (chain == null || chain.Count == 0) return nodes;
            nodes.Add(chain[0]);
            if (chain.Count > 1 && chain[0].IndexOf("IG_", StringComparison.OrdinalIgnoreCase) >= 0) nodes.Add(chain[1]);
            return nodes;
        }
    }

    // -------------------------------------------------------------- ViGEm
    internal sealed class VigemBus : IDisposable
    {
        private static readonly Guid BusGuid = new Guid("96E42B22-F5E9-42F8-B043-ED0F932F014F");
        private static readonly IntPtr Invalid = new IntPtr(-1);
        private const uint W = 2, RW = 3;
        private IntPtr handle = Invalid;

        [StructLayout(LayoutKind.Sequential)]
        private struct InterfaceData { public int Size; public Guid Guid; public int Flags; public IntPtr Reserved; }

        [DllImport("setupapi.dll", SetLastError = true)] private static extern IntPtr SetupDiGetClassDevsW(ref Guid g, IntPtr e, IntPtr w, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)] private static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr dev, ref Guid g, uint index, ref InterfaceData data);
        [DllImport("setupapi.dll", SetLastError = true)] private static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr set, ref InterfaceData data, IntPtr detail, int size, out int needed, IntPtr dev);
        [DllImport("setupapi.dll")] private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr CreateFileW(string n, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool DeviceIoControl(IntPtr h, uint code, IntPtr i, int il, IntPtr o, int ol, IntPtr ret, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetOverlappedResult(IntPtr h, IntPtr ov, out int bytes, bool wait);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr CreateEventW(IntPtr sa, bool manual, bool initial, IntPtr name);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] private static extern bool CancelIoEx(IntPtr h, IntPtr ov);

        private static uint Code(uint function, uint access) { return (0x2Au << 16) | (access << 14) | (function << 2); }

        public static volatile bool TestMissing; // tests: act as if ViGEmBus were not running

        public VigemBus() : this(0) { }

        // skip: how many working buses to pass over, to try another copy when one fails.
        public VigemBus(int skip)
        {
            int working = 0;
            if (TestMissing) throw new InvalidOperationException(L.T("تعذر الاتصال بـ ViGEmBus. تأكد من أنه مثبت ويعمل.", "Could not connect to ViGEmBus. Make sure it is installed and running."));
            Guid g = BusGuid;
            IntPtr set = SetupDiGetClassDevsW(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (set == Invalid) throw new Win32Exception();
            try
            {
                InterfaceData data = new InterfaceData();
                data.Size = Marshal.SizeOf(typeof(InterfaceData));
                for (uint i = 0; handle == Invalid && SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref data); i++)
                {
                    int needed;
                    SetupDiGetDeviceInterfaceDetailW(set, ref data, IntPtr.Zero, 0, out needed, IntPtr.Zero);
                    if (needed <= 0) continue;
                    IntPtr detail = Marshal.AllocHGlobal(needed);
                    try
                    {
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetailW(set, ref data, detail, needed, out needed, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(IntPtr.Add(detail, 4));
                        handle = CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000 | 0x80, IntPtr.Zero);
                    }
                    finally { Marshal.FreeHGlobal(detail); }
                    if (handle == Invalid) continue;
                    byte[] version = Packet(8, 1);
                    if (Io(Code(0x803, W), version, false) != 0 || working++ < skip) { CloseHandle(handle); handle = Invalid; }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            if (handle == Invalid) throw new InvalidOperationException(L.T("تعذر الاتصال بـ ViGEmBus. تأكد من أنه مثبت ويعمل.", "Could not connect to ViGEmBus. Make sure it is installed and running."));
        }

        private static byte[] Packet(int size, uint second)
        {
            byte[] b = new byte[size];
            BitConverter.GetBytes(size).CopyTo(b, 0);
            BitConverter.GetBytes(second).CopyTo(b, 4);
            return b;
        }

        // Returns a Win32 error code; 0 means success. Safe from several threads.
        private int Io(uint code, byte[] packet, bool output)
        {
            IntPtr buffer = Marshal.AllocHGlobal(packet.Length);
            int ovSize = Marshal.SizeOf(typeof(NativeOverlapped));
            IntPtr ov = Marshal.AllocHGlobal(ovSize);
            IntPtr ev = CreateEventW(IntPtr.Zero, true, false, IntPtr.Zero);
            try
            {
                if (ev == IntPtr.Zero) return Marshal.GetLastWin32Error();
                Marshal.Copy(packet, 0, buffer, packet.Length);
                NativeOverlapped n = new NativeOverlapped();
                n.EventHandle = ev;
                Marshal.StructureToPtr(n, ov, false);
                if (!DeviceIoControl(handle, code, buffer, packet.Length, output ? buffer : IntPtr.Zero, output ? packet.Length : 0, IntPtr.Zero, ov))
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error != 997) return error; // 997: ERROR_IO_PENDING
                }
                int bytes;
                if (!GetOverlappedResult(handle, ov, out bytes, true)) return Marshal.GetLastWin32Error();
                if (output) Marshal.Copy(buffer, packet, 0, packet.Length);
                return 0;
            }
            finally
            {
                if (ev != IntPtr.Zero) CloseHandle(ev);
                Marshal.FreeHGlobal(ov);
                Marshal.FreeHGlobal(buffer);
            }
        }

        // product 0 = the usual id; tests pass their own so the engine can tell their pad apart.
        // vendor 0 = the usual one (Sony for PS4, Microsoft for Xbox).
        public VirtualPad Plug(PadMode mode, ushort product = 0, ushort vendor = 0)
        {
            if (TestMissing) throw new InvalidOperationException(L.T("تعذر الاتصال بـ ViGEmBus. تأكد من أنه مثبت ويعمل.", "Could not connect to ViGEmBus. Make sure it is installed and running."));
            bool ds4 = mode == PadMode.Ps4;
            if (product == 0) product = (ushort)(ds4 ? 0x05C4 : 0x028E);
            if (vendor == 0) vendor = (ushort)(ds4 ? 0x054C : 0x045E);
            int error = 0;
            for (uint serial = 1; serial <= 64; serial++)
            {
                byte[] p = Packet(16, serial);
                BitConverter.GetBytes(ds4 ? 2 : 0).CopyTo(p, 8);
                BitConverter.GetBytes(vendor).CopyTo(p, 12);
                BitConverter.GetBytes(product).CopyTo(p, 14);
                error = Io(Code(0x801, W), p, false);
                if (error != 0) continue; // serial in use
                error = Io(Code(0x804, W), Packet(8, serial), false);
                if (error != 0 && error != 87) // 87: driver too old for this call
                {
                    Unplug(serial);
                    throw new Win32Exception(error);
                }
                return new VirtualPad(this, serial, mode, vendor, product);
            }
            throw new Win32Exception(error);
        }

        internal int Unplug(uint serial) { return Io(Code(0x802, W), Packet(8, serial), false); }

        // The DualShock 4 report with motion (DS4_REPORT_EX, 63 bytes); needs ViGEmBus 1.17 or later.
        private const int ExSize = 8 + 63;
        internal int SubmitEx(uint serial, byte[] report)
        {
            byte[] p = Packet(ExSize, serial);
            report.CopyTo(p, 8);
            return Io(Code(0xA03, W), p, false);
        }

        internal int Submit(uint serial, PadMode mode, byte[] report)
        {
            byte[] p = Packet(20, serial);
            report.CopyTo(p, 8);
            return Io(Code(mode == PadMode.Ps4 ? 0xA03u : 0xA02u, W), p, false);
        }

        // Blocks until a game changes the rumble or the pad is unplugged.
        internal int WaitRumble(uint serial, PadMode mode, out byte large, out byte small)
        {
            bool ds4 = mode == PadMode.Ps4;
            byte[] p = Packet(ds4 ? 16 : 12, serial);
            int error = Io(ds4 ? Code(0xA04, W) : Code(0xA01, RW), p, true);
            large = ds4 ? p[9] : p[8];
            small = ds4 ? p[8] : p[9];
            return error;
        }

        internal int UserIndex(uint serial, out uint index)
        {
            byte[] p = Packet(12, serial);
            BitConverter.GetBytes(uint.MaxValue).CopyTo(p, 8); // stays "unknown" if the driver writes nothing
            int error = Io(Code(0xA07, RW), p, true);
            index = BitConverter.ToUInt32(p, 8);
            return error;
        }

        public void Dispose()
        {
            if (handle == Invalid) return;
            CancelIoEx(handle, IntPtr.Zero);
            CloseHandle(handle); // the driver also removes any pad this handle owns
            handle = Invalid;
        }
    }

    internal sealed class VirtualPad : IDisposable
    {
        private readonly VigemBus bus;
        private readonly Thread rumbleThread;
        private volatile bool closed;
        private int rumble; // large << 8 | small
        public readonly uint Serial;
        public readonly PadMode Mode;

        // The XInput player slot (0-3) Windows gave this virtual Xbox pad, or -1.
        public int XInputSlot()
        {
            uint i;
            return Mode == PadMode.Xbox && !closed && bus.UserIndex(Serial, out i) == 0 && i < 4 ? (int)i : -1;
        }
        public readonly ushort Vendor, Product;
        private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

        internal VirtualPad(VigemBus bus, uint serial, PadMode mode, ushort vendor, ushort product)
        {
            this.bus = bus;
            Serial = serial;
            Mode = mode;
            Vendor = vendor;
            Product = product;
            rumbleThread = new Thread(RumbleLoop);
            rumbleThread.IsBackground = true;
            rumbleThread.Start();
        }

        public int Rumble { get { return Thread.VolatileRead(ref rumble); } }

        private void RumbleLoop()
        {
            int failures = 0;
            while (!closed)
            {
                byte large, small;
                int error = bus.WaitRumble(Serial, Mode, out large, out small);
                if (error == 0)
                {
                    failures = 0;
                    Thread.VolatileWrite(ref rumble, (large << 8) | small);
                }
                else
                {
                    if (error == 5 || error == 995 || ++failures > 20) return;
                    Thread.Sleep(50);
                }
            }
        }

        public int Submit(PadState s) { return bus.Submit(Serial, Mode, Mode == PadMode.Ps4 ? Mapper.ToDs4(s) : Mapper.ToXbox(s)); }

        // PS4 only: buttons plus gyro and accelerometer. The timestamp counts in 16/3 microseconds, as on a real pad.
        public int Submit(PadState s, Motion m, int battery)
        {
            ushort stamp = (ushort)(clock.ElapsedTicks * 3000000L / 16 / System.Diagnostics.Stopwatch.Frequency);
            return bus.SubmitEx(Serial, Mapper.ToDs4Ex(s, m, stamp, battery));
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            bus.Unplug(Serial);
            rumbleThread.Join(1000);
        }
    }
}
