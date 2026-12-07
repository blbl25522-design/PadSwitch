using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PadSwitch
{
    // Moves a drifting stick's resting point back to the centre. Each side of the
    // new centre is stretched to the full range, so every direction stays usable.
    internal sealed class Calibration
    {
        private const double DeadZone = 0.10;
        public const int MaxCentre = 30000;  // beyond this, one side has almost no travel left
        public const int MaxMovement = 2500; // more than this while measuring: stick was touched
        public readonly short LX, LY, RX, RY;

        public Calibration(short lx, short ly, short rx, short ry) { LX = lx; LY = ly; RX = rx; RY = ry; }

        private static double Norm(short v, short centre)
        {
            double d = (double)v - centre;
            return d >= 0 ? d / (32767.0 - centre) : d / (centre + 32768.0);
        }

        private static short Denorm(double v)
        {
            v = Math.Max(-1, Math.Min(1, v));
            return (short)Math.Round(v < 0 ? v * 32768 : v * 32767);
        }

        private static void Stick(ref short x, ref short y, short cx, short cy)
        {
            double nx = Norm(x, cx), ny = Norm(y, cy);
            double size = Math.Sqrt(nx * nx + ny * ny);
            double k = size <= DeadZone ? 0 : (size - DeadZone) / (1 - DeadZone) / size;
            x = Denorm(nx * k);
            y = Denorm(ny * k);
        }

        public PadState Apply(PadState s)
        {
            Stick(ref s.LX, ref s.LY, LX, LY);
            Stick(ref s.RX, ref s.RY, RX, RY);
            return s;
        }
    }

    // Collects stick samples while the pad is left alone.
    internal sealed class Measurement
    {
        private readonly int[] min = { int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue };
        private readonly int[] max = { int.MinValue, int.MinValue, int.MinValue, int.MinValue };
        private readonly long[] sum = new long[4];
        private int count;
        public long EndsAt = -1;

        public void Add(PadState s)
        {
            int[] v = { s.LX, s.LY, s.RX, s.RY };
            for (int i = 0; i < 4; i++)
            {
                min[i] = Math.Min(min[i], v[i]);
                max[i] = Math.Max(max[i], v[i]);
                sum[i] += v[i];
            }
            count++;
        }

        // Returns null and a message when the result cannot be trusted.
        public Calibration Finish(out string problem)
        {
            problem = "";
            if (count == 0) { problem = L.T("تعذر القياس", "Measuring failed"); return null; }
            for (int i = 0; i < 4; i++)
                if (max[i] - min[i] > Calibration.MaxMovement) { problem = L.T("تحركت العصا، أعد المعايرة", "A stick moved, calibrate again"); return null; }
            short[] c = sum.Select(x => (short)(x / count)).ToArray();
            if (c.Any(x => Math.Abs((int)x) > Calibration.MaxCentre)) { problem = L.T("الانحراف أكبر من أن يُصحَّح", "The drift is too large to correct"); return null; }
            return new Calibration(c[0], c[1], c[2], c[3]);
        }
    }

    internal static class CalibrationStore
    {
        public static string File_ = Path.Combine( // tests point it elsewhere
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"PadSwitch\calibration.txt");

        public static Dictionary<string, Calibration> Load()
        {
            Dictionary<string, Calibration> all = new Dictionary<string, Calibration>(StringComparer.OrdinalIgnoreCase);
            string[] lines;
            // A damaged or locked file means "no calibration", never a stopped app.
            try { if (!File.Exists(File_)) return all; lines = File.ReadAllLines(File_, Encoding.UTF8); }
            catch (Exception) { return all; }
            foreach (string line in lines)
            {
                string[] parts = line.Split('\t');
                if (parts.Length != 5) continue;
                short[] v = new short[4];
                bool ok = true;
                for (int i = 0; i < 4; i++)
                    ok &= short.TryParse(parts[i + 1], out v[i]) && Math.Abs((int)v[i]) <= Calibration.MaxCentre;
                if (ok) all[parts[0]] = new Calibration(v[0], v[1], v[2], v[3]);
            }
            return all;
        }

        public static void Save(Dictionary<string, Calibration> all)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File_));
            File.WriteAllLines(File_, all.Select(p => string.Join("\t", new string[] { p.Key,
                p.Value.LX.ToString(), p.Value.LY.ToString(), p.Value.RX.ToString(), p.Value.RY.ToString() })).ToArray(), Encoding.UTF8);
        }
    }
}
