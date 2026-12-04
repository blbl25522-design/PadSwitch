using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PadSwitch
{
    // A small drawing of the pad that lights up whatever is pressed, in its real place,
    // and moves the stick dots with the sticks. Two layouts: Xbox style (offset sticks)
    // and PlayStation style (symmetric sticks, touchpad).
    internal sealed class PadPicture : Control
    {
        private const float W = 120, H = 84; // drawing space, scaled to the control
        private static Color Body { get { return Theme.PicBody; } }
        private static Color Edge { get { return Theme.PicEdge; } }
        private static Color Part { get { return Theme.PicPart; } }
        private static Color Lit { get { return Theme.PicLit; } }
        private static Color Ink { get { return Theme.PicInk; } }

        private bool playStation;
        private PadState state;

        public PadPicture()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Margin = new Padding(0);
        }

        // SDL types 4, 5, 6 are PS3, PS4 and PS5.
        public void SetPad(int type, PadState s)
        {
            bool ps = type == 4 || type == 5 || type == 6;
            if (ps == playStation && s.Same(state)) return;
            playStation = ps;
            state = s;
            Invalidate();
        }

        private bool On(int button) { return (state.Buttons & (1u << button)) != 0; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            float k = Math.Min(ClientSize.Width / W, ClientSize.Height / H);
            g.TranslateTransform((ClientSize.Width - W * k) / 2, (ClientSize.Height - H * k) / 2);
            g.ScaleTransform(k, k);

            // Triggers fill with how far they are pulled; bumpers light when held.
            Trigger(g, 16, state.LT);
            Trigger(g, 80, state.RT);
            Shape(g, Rounded(15, 9, 26, 6, 3), On(9));
            Shape(g, Rounded(79, 9, 26, 6, 3), On(10));

            // Outline first with a wide pen, then fill: only the outer edge stays visible.
            using (GraphicsPath body = BodyPath())
            using (SolidBrush b = new SolidBrush(Body))
            using (Pen p = new Pen(Edge, 2.4f))
            {
                g.DrawPath(p, body);
                g.FillPath(b, body);
            }

            if (playStation)
            {
                DPad(g, 32, 36);
                Face(g, 88, 36, true);
                Shape(g, Rounded(47, 20, 26, 17, 3), On(20));        // touchpad
                Shape(g, Rounded(38, 21, 5, 8, 2), On(4));           // share
                Shape(g, Rounded(77, 21, 5, 8, 2), On(6));           // options
                Dot(g, 60, 46, 3.2f, On(5));                         // PS
                Stick(g, 46, 58, state.LX, state.LY, On(7));
                Stick(g, 74, 58, state.RX, state.RY, On(8));
            }
            else
            {
                Stick(g, 33, 34, state.LX, state.LY, On(7));
                DPad(g, 47, 56);
                Stick(g, 73, 56, state.RX, state.RY, On(8));
                Face(g, 88, 34, false);
                Dot(g, 60, 22, 4.2f, On(5));                         // guide
                Dot(g, 52, 34, 2.4f, On(4));                         // view
                Dot(g, 68, 34, 2.4f, On(6));                         // menu
                Dot(g, 60, 42, 1.8f, On(15));                        // share
            }
        }

        private static GraphicsPath BodyPath()
        {
            GraphicsPath p = new GraphicsPath(FillMode.Winding);
            p.AddEllipse(6, 22, 40, 58);   // left grip
            p.AddEllipse(74, 22, 40, 58);  // right grip
            using (GraphicsPath top = Rounded(14, 13, 92, 44, 16)) p.AddPath(top, false);
            return p;
        }

        private static GraphicsPath Rounded(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath();
            float d = r * 2;
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static void Shape(Graphics g, GraphicsPath path, bool lit)
        {
            using (path)
            using (SolidBrush b = new SolidBrush(lit ? Lit : Part))
            using (Pen p = new Pen(Edge, 0.8f))
            {
                g.FillPath(b, path);
                g.DrawPath(p, path);
            }
        }

        private static void Dot(Graphics g, float x, float y, float r, bool lit)
        {
            GraphicsPath p = new GraphicsPath();
            p.AddEllipse(x - r, y - r, r * 2, r * 2);
            Shape(g, p, lit);
        }

        private static void Trigger(Graphics g, float x, short value)
        {
            using (GraphicsPath slot = Rounded(x, 1, 24, 7, 3))
            using (SolidBrush b = new SolidBrush(Part))
            using (Pen p = new Pen(Edge, 0.8f))
            {
                g.FillPath(b, slot);
                float pulled = Math.Max(0, (int)value) / 32767f;
                if (pulled > 0.02f)
                {
                    GraphicsState saved = g.Save();
                    g.SetClip(slot);
                    using (SolidBrush lit = new SolidBrush(Lit)) g.FillRectangle(lit, x, 1, 24 * pulled, 7);
                    g.Restore(saved);
                }
                g.DrawPath(p, slot);
            }
        }

        private void Stick(Graphics g, float x, float y, short sx, short sy, bool clicked)
        {
            Dot(g, x, y, 8.5f, clicked);
            float dx = sx / 32768f * 4.5f, dy = sy / 32768f * 4.5f; // SDL: down is positive
            bool moved = Math.Abs((int)sx) > 8000 || Math.Abs((int)sy) > 8000;
            using (SolidBrush b = new SolidBrush(moved ? Lit : Ink))
                g.FillEllipse(b, x + dx - 3.2f, y + dy - 3.2f, 6.4f, 6.4f);
        }

        private void DPad(Graphics g, float x, float y)
        {
            const float a = 3.2f, l = 7.5f;
            Shape(g, Rounded(x - a, y - l, a * 2, l - 1, 1), On(11)); // up
            Shape(g, Rounded(x - a, y + 1, a * 2, l - 1, 1), On(12)); // down
            Shape(g, Rounded(x - l, y - a, l - 1, a * 2, 1), On(13)); // left
            Shape(g, Rounded(x + 1, y - a, l - 1, a * 2, 1), On(14)); // right
        }

        // South, east, west, north = SDL buttons 0..3.
        private void Face(Graphics g, float x, float y, bool ps)
        {
            const float d = 8.2f, r = 4.4f;
            float[][] at = { new[] { x, y + d }, new[] { x + d, y }, new[] { x - d, y }, new[] { x, y - d } };
            string[] labels = ps ? new[] { "✕", "○", "□", "△" } : new[] { "A", "B", "X", "Y" };
            Color[] tints = ps
                ? new[] { Color.FromArgb(140, 170, 235), Color.FromArgb(235, 120, 130), Color.FromArgb(225, 150, 210), Color.FromArgb(110, 210, 180) }
                : new[] { Color.FromArgb(110, 200, 110), Color.FromArgb(230, 100, 100), Color.FromArgb(100, 150, 235), Color.FromArgb(235, 200, 90) };
            using (Font f = new Font("Segoe UI Symbol", 4.6f, FontStyle.Bold, GraphicsUnit.Point))
            using (StringFormat c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                for (int i = 0; i < 4; i++)
                {
                    bool lit = On(i);
                    Dot(g, at[i][0], at[i][1], r, lit);
                    using (SolidBrush ink = new SolidBrush(lit ? Color.FromArgb(20, 40, 25) : tints[i]))
                        g.DrawString(labels[i], f, ink, new RectangleF(at[i][0] - r, at[i][1] - r + 0.3f, r * 2, r * 2), c);
                }
            }
        }
    }
}
