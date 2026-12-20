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
            // Steam's controller drawings; spots in the 395-wide trimmed drawing.
            { PadShape.Ps4, Touch(Make("ps4", P(320, 102, 13), P(350, 74, 13), P(292, 74, 13), P(320, 44, 13),
                P(117, 32, 6), P(197, 130, 9), P(280, 32, 6), P(70, 8, 14), P(325, 8, 14),
                P(74, 48, 10), P(74, 100, 10), P(52, 74, 10), P(97, 74, 10), null, P(135, 130, 28), P(260, 130, 28)), 133, 12, 130, 75) },
            { PadShape.Ps5, Touch(Make("ps5", P(322, 96, 13), P(350, 70, 13), P(296, 70, 13), P(322, 43, 13),
                P(106, 28, 6), P(192, 128, 9), P(288, 28, 6), P(70, 10, 14), P(325, 10, 14),
                P(74, 45, 10), P(74, 95, 10), P(50, 70, 10), P(98, 70, 10), P(198, 146, 6), P(133, 120, 28), P(255, 120, 28)), 122, 5, 150, 75) },
            { PadShape.Ps3, Make("ps3", P(315, 127, 14), P(348, 96, 14), P(283, 96, 14), P(315, 63, 14),
                P(160, 95, 7), P(197, 116, 9), P(235, 95, 7), P(83, 10, 14), P(312, 10, 14),
                P(79, 73, 10), P(79, 117, 10), P(55, 95, 10), P(102, 95, 10), null, P(138, 155, 28), P(257, 155, 28)) },
            { PadShape.Xbox, Make("xbox", P(300, 105, 13), P(327, 78, 13), P(272, 78, 13), P(300, 50, 13),
                P(168, 75, 8), P(198, 38, 13), P(227, 75, 8), P(95, 22, 14), P(300, 22, 14),
                P(143, 120, 9), P(143, 157, 9), P(125, 138, 9), P(162, 138, 9), P(198, 97, 6), P(95, 75, 28), P(250, 135, 28)) },
            { PadShape.Xbox360, Make("x360", P(300, 105, 13), P(327, 78, 13), P(272, 78, 13), P(300, 50, 13),
                P(168, 75, 8), P(198, 38, 13), P(227, 75, 8), P(95, 22, 14), P(300, 22, 14),
                P(143, 120, 9), P(143, 157, 9), P(125, 138, 9), P(162, 138, 9), null, P(95, 75, 28), P(250, 135, 28)) },
            { PadShape.SwitchPro, Make("pro", P(300, 108, 13), P(332, 83, 13), P(270, 83, 13), P(300, 57, 13),
                P(148, 52, 7), P(222, 82, 8), P(245, 52, 7), P(70, 15, 14), P(325, 15, 14),
                P(136, 117, 9), P(136, 158, 9), P(116, 137, 9), P(157, 137, 9), P(168, 82, 7), P(88, 78, 30), P(250, 135, 30)) },
            { PadShape.JoyCon, Make("joycon", P(328, 128, 13), P(357, 102, 13), P(298, 102, 13), P(328, 73, 13),
                P(140, 43, 7), P(308, 272, 9), P(290, 43, 8), P(60, 10, 14), P(335, 10, 14),
                P(67, 175, 12), P(67, 232, 12), P(38, 205, 12), P(97, 205, 12), P(88, 272, 8), P(66, 100, 28), P(328, 203, 28)) },
            { PadShape.JoyConLeft, Make("joyconl", P(212, 145, 12), P(240, 115, 12), P(182, 115, 12), P(212, 85, 12),
                null, null, P(45, 38, 6), P(110, 8, 14), P(265, 8, 14),
                null, null, null, null, P(284, 93, 9), P(102, 115, 30), null) },
            { PadShape.JoyConRight, Make("joyconr", P(288, 147, 12), P(318, 117, 12), P(260, 117, 12), P(288, 87, 12),
                null, P(110, 93, 9), P(348, 78, 7), P(128, 8, 14), P(285, 8, 14),
                null, null, null, null, null, P(185, 112, 30), null) },
            { PadShape.SteamController, Make("steam", P(240, 162, 11), P(262, 138, 11), P(218, 138, 11), P(240, 115, 11),
                P(163, 78, 7), P(198, 72, 14), P(230, 78, 7), P(70, 20, 14), P(325, 20, 14),
                P(90, 52, 11), P(90, 105, 11), P(62, 78, 11), P(117, 78, 11), null, P(152, 145, 24), P(305, 78, 40)) },
            { PadShape.EightBitDo, Generic("8bitdo") },
            { PadShape.GameSir, Generic("gamesir") },
        };

        private static Layout_ Generic(string file)
        {
            return Make(file, P(297, 92, 11), P(318, 70, 11), P(275, 70, 11), P(297, 48, 11),
                P(166, 72, 7), P(197, 70, 14), P(228, 72, 7), P(90, 10, 14), P(305, 10, 14),
                P(145, 115, 9), P(145, 150, 9), P(127, 132, 9), P(163, 132, 9), null, P(98, 72, 28), P(250, 135, 28));
        }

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

        // Every pad with every button pressed, to check the spots against the photos.
        public static void PreviewAll(string output)
        {
            PadShape[] all = (PadShape[])Enum.GetValues(typeof(PadShape));
            using (Bitmap bmp = new Bitmap(4 * 330, ((all.Length + 3) / 4) * 230))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Theme.Back);
                for (int i = 0; i < all.Length; i++)
                {
                    PadPicture pic = new PadPicture();
                    pic.shape = all[i];
                    pic.state = new PadState { Buttons = 0x1FFFFF & ~((1u << 7) | (1u << 8)), LT = 32767, RT = 16000, LX = 30000, RY = -30000 };
                    g.TranslateTransform((i % 4) * 330, (i / 4) * 230);
                    pic.Draw(g, new Size(320, 220));
                    g.ResetTransform();
                    g.DrawString(all[i].ToString(), SystemFonts.DefaultFont, Brushes.Red, (i % 4) * 330 + 4, (i / 4) * 230 + 2);
                }
                bmp.Save(output);
            }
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

        protected override void OnPaint(PaintEventArgs e) { Draw(e.Graphics, ClientSize); }

        private void Draw(Graphics g, Size ClientSize)
        {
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
