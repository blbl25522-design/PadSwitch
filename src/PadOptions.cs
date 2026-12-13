using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PadSwitch
{
    // Per-pad comfort settings.
    internal sealed class PadOptions
    {
        public int Rumble = 100; // percent of the game's rumble that reaches the pad; 0 = off
        public int Light = -1;   // light brightness in percent; -1 = leave the pad's own light alone
        public int Color = DefaultColor; // PlayStation light bar colour, 0xRRGGBB
        public bool Motion = true; // gyro and accelerometer reach a virtual PS4 pad
        public const int DefaultColor = 0x0040FF;

        public PadOptions Copy() { return new PadOptions { Rumble = Rumble, Light = Light, Color = Color, Motion = Motion }; }
        public bool IsDefault { get { return Rumble == 100 && Light < 0 && Motion; } }

        // Colour dimmed to the brightness, as the pad should show it.
        public int Shown(int percent)
        {
            int r = (Color >> 16) & 255, g = (Color >> 8) & 255, b = Color & 255;
            return ((r * percent / 100) << 16) | ((g * percent / 100) << 8) | (b * percent / 100);
        }

        // Scales one 0..65535 motor value.
        public ushort Scale(ushort motor) { return (ushort)(motor * Math.Max(0, Math.Min(100, Rumble)) / 100); }

        public string Serialize() { return Rumble + "," + Light + "," + Color.ToString("X6") + "," + (Motion ? "1" : "0"); }

        public static PadOptions Parse(string text)
        {
            string[] parts = text.Split(',');
            int rumble, light, color = DefaultColor;
            if (parts.Length < 2 || parts.Length > 4 || !int.TryParse(parts[0], out rumble) || !int.TryParse(parts[1], out light)) return null;
            if (parts.Length >= 3 && !int.TryParse(parts[2], System.Globalization.NumberStyles.HexNumber, null, out color)) return null;
            if (parts.Length == 4 && parts[3] != "0" && parts[3] != "1") return null;
            if (rumble < 0 || rumble > 100 || light < -1 || light > 100 || color < 0 || color > 0xFFFFFF) return null;
            return new PadOptions { Rumble = rumble, Light = light, Color = color, Motion = parts.Length < 4 || parts[3] == "1" };
        }
    }

    internal static class PadOptionsStore
    {
        public static string File_ = Path.Combine( // tests point it elsewhere
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"PadSwitch\pad-options.txt");

        public static Dictionary<string, PadOptions> Load()
        {
            Dictionary<string, PadOptions> all = new Dictionary<string, PadOptions>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(File_)) return all;
                foreach (string line in File.ReadAllLines(File_, Encoding.UTF8))
                {
                    string[] parts = line.Split('\t');
                    if (parts.Length != 2) continue;
                    PadOptions o = PadOptions.Parse(parts[1]);
                    if (o != null && !o.IsDefault) all[parts[0]] = o;
                }
            }
            catch (Exception) { }
            return all;
        }

        public static void Save(Dictionary<string, PadOptions> all)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File_));
            File.WriteAllLines(File_, all.Select(p => p.Key + "\t" + p.Value.Serialize()).ToArray(), Encoding.UTF8);
        }
    }
}
