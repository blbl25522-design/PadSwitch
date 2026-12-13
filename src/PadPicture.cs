using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace PadSwitch
{
    // A photo of the pad. Whatever is pressed glows green in its real place on the photo,
    // the stick dots move with the sticks, and the triggers fill as they are pulled.
    internal sealed class PadPicture : Control
    {
        // Spots in the 395-pixel-wide crop each photo was cut from: x, y, radius.
        private sealed class Layout_
        {
            public string File;
            public float[][] Spots = new float[21][]; // by SDL button
            public float[] LeftStick, RightStick;
            public float[] Touchpad;                   // x, y, w, h
        }

        private static float[] P(float x, float y, float r) { return new[] { x, y, r }; }

        private static Layout_ Make(string file, float[] south, float[] east, float[] west, float[] north,
            float[] back, float[] guide, float[] start, float[] lb, float[] rb,
            float[] up, float[] down, float[] left, float[] right, float[] misc, float[] ls, float[] rs)
        {
            Layout_ l = new Layout_ { File = file, LeftStick = ls, RightStick = rs };
            float[][] s = { south, east, west, north, back, guide, start, null, null, lb, rb, up, down, left, right, misc };
            for (int i = 0; i < s.Length; i++) l.Spots[i] = s[i];
            return l;
        }

        private static readonly Dictionary<PadShape, Layout_> Layouts = new Dictionary<PadShape, Layout_>
        {
            { PadShape.Ps4, Touch(Make("ps4", P(308, 111, 12), P(335, 85, 12), P(281, 85, 12), P(308, 58, 12),
                P(118, 47, 7), P(192, 140, 8), P(268, 47, 7), P(80, 24, 14), P(305, 24, 14),
                P(78, 64, 9), P(78, 106, 9), P(57, 85, 9), P(100, 85, 9), null, P(132, 135, 26), P(255, 135, 26)), 137, 32, 120, 63) },
            { PadShape.Ps5, Touch(Make("ps5", P(308, 110, 12), P(335, 83, 12), P(283, 83, 12), P(308, 58, 12),
                P(114, 44, 7), P(200, 131, 8), P(281, 44, 7), P(87, 22, 14), P(305, 22, 14),
                P(87, 62, 9), P(87, 102, 9), P(66, 82, 9), P(107, 82, 9), P(200, 152, 6), P(137, 127, 25), P(255, 127, 25)), 127, 22, 145, 73) },
            { PadShape.Xbox, Make("xbox", P(294, 100, 12), P(319, 76, 12), P(269, 76, 12), P(294, 51, 12),
                P(172, 76, 7), P(200, 41, 12), P(226, 76, 7), P(115, 12, 14), P(285, 12, 14),
                P(151, 115, 8), P(151, 148, 8), P(134, 131, 8), P(169, 131, 8), P(200, 95, 6), P(106, 75, 25), P(245, 127, 25)) },
            { PadShape.Xbox360, Make("x360", P(298, 98, 12), P(325, 73, 12), P(272, 73, 12), P(298, 48, 12),
                P(163, 75, 7), P(200, 74, 18), P(237, 75, 7), P(105, 17, 14), P(295, 17, 14),
                P(148, 110, 9), P(148, 144, 9), P(131, 127, 9), P(165, 127, 9), null, P(101, 72, 24), P(248, 127, 24)) },
            { PadShape.SwitchPro, Make("pro", P(283, 90, 12), P(309, 66, 12), P(257, 66, 12), P(283, 43, 12),
                P(145, 41, 7), P(213, 65, 7), P(232, 41, 7), P(95, 11, 14), P(295, 11, 14),
                P(136, 94, 8), P(136, 129, 8), P(119, 111, 8), P(154, 111, 8), P(164, 65, 7), P(94, 64, 24), P(230, 111, 24)) },
            { PadShape.JoyCon, Make("joycon", P(265, 77, 9), P(285, 61, 9), P(246, 61, 9), P(265, 42, 9),
                P(146, 26, 6), P(252, 161, 8), P(242, 26, 6), P(125, 6, 12), P(265, 6, 12),
                P(123, 102, 9), P(123, 136, 9), P(105, 119, 9), P(141, 119, 9), P(134, 161, 7), P(123, 59, 20), P(266, 120, 20)) },
            { PadShape.EightBitDo, Make("8bitdo", P(287, 90, 12), P(312, 66, 12), P(262, 66, 12), P(287, 43, 12),
                P(165, 65, 7), P(191, 38, 10), P(215, 65, 7), P(82, 10, 14), P(292, 10, 14),
                P(142, 95, 8), P(142, 130, 8), P(125, 112, 8), P(160, 112, 8), P(190, 81, 6), P(92, 65, 25), P(239, 111, 25)) },
            { PadShape.GameSir, Make("gamesir", P(295, 85, 12), P(319, 62, 12), P(271, 62, 12), P(295, 40, 12),
                P(178, 61, 7), P(202, 35, 10), P(226, 61, 7), P(115, 10, 14), P(282, 10, 14),
                P(154, 92, 8), P(154, 126, 8), P(136, 109, 8), P(171, 109, 8), P(202, 130, 6), P(109, 60, 25), P(252, 107, 25)) },
        };

        private static Layout_ Touch(Layout_ l, float x, float y, float w, float h) { l.Touchpad = new[] { x, y, w, h }; return l; }

        private static readonly Dictionary<string, Image> Photos = new Dictionary<string, Image>();

        private static Image Photo(string file)
        {
            Image img;
            if (Photos.TryGetValue(file, out img)) return img;
            try
            {
                using (Stream s = typeof(PadPicture).Assembly.GetManifestResourceStream("PadSwitch.pads." + file + ".png"))
                    img = s == null ? null : new Bitmap(Image.FromStream(s));
            }
            catch (Exception) { img = null; }
            Photos[file] = img;
            return img;
        }

        public static bool HasPhoto(PadShape shape) { return Photo(Layouts[shape].File) != null; }

        private PadShape shape;
        private PadState state;

        public PadPicture()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Margin = new Padding(0);
        }

        public PadShape Shape_ { get { return shape; } }

        public void SetPad(PadShape kind, PadState s, int lightColor)
        {
            if (kind == shape && s.Same(state)) return;
            shape = kind;
            state = s;
            Invalidate();
        }

        private bool On(int button) { return (state.Buttons & (1u << button)) != 0; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Layout_ l = Layouts[shape];
            Image img = Photo(l.File);
            if (img == null) return;
            float k = Math.Min((float)ClientSize.Width / img.Width, (float)ClientSize.Height / img.Height);
            float w = img.Width * k, h = img.Height * k;
            RectangleF box = new RectangleF((ClientSize.Width - w) / 2, (ClientSize.Height - h) / 2, w, h);
            using (GraphicsPath frame = Theme.Rounded(box, 8))
            {
                g.SetClip(frame);
                g.DrawImage(img, box);
                g.ResetClip();
            }
            // Photo spots are in the 395-wide crop; scale to the box.
            float u = w / 395f;
            Func<float, float> X = v => box.X + v * u;
            Func<float, float> Y = v => box.Y + v * u;
            Color lit = Color.FromArgb(150, 60, 235, 120);

            // Triggers: a bar above each bumper fills as it is pulled.
            Trigger(g, l.Spots[9], state.LT, X, Y, u);
            Trigger(g, l.Spots[10], state.RT, X, Y, u);
            if (l.Touchpad != null && On(20))
                using (GraphicsPath t = Theme.Rounded(new RectangleF(X(l.Touchpad[0]), Y(l.Touchpad[1]), l.Touchpad[2] * u, l.Touchpad[3] * u), 6 * u))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(110, 60, 235, 120))) g.FillPath(b, t);
            for (int i = 0; i <= 15; i++)
            {
                float[] s = l.Spots[i];
                if (s == null || !On(i)) continue;
                Glow(g, X(s[0]), Y(s[1]), Math.Max(3.5f, s[2] * u * 1.15f), lit);
            }
            Stick(g, l.LeftStick, state.LX, state.LY, On(7), X, Y, u);
            Stick(g, l.RightStick, state.RX, state.RY, On(8), X, Y, u);
        }

        private static void Glow(Graphics g, float x, float y, float r, Color c)
        {
            using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
            using (Pen p = new Pen(Color.FromArgb(230, 120, 255, 170), 1.4f)) g.DrawEllipse(p, x - r, y - r, r * 2, r * 2);
        }

        private static void Trigger(Graphics g, float[] bumper, short value, Func<float, float> X, Func<float, float> Y, float u)
        {
            float pulled = Math.Max(0, (int)value) / 32767f;
            if (bumper == null || pulled < 0.05f) return;
            float bw = 46 * u, bh = 5 * u, x = X(bumper[0]) - bw / 2, y = Math.Max(1, Y(bumper[1]) - 9 * u);
            using (GraphicsPath slot = Theme.Rounded(new RectangleF(x, y, bw, bh), bh / 2))
            using (SolidBrush back = new SolidBrush(Color.FromArgb(150, 20, 24, 30)))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(235, 60, 235, 120)))
            {
                g.FillPath(back, slot);
                g.SetClip(slot);
                g.FillRectangle(fill, x, y, bw * pulled, bh);
                g.ResetClip();
            }
        }

        private static void Stick(Graphics g, float[] s, short sx, short sy, bool clicked, Func<float, float> X, Func<float, float> Y, float u)
        {
            if (s == null) return;
            float cx = X(s[0]), cy = Y(s[1]), r = s[2] * u;
            if (clicked) Glow(g, cx, cy, r, Color.FromArgb(120, 60, 235, 120));
            bool moved = Math.Abs((int)sx) > 8000 || Math.Abs((int)sy) > 8000;
            if (!moved && !clicked) return;
            float dx = sx / 32768f * r * 0.75f, dy = sy / 32768f * r * 0.75f; // SDL: down is positive
            float d = Math.Max(3f, r * 0.32f);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(240, 70, 240, 130)))
                g.FillEllipse(b, cx + dx - d, cy + dy - d, d * 2, d * 2);
            using (Pen p = new Pen(Color.FromArgb(200, 255, 255, 255), 1f))
                g.DrawEllipse(p, cx + dx - d, cy + dy - d, d * 2, d * 2);
        }
    }
}
