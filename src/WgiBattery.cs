using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Windows.Foundation;
using Windows.Gaming.Input;
using Windows.Gaming.Input.Custom;
using Windows.Gaming.Input.Preview;

namespace PadSwitch
{
    internal static class Clock
    {
        public static long Now { get { return Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency; } }
    }

    // One controller as Windows.Gaming.Input sees it. WGI reports the battery of every
    // Xbox pad, while SDL only gets it for the four pads that have an XInput slot.
    internal sealed class WgiPad
    {
        public string Key;
        public ushort Vendor, Product;
        public int Percent = -1, Power; // Power uses SDL's power state numbers
        private long pressAt = -1;
        // Last time a button was pressed (Clock.Now); written by the WGI thread.
        public long PressAt { get { return Interlocked.Read(ref pressAt); } set { Interlocked.Exchange(ref pressAt, value); } }
    }

    // Windows hands every Xbox wireless pad to this factory as a GIP provider whose id
    // ("GIP:<address>") matches the pad's USB device. That gives an exact way to send it
    // rumble, also for pads past the four XInput slots that SDL cannot reach.
    internal sealed class GipFactory : ICustomGameControllerFactory
    {
        private sealed class Tag : IGameController
        {
            public string Address;
#pragma warning disable 67
            public event TypedEventHandler<IGameController, Headset> HeadsetConnected;
            public event TypedEventHandler<IGameController, Headset> HeadsetDisconnected;
            public event TypedEventHandler<IGameController, Windows.System.UserChangedEventArgs> UserChanged;
#pragma warning restore 67
            public Headset Headset { get { return null; } }
            public bool IsWireless { get { return true; } }
            public Windows.System.User User { get { return null; } }
        }

        private readonly Dictionary<string, GipGameControllerProvider> pads =
            new Dictionary<string, GipGameControllerProvider>(StringComparer.OrdinalIgnoreCase);

        public object CreateGameController(IGameControllerProvider provider)
        {
            Tag tag = new Tag();
            GipGameControllerProvider gip = provider as GipGameControllerProvider;
            string id = GameControllerProviderInfo.GetProviderId(provider) ?? "";
            if (gip != null && id.StartsWith("GIP:", StringComparison.OrdinalIgnoreCase))
            {
                tag.Address = id.Substring(4);
                lock (pads) pads[tag.Address] = gip;
            }
            return tag;
        }

        public void OnGameControllerAdded(IGameController value) { }

        public void OnGameControllerRemoved(IGameController value)
        {
            Tag tag = value as Tag;
            if (tag != null && tag.Address != null) lock (pads) pads.Remove(tag.Address);
        }

        public bool Has(string address) { lock (pads) return pads.ContainsKey(address); }

        public string LightError = ""; // why Windows refused the official call, for the card

        // Brightness of the Xbox button light in percent; 0 turns it off.
        public bool Light(string address, int percent)
        {
            GipGameControllerProvider gip;
            lock (pads) if (!pads.TryGetValue(address, out gip)) return false;
            percent = Math.Max(0, Math.Min(100, percent));
            // Windows' own call for the home button light (0..100).
            try
            {
                LegacyGipGameControllerProvider legacy = LegacyGipGameControllerProvider.FromGameControllerProvider(gip);
                if (legacy != null)
                {
                    legacy.SetHomeLedIntensity((byte)percent);
                    LightError = "";
                    return true;
                }
                LightError = "no GIP access";
            }
            catch (Exception e) { LightError = "0x" + e.HResult.ToString("X8"); }
            // Fallback: the raw GIP LED command (unused, mode 0 off / 1 on, brightness up to 47).
            try
            {
                if (!gip.IsConnected) return false;
                gip.SendMessage(GipMessageClass.Command, 0x0A, new byte[] { 0x00, (byte)(percent == 0 ? 0 : 1), (byte)(percent * 47 / 100) });
            }
            catch (Exception) { }
            return false;
        }

        // Motor strengths 0..255; ms 0 stops. Returns false when the pad is unknown.
        public bool Rumble(string address, int low, int high, int ms)
        {
            GipGameControllerProvider gip;
            lock (pads) if (!pads.TryGetValue(address, out gip)) return false;
            try
            {
                if (!gip.IsConnected) return false;
                byte duration = ms <= 0 ? (byte)0 : (byte)Math.Min(255, Math.Max(1, ms / 10));
                byte l = (byte)(Math.Max(0, Math.Min(255, low)) * 100 / 255), h = (byte)(Math.Max(0, Math.Min(255, high)) * 100 / 255);
                if (ms <= 0) l = h = 0;
                // GIP rumble: motor mask, left and right trigger, left and right motor, duration (10 ms), delay, repeat
                gip.SendMessage(GipMessageClass.Command, 0x09, new byte[] { 0x00, 0x0F, 0, 0, l, h, duration, 0, 0 });
                return true;
            }
            catch (Exception) { return false; }
        }
    }

