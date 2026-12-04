using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PadSwitch
{
    // Which output each input drives. Inputs 0..20 are SDL buttons, 21 and 22 are the triggers.
    internal sealed class Remap
    {
        public const int LT = 21, RT = 22, Count = 23, None = -1;
        private const int Pressed = 9830; // a trigger past 30% counts as a press

        public readonly int[] Target = new int[Count];
        public bool SwapSticks;

        public Remap() { for (int i = 0; i < Count; i++) Target[i] = i; }

        public Remap Copy()
        {
            Remap r = new Remap();
            Array.Copy(Target, r.Target, Count);
            r.SwapSticks = SwapSticks;
            return r;
        }

        public bool IsIdentity
        {
            get
            {
                if (SwapSticks) return false;
                for (int i = 0; i < Count; i++) if (Target[i] != i) return false;
                return true;
            }
        }

        public PadState Apply(PadState s)
        {
            uint buttons = 0;
            int lt = 0, rt = 0;
            for (int src = 0; src < Count; src++)
            {
                int t = Target[src];
                if (t == None) continue;
                int analog;
                if (src < LT) analog = (s.Buttons & (1u << src)) != 0 ? 32767 : 0;
                else analog = Math.Max(0, (int)(src == LT ? s.LT : s.RT));
                if (t < LT) { if (analog > (src < LT ? 0 : Pressed)) buttons |= 1u << t; }
                else if (t == LT) lt = Math.Max(lt, analog);
                else rt = Math.Max(rt, analog);
            }
            s.Buttons = buttons;
            s.LT = (short)lt;
            s.RT = (short)rt;
            if (SwapSticks)
            {
                short x = s.LX, y = s.LY;
                s.LX = s.RX; s.LY = s.RY;
                s.RX = x; s.RY = y;
            }
            return s;
        }

        public string Serialize()
        {
            return string.Join(",", Target.Select(t => t.ToString()).ToArray()) + (SwapSticks ? ",swap" : "");
        }

        public static Remap Parse(string text)
        {
            string[] parts = text.Split(',');
            if (parts.Length < Count) return null;
            Remap r = new Remap();
            for (int i = 0; i < Count; i++)
            {
                int t;
                if (!int.TryParse(parts[i], out t) || t < None || t >= Count) return null;
                r.Target[i] = t;
            }
            r.SwapSticks = parts.Length > Count && parts[Count] == "swap";
            return r;
        }
    }

    internal static class RemapStore
    {
        private static readonly string File_ = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"PadSwitch\remap.txt");

        public static Dictionary<string, Remap> Load()
        {
            Dictionary<string, Remap> all = new Dictionary<string, Remap>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(File_)) return all;
                foreach (string line in File.ReadAllLines(File_, Encoding.UTF8))
                {
                    string[] parts = line.Split('\t');
                    if (parts.Length != 2) continue;
                    Remap r = Remap.Parse(parts[1]);
                    if (r != null && !r.IsIdentity) all[parts[0]] = r;
                }
            }
            catch (Exception) { }
            return all;
        }

        public static void Save(Dictionary<string, Remap> all)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File_));
            File.WriteAllLines(File_, all.Select(p => p.Key + "\t" + p.Value.Serialize()).ToArray(), Encoding.UTF8);
        }
    }
}
