using System;

namespace PadSwitch
{
    internal enum PadShape { Xbox, Xbox360, Ps4, Ps5, SwitchPro, JoyCon, EightBitDo, GameSir, Ps3, JoyConLeft, JoyConRight, SteamController }

    // Pads PadSwitch recognises, for their picture and name: by USB id first, then by the
    // name SDL gives, then by SDL's type. Anything else gets the usual Xbox picture.
    internal static class KnownPads
    {
        private sealed class Entry
        {
            public ushort Vendor, Product;
            public string Name;
            public PadShape Shape;
            public Entry(ushort v, ushort p, string n, PadShape s) { Vendor = v; Product = p; Name = n; Shape = s; }
        }

        private const ushort Sony = 0x054C, Microsoft = 0x045E, Nintendo = 0x057E, Valve = 0x28DE;

        private static readonly Entry[] All = {
            new Entry(Sony, 0x0268, "DualShock 3", PadShape.Ps3),
            new Entry(Sony, 0x05C4, "DualShock 4", PadShape.Ps4),
            new Entry(Sony, 0x09CC, "DualShock 4 v2", PadShape.Ps4),
            new Entry(Sony, 0x0BA0, "DualShock 4 (USB adapter)", PadShape.Ps4),
            new Entry(Sony, 0x0CE6, "DualSense", PadShape.Ps5),
            new Entry(Sony, 0x0DF2, "DualSense Edge", PadShape.Ps5),
            new Entry(Microsoft, 0x028E, "Xbox 360", PadShape.Xbox360),
            new Entry(Microsoft, 0x0719, "Xbox 360 Wireless", PadShape.Xbox360),
            new Entry(Microsoft, 0x02D1, "Xbox One", PadShape.Xbox),
            new Entry(Microsoft, 0x02DD, "Xbox One", PadShape.Xbox),
            new Entry(Microsoft, 0x02EA, "Xbox One S", PadShape.Xbox),
            new Entry(Microsoft, 0x02E3, "Xbox Elite", PadShape.Xbox),
            new Entry(Microsoft, 0x0B00, "Xbox Elite Series 2", PadShape.Xbox),
            new Entry(Microsoft, 0x0B05, "Xbox Elite Series 2", PadShape.Xbox),
            new Entry(Microsoft, 0x0B12, "Xbox Series X|S", PadShape.Xbox),
            new Entry(Microsoft, 0x0B13, "Xbox Series X|S", PadShape.Xbox),
            new Entry(Nintendo, 0x2009, "Switch Pro Controller", PadShape.SwitchPro),
            new Entry(Nintendo, 0x2006, "Joy-Con (L)", PadShape.JoyConLeft),
            new Entry(Nintendo, 0x2007, "Joy-Con (R)", PadShape.JoyConRight),
            new Entry(Nintendo, 0x2008, "Joy-Con (L+R)", PadShape.JoyCon),
            new Entry(Valve, 0x1102, "Steam Controller", PadShape.SteamController),
            new Entry(Valve, 0x1142, "Steam Controller (wireless)", PadShape.SteamController),
            new Entry(Valve, 0x1106, "Steam Controller (Bluetooth)", PadShape.SteamController),
        };

        public static int Count { get { return All.Length; } }

        private static Entry Find(ushort vendor, ushort product)
        {
            foreach (Entry e in All) if (e.Vendor == vendor && e.Product == product) return e;
            return null;
        }

        private static bool Has(string name, string part) { return name != null && name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }

        // SDL types: 2 Xbox 360, 3 Xbox One, 4 PS3, 5 PS4, 6 PS5, 7 Switch Pro, 8-10 Joy-Con.
        public static PadShape ShapeOf(ushort vendor, ushort product, int sdlType, string name)
        {
            Entry e = Find(vendor, product);
            if (e != null) return e.Shape;
            if (Has(name, "8BitDo") && Has(name, "Ultimate")) return PadShape.EightBitDo;
            if (Has(name, "GameSir")) return PadShape.GameSir;
            if (Has(name, "Steam Controller")) return PadShape.SteamController;
            if (sdlType == 8) return PadShape.JoyConLeft;
            if (sdlType == 9) return PadShape.JoyConRight;
            if (Has(name, "Joy-Con")) return PadShape.JoyCon;
            if (sdlType == 6) return PadShape.Ps5;
            if (sdlType == 4) return PadShape.Ps3;
            if (sdlType == 5) return PadShape.Ps4;
            if (sdlType == 7) return PadShape.SwitchPro;
            if (sdlType == 10) return PadShape.JoyCon;
            if (sdlType == 2) return PadShape.Xbox360;
            return PadShape.Xbox;
        }

        public static PadShape ShapeOf(ushort vendor, ushort product, int sdlType) { return ShapeOf(vendor, product, sdlType, null); }

        public static string NameOf(ushort vendor, ushort product)
        {
            Entry e = Find(vendor, product);
            return e == null ? null : e.Name;
        }
    }
}