    internal sealed class WgiBattery : IDisposable
    {
        private readonly GipFactory gip = new GipFactory();
        private readonly HashSet<int> registered = new HashSet<int>();

        public bool Rumble(string address, int low, int high, int ms)
        {
            return address != null && gip.Rumble(address, low, high, ms);
        }

        public bool HasGip(string address) { return address != null && gip.Has(address); }

        public bool Light(string address, int percent) { return address != null && gip.Light(address, percent); }
        public string LightError { get { return gip.LightError; } }

        private sealed class Entry
        {
            public RawGameController Pad;
            public WgiPad Info;
            public bool[] Buttons;
            public GameControllerSwitchPosition[] Switches;
            public double[] Axes;
            public uint Last;
        }

        private readonly object gate = new object();
        private readonly Thread thread;
        private volatile bool stop;
        private List<WgiPad> snapshot = new List<WgiPad>();

        public WgiBattery()
        {
            thread = new Thread(Run);
            thread.IsBackground = true;
            thread.Start();
        }

        public List<WgiPad> Snapshot { get { lock (gate) return snapshot; } }

        private void Run()
        {
            try { Work(); }
            catch (Exception) { } // WGI missing or broken: SDL's own battery data still works
        }

        private void Work()
        {
            // Windows fills the list only after a program subscribes to it.
            RawGameController.RawGameControllerAdded += delegate { };
            Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
            long nextList = 0;
            while (!stop)
            {
                long now = Clock.Now;
                if (now >= nextList)
                {
                    Refresh(entries);
                    nextList = now + 2000;
                }
                foreach (Entry e in entries.Values)
                {
                    try
                    {
                        e.Pad.GetCurrentReading(e.Buttons, e.Switches, e.Axes);
                        uint bits = 0;
                        for (int i = 0; i < e.Buttons.Length && i < 32; i++) if (e.Buttons[i]) bits |= 1u << i;
                        if (bits != e.Last)
                        {
                            if (bits != 0) e.Info.PressAt = now;
                            e.Last = bits;
                        }
                    }
                    catch (Exception) { }
                }
                Thread.Sleep(15);
            }
        }

        private void Refresh(Dictionary<string, Entry> entries)
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (RawGameController c in RawGameController.RawGameControllers)
            {
                int model = (c.HardwareVendorId << 16) | c.HardwareProductId;
                // Only Microsoft pads speak GIP; 028E is the virtual Xbox 360 pad.
                if (c.HardwareVendorId == 0x045E && c.HardwareProductId != 0x028E && registered.Add(model))
                {
                    try { GameControllerFactoryManager.RegisterCustomFactoryForHardwareId(gip, c.HardwareVendorId, c.HardwareProductId); }
                    catch (Exception) { }
                }
                string key = c.NonRoamableId;
                seen.Add(key);
                Entry e;
                if (!entries.TryGetValue(key, out e))
                {
                    e = new Entry();
                    e.Pad = c;
                    e.Info = new WgiPad { Key = key, Vendor = c.HardwareVendorId, Product = c.HardwareProductId };
                    e.Buttons = new bool[c.ButtonCount];
                    e.Switches = new GameControllerSwitchPosition[c.SwitchCount];
                    e.Axes = new double[c.AxisCount];
                    entries[key] = e;
                }
                Windows.Devices.Power.BatteryReport b = c.TryGetBatteryReport();
                e.Info.Percent = -1;
                if (b != null && b.Status != Windows.System.Power.BatteryStatus.NotPresent)
                {
                    int? full = b.FullChargeCapacityInMilliwattHours, left = b.RemainingCapacityInMilliwattHours;
                    if (full.HasValue && left.HasValue && full.Value > 0)
                        e.Info.Percent = Math.Max(0, Math.Min(100, (int)Math.Round(left.Value * 100.0 / full.Value)));
                    e.Info.Power = b.Status == Windows.System.Power.BatteryStatus.Charging ? 3
                        : b.Status == Windows.System.Power.BatteryStatus.Idle ? 4 : 1;
                }
            }
            foreach (string key in new List<string>(entries.Keys)) if (!seen.Contains(key)) entries.Remove(key);
            List<WgiPad> list = new List<WgiPad>();
            // Live objects: PressAt keeps updating between list refreshes.
            foreach (Entry e in entries.Values) list.Add(e.Info);
            lock (gate) snapshot = list;
        }

        public void Dispose()
        {
            stop = true;
            if (thread.IsAlive) thread.Join(1000);
        }
    }
}
