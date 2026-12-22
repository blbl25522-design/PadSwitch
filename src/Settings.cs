using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PadSwitch
{
    // The interface language. Arabic is the default.
    internal static class L
    {
        public static volatile bool English;
        public static string T(string arabic, string english) { return English ? english : arabic; }
    }

    // Remembers the hide option, the language and each pad's chosen mode between runs.
    // The player order: one pad key per line, player 1 first.
    internal static class PlayerOrderStore
    {
        public static string File_ = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"PadSwitch\player-order.txt");

        public static List<string> Load()
        {
            List<string> keys = new List<string>();
            try
            {
                if (File.Exists(File_))
                    foreach (string line in File.ReadAllLines(File_, Encoding.UTF8))
                        if (line.Trim().Length > 0) keys.Add(line.Trim());
            }
            catch (Exception) { }
            return keys;
        }

        public static void Save(List<string> keys)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File_));
            File.WriteAllLines(File_, keys.ToArray(), new UTF8Encoding(false));
        }
    }

    internal static class SettingsStore
    {
        public static string File_ = Path.Combine( // tests point it elsewhere
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"PadSwitch\settings.txt");
        private static readonly object Gate = new object();

        public static bool LoadEnglish() { return LoadValue("lang") == "en"; }
        public static void SaveEnglish(bool english) { SaveValue("lang", english ? "en" : "ar"); }

        // One "key=value" line; "" when missing.
        public static string LoadValue(string key)
        {
            try
            {
                if (File.Exists(File_))
                    foreach (string line in File.ReadAllLines(File_, Encoding.UTF8))
                        if (line.StartsWith(key + "=")) return line.Substring(key.Length + 1);
            }
            catch (Exception) { }
            return "";
        }

        // Rewrites only that line and keeps everything else.
        public static void SaveValue(string key, string value)
        {
            lock (Gate)
            {
                List<string> lines = File.Exists(File_)
                    ? new List<string>(File.ReadAllLines(File_, Encoding.UTF8)) : new List<string> { "hide=1" };
                lines.RemoveAll(x => x.StartsWith(key + "="));
                lines.Add(key + "=" + value);
                Directory.CreateDirectory(Path.GetDirectoryName(File_));
                File.WriteAllLines(File_, lines.ToArray(), Encoding.UTF8);
            }
        }

        public static bool LoadHide()
        {
            try
            {
                if (!File.Exists(File_)) return true; // hiding avoids duplicate pads, so it is the default
                foreach (string line in File.ReadAllLines(File_, Encoding.UTF8))
                    if (line.StartsWith("hide=")) return line == "hide=1";
            }
            catch (Exception) { }
            return true;
        }

        public static Dictionary<string, PadMode> LoadModes()
        {
            Dictionary<string, PadMode> modes = new Dictionary<string, PadMode>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(File_)) return modes;
                foreach (string line in File.ReadAllLines(File_, Encoding.UTF8))
                {
                    if (!line.StartsWith("mode=")) continue;
                    string[] parts = line.Substring(5).Split('\t');
                    PadMode m;
                    if (parts.Length == 2 && Enum.TryParse(parts[1], out m)) modes[parts[0]] = m;
                }
            }
            catch (Exception) { }
            return modes;
        }

        public static void Save(bool hide, Dictionary<string, PadMode> modes)
        {
            Save(hide, modes, PadMode.Original, false, "");
        }

        // An explicit "Original" is kept only when other pads default to something else.
        public static void Save(bool hide, Dictionary<string, PadMode> modes, PadMode others, bool unique, string profile)
        {
            List<string> lines = new List<string>();
            lines.Add("hide=" + (hide ? "1" : "0"));
            lines.Add("lang=" + (L.English ? "en" : "ar"));
            lines.Add("theme=" + (Theme.Dark ? "dark" : "light"));
            if (others != PadMode.Original) lines.Add("default=" + others);
            if (unique) lines.Add("unique=1");
            if (!string.IsNullOrEmpty(profile)) lines.Add("profile=" + profile);
            foreach (KeyValuePair<string, PadMode> kv in modes)
                if (kv.Value != others) lines.Add("mode=" + kv.Key + "\t" + kv.Value);
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(File_));
                File.WriteAllLines(File_, lines.ToArray(), Encoding.UTF8);
            }
        }
    }
}
