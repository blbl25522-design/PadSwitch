using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PadSwitch
{
    // A saved set of pad types: for the pads it names, and (optionally) for every other pad.
    // Built-in profiles have ids starting with "*"; the user's own use their name as id.
    internal sealed class PadProfile
    {
        public string Id = "", Name = "";
        public PadMode? Others;          // null: leave pads the profile does not name as they are
        public Dictionary<string, PadMode> Pads = new Dictionary<string, PadMode>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // pad names, for editing
        public bool UniqueIds, Hide;

        public bool BuiltIn { get { return Id.StartsWith("*"); } }
        public const string XboxId = "*xbox", Ps4Id = "*ps4", OriginalId = "*original", BrawlhallaId = "*brawlhalla";

        public static PadProfile All(PadMode mode)
        {
            PadProfile p = new PadProfile();
            p.Others = mode;
            p.Id = mode == PadMode.Xbox ? XboxId : mode == PadMode.Ps4 ? Ps4Id : OriginalId;
            p.Name = Title(p.Id);
            return p;
        }

        // Brawlhalla (Adobe AIR) ignores DirectInput pads while any XInput pad is present,
        // and mixes up pads with the same product id. So: every pad becomes a PS4 pad with
        // its own id, and the originals are hidden. Tested in the real game with 8 pads.
        public static PadProfile Brawlhalla()
        {
            PadProfile p = new PadProfile();
            p.Id = BrawlhallaId;
            p.Name = Title(p.Id);
            p.Others = PadMode.Ps4;
            p.UniqueIds = true;
            p.Hide = true;
            return p;
        }

        public static List<PadProfile> BuiltIns()
        {
            return new List<PadProfile> { All(PadMode.Xbox), All(PadMode.Ps4), All(PadMode.Original), Brawlhalla() };
        }

        public static string Title(string id)
        {
            switch (id)
            {
                case XboxId: return L.T("الكل Xbox", "All Xbox");
                case Ps4Id: return L.T("الكل PS4", "All PS4");
                case OriginalId: return L.T("الكل أصلي (بدون تحويل)", "All original (no conversion)");
                case BrawlhallaId: return L.T("Brawlhalla (حتى 8 لاعبين)", "Brawlhalla (up to 8 players)");
                default: return id;
            }
        }

        public PadProfile Copy()
        {
            PadProfile p = new PadProfile { Id = Id, Name = Name, Others = Others, UniqueIds = UniqueIds, Hide = Hide };
            foreach (KeyValuePair<string, PadMode> kv in Pads) p.Pads[kv.Key] = kv.Value;
            foreach (KeyValuePair<string, string> kv in Labels) p.Labels[kv.Key] = kv.Value;
            return p;
        }

        public static bool ValidName(string name)
        {
            return name != null && name.Trim().Length > 0 && name.Trim().Length <= 40 && !name.Trim().StartsWith("*")
                && name.IndexOfAny(new[] { '\r', '\n', '\t', '[', ']' }) < 0;
        }
    }

    // profiles.txt:  [name] / others=Xbox|Ps4|Original / pad=key<TAB>mode<TAB>label
    internal static class ProfileStore
    {
        public static string File_ = Path.Combine( // tests point it elsewhere
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"PadSwitch\profiles.txt");

        public static List<PadProfile> Load()
        {
            List<PadProfile> all = new List<PadProfile>();
            try
            {
                if (!File.Exists(File_)) return all;
                PadProfile cur = null;
                foreach (string raw in File.ReadAllLines(File_, Encoding.UTF8))
                {
                    string line = raw.TrimEnd();
                    if (line.StartsWith("[") && line.EndsWith("]"))
                    {
                        string name = line.Substring(1, line.Length - 2);
                        cur = PadProfile.ValidName(name) && !all.Any(x => x.Id == name.Trim()) ? new PadProfile { Id = name.Trim(), Name = name.Trim() } : null;
                        if (cur != null) all.Add(cur);
                        continue;
                    }
                    if (cur == null) continue;
                    PadMode m;
                    if (line.StartsWith("others=") && Enum.TryParse(line.Substring(7), out m)) cur.Others = m;
                    else if (line.StartsWith("pad="))
                    {
                        string[] parts = line.Substring(4).Split('\t');
                        if (parts.Length >= 2 && parts[0].Length > 0 && Enum.TryParse(parts[1], out m))
                        {
                            cur.Pads[parts[0]] = m;
                            if (parts.Length >= 3) cur.Labels[parts[0]] = parts[2];
                        }
                    }
                }
            }
            catch (Exception) { } // a damaged file must not stop PadSwitch
            return all;
        }

        public static void Save(List<PadProfile> all)
        {
            List<string> lines = new List<string>();
            foreach (PadProfile p in all.Where(x => !x.BuiltIn))
            {
                lines.Add("[" + p.Id + "]");
                if (p.Others.HasValue) lines.Add("others=" + p.Others.Value);
                foreach (KeyValuePair<string, PadMode> kv in p.Pads)
                {
                    string label;
                    p.Labels.TryGetValue(kv.Key, out label);
                    lines.Add("pad=" + kv.Key + "\t" + kv.Value + "\t" + (label ?? "").Replace("\t", " "));
                }
                lines.Add("");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(File_));
            File.WriteAllLines(File_, lines.ToArray(), Encoding.UTF8);
        }
    }

    // A keyboard key (with Ctrl / Alt / Shift) and / or a pad button combination per profile.
    internal sealed class ProfileShortcut
    {
        public string Id = "";
        public System.Windows.Forms.Keys Key;   // Keys.None: no keyboard shortcut
        public uint Combo;                      // 0: no pad combination

        private static readonly string[][] ButtonNames = {
            new[] { "A/✕", "A/✕" }, new[] { "B/○", "B/○" }, new[] { "X/□", "X/□" }, new[] { "Y/△", "Y/△" },
            new[] { "Back/Share", "Back/Share" }, new[] { "Home/PS", "Home/PS" }, new[] { "Start/Options", "Start/Options" },
            new[] { "L3", "L3" }, new[] { "R3", "R3" }, new[] { "LB/L1", "LB/L1" }, new[] { "RB/R1", "RB/R1" },
            new[] { "↑", "↑" }, new[] { "↓", "↓" }, new[] { "←", "←" }, new[] { "→", "→" },
            new[] { "Share/Mute", "Share/Mute" }, new[] { "P1", "P1" }, new[] { "P2", "P2" }, new[] { "P3", "P3" }, new[] { "P4", "P4" },
            new[] { L.T("لوحة اللمس", "Touchpad"), "Touchpad" } };

        public static string ComboText(uint combo)
        {
            List<string> parts = new List<string>();
            for (int i = 0; i < ButtonNames.Length; i++) if ((combo & (1u << i)) != 0) parts.Add(i == 20 ? L.T("لوحة اللمس", "Touchpad") : ButtonNames[i][0]);
            return string.Join(" + ", parts.ToArray());
        }

        public static string KeyText(System.Windows.Forms.Keys k)
        {
            if (k == System.Windows.Forms.Keys.None) return "";
            List<string> parts = new List<string>();
            if ((k & System.Windows.Forms.Keys.Control) != 0) parts.Add("Ctrl");
            if ((k & System.Windows.Forms.Keys.Alt) != 0) parts.Add("Alt");
            if ((k & System.Windows.Forms.Keys.Shift) != 0) parts.Add("Shift");
            System.Windows.Forms.Keys code = k & System.Windows.Forms.Keys.KeyCode;
            string name = code >= System.Windows.Forms.Keys.D0 && code <= System.Windows.Forms.Keys.D9 ? ((int)(code - System.Windows.Forms.Keys.D0)).ToString()
                : code >= System.Windows.Forms.Keys.NumPad0 && code <= System.Windows.Forms.Keys.NumPad9 ? "Num " + (int)(code - System.Windows.Forms.Keys.NumPad0)
                : code.ToString();
            parts.Add(name);
            return string.Join("+", parts.ToArray());
        }

        // A shortcut needs Ctrl, Alt or Shift, unless it is a function key (F1..F24).
        public static bool ValidKey(System.Windows.Forms.Keys k)
        {
            System.Windows.Forms.Keys code = k & System.Windows.Forms.Keys.KeyCode;
            if (code == System.Windows.Forms.Keys.None || code == System.Windows.Forms.Keys.ControlKey || code == System.Windows.Forms.Keys.ShiftKey
                || code == System.Windows.Forms.Keys.Menu || code == System.Windows.Forms.Keys.LWin || code == System.Windows.Forms.Keys.RWin) return false;
            bool fkey = code >= System.Windows.Forms.Keys.F1 && code <= System.Windows.Forms.Keys.F24;
            return fkey || (k & (System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.Alt | System.Windows.Forms.Keys.Shift)) != 0;
        }

        public static bool ValidCombo(uint c)
        {
            int n = 0;
            for (int i = 0; i < 21; i++) if ((c & (1u << i)) != 0) n++;
            return n >= 2;
        }
    }

    // shortcuts.txt:  profile id <TAB> keys (number) <TAB> combo (hex)
    internal static class ShortcutStore
    {
        public static string File_ = Path.Combine( // tests point it elsewhere
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"PadSwitch\shortcuts.txt");

        public static List<ProfileShortcut> Load()
        {
            List<ProfileShortcut> all = new List<ProfileShortcut>();
            try
            {
                if (!File.Exists(File_)) return all;
                foreach (string line in File.ReadAllLines(File_, Encoding.UTF8))
                {
                    string[] p = line.Split('\t');
                    int key;
                    uint combo;
                    if (p.Length != 3 || p[0].Length == 0 || !int.TryParse(p[1], out key)
                        || !uint.TryParse(p[2], System.Globalization.NumberStyles.HexNumber, null, out combo)) continue;
                    ProfileShortcut s = new ProfileShortcut { Id = p[0], Key = (System.Windows.Forms.Keys)key, Combo = combo };
                    if (s.Key != System.Windows.Forms.Keys.None && !ProfileShortcut.ValidKey(s.Key)) s.Key = System.Windows.Forms.Keys.None;
                    if (s.Combo != 0 && !ProfileShortcut.ValidCombo(s.Combo)) s.Combo = 0;
                    if (s.Key != System.Windows.Forms.Keys.None || s.Combo != 0) all.Add(s);
                }
            }
            catch (Exception) { }
            return all;
        }

        public static void Save(List<ProfileShortcut> all)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File_));
            File.WriteAllLines(File_, all.Where(s => s.Key != System.Windows.Forms.Keys.None || s.Combo != 0)
                .Select(s => s.Id + "\t" + (int)s.Key + "\t" + s.Combo.ToString("X")).ToArray(), Encoding.UTF8);
        }
    }
}
