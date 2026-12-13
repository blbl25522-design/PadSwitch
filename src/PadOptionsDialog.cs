using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PadSwitch
{
    // Rumble, light brightness and (PlayStation) light colour for one pad.
    internal sealed class PadOptionsDialog : Form
    {
        private static readonly int[] Palette = { 0x0040FF, 0x00C8FF, 0x00FF60, 0xFFE000, 0xFF8000, 0xFF0000, 0xFF00A0, 0x9000FF, 0xFFFFFF };

        private readonly CheckBox rumbleOn = new CheckBox(), lightOn = new CheckBox(), motionOn = new CheckBox();
        private readonly TrackBar rumble = new TrackBar(), light = new TrackBar();
        private readonly Label rumbleValue = Theme.MakeLabel(10f, Theme.Text), lightValue = Theme.MakeLabel(10f, Theme.Text);
        private readonly List<Button> swatches = new List<Button>();
        private readonly Engine engine;
        private readonly uint id;
        private int color;
        public PadOptions Result;

        public PadOptionsDialog(Engine engine, uint id, string padName, PadOptions current, bool hasLight, bool playStation, bool hasMotion)
        {
            this.engine = engine;
            this.id = id;
            PadOptions start = current ?? new PadOptions();
            color = start.Color;
            int lastLight = start.Light >= 0 ? start.Light : 100;
            Text = L.T("إعدادات: ", "Settings: ") + padName;
            RightToLeft = L.English ? RightToLeft.No : RightToLeft.Yes;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10);
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            ShowIcon = false;
            StartPosition = FormStartPosition.CenterParent;
            bool colors = hasLight && playStation;
            int motionTest = hasMotion ? 150 : 0;
            ClientSize = new Size(560, (colors ? 400 : 330) + 64 + motionTest);
            Theme.TitleBar(this);

            TableLayoutPanel grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Fill;
            grid.Padding = new Padding(14, 10, 14, 4);
            grid.ColumnCount = 3;
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            grid.RowCount = 7;
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, colors ? 64 : 0));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 64 + motionTest));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // Vibration
            rumbleOn.Text = L.T("الاهتزاز في الألعاب", "Rumble in games");
            rumbleOn.AutoSize = true;
            rumbleOn.Checked = start.Rumble > 0;
            Slider(rumble, start.Rumble > 0 ? start.Rumble : 100);
            Button test = Theme.MakeButton(L.T("تجربة", "Try"), 96);
            test.Click += delegate { if (engine != null) engine.TryRumble(id, rumbleOn.Checked ? rumble.Value : 0); };
            grid.Controls.Add(rumbleOn, 0, 0);
            grid.SetColumnSpan(rumbleOn, 3);
            grid.Controls.Add(rumble, 0, 1);
            grid.Controls.Add(rumbleValue, 1, 1);
            grid.Controls.Add(test, 2, 1);

            // Light
            lightOn.Text = colors ? L.T("التحكم في لون وسطوع إضاءة اليد", "Control the pad's light colour and brightness")
                : L.T("التحكم في سطوع إضاءة اليد", "Control the pad's light brightness");
            lightOn.AutoSize = true;
            lightOn.Checked = start.Light >= 0;
            Theme.Lock(lightOn, !hasLight);
            Slider(light, lastLight);
            Label lightNote = Theme.MakeLabel(9f, Theme.Muted);
            lightNote.Text = hasLight ? L.T("0 يطفئ الإضاءة.", "0 turns the light off.")
                : L.T("هذه اليد لا تدعم التحكم في الإضاءة.", "This pad's light cannot be controlled.");
            grid.Controls.Add(lightOn, 0, 2);
            grid.SetColumnSpan(lightOn, 3);
            grid.Controls.Add(light, 0, 3);
            grid.Controls.Add(lightValue, 1, 3);
            grid.Controls.Add(lightNote, 2, 3);

            // Colour (PlayStation light bar)
            if (colors)
            {
                FlowLayoutPanel row = new FlowLayoutPanel();
                row.Dock = DockStyle.Fill;
                row.WrapContents = false;
                row.Padding = new Padding(0, 6, 0, 0);
                foreach (int c in Palette)
                {
                    Button s = new Button();
                    s.Size = new Size(34, 34);
                    s.Margin = new Padding(3);
                    s.FlatStyle = FlatStyle.Flat;
                    s.BackColor = Color.FromArgb(c >> 16, (c >> 8) & 255, c & 255);
                    s.Tag = c;
                    s.Cursor = Cursors.Hand;
                    s.Click += delegate { Pick((int)s.Tag); };
                    swatches.Add(s);
                    row.Controls.Add(s);
                }
                Button more = Theme.MakeButton(L.T("لون آخر…", "More…"), 96);
                more.Click += delegate
                {
                    using (ColorDialog d = new ColorDialog())
                    {
                        d.FullOpen = true;
                        d.Color = Color.FromArgb(color >> 16, (color >> 8) & 255, color & 255);
                        if (d.ShowDialog(this) == DialogResult.OK) Pick((d.Color.R << 16) | (d.Color.G << 8) | d.Color.B);
                    }
                };
                row.Controls.Add(more);
                grid.Controls.Add(row, 0, 4);
                grid.SetColumnSpan(row, 3);
            }

            // Motion (gyro): passed on to a virtual PS4 pad.
            motionOn.Text = L.T("الحركة (Gyro) عند التحويل إلى PS4", "Motion (gyro) when converted to PS4");
            motionOn.AutoSize = true;
            motionOn.Checked = start.Motion;
            Theme.Lock(motionOn, !hasMotion);
            Label motionNote = Theme.MakeLabel(9f, Theme.Muted);
            motionNote.Text = hasMotion ? L.T("تنقل حركة اليد إلى الألعاب التي تدعم حركة يد PS4. أوقفها إذا كانت تزعجك.",
                    "Passes the pad's tilt and turn to games that use PS4 motion. Turn it off if it gets in the way.")
                : L.T("هذه اليد ليس فيها حساس حركة يقرؤه البرنامج.", "This pad has no motion sensor PadSwitch can read.");
            FlowLayoutPanel motionRow = new FlowLayoutPanel();
            motionRow.Dock = DockStyle.Fill;
            motionRow.FlowDirection = FlowDirection.TopDown;
            motionRow.WrapContents = false;
            motionNote.Dock = DockStyle.None;
            motionNote.AutoSize = true;
            motionNote.Margin = new Padding(20, 0, 0, 0);
            motionRow.Controls.Add(motionOn);
            motionRow.Controls.Add(motionNote);
            if (hasMotion)
            {
                // Live motion test: tilt and turn the pad and watch it here.
                MotionView view = new MotionView();
                view.Size = new Size(510, 140);
                view.Margin = new Padding(6, 6, 0, 0);
                motionRow.Controls.Add(view);
                Timer poll = new Timer();
                poll.Interval = 30;
                double t = 0;
                poll.Tick += delegate
                {
                    float[] m = engine != null ? engine.LiveMotion(id) : null;
                    if (m == null && engine == null)
                    {
                        // Preview without a pad: a gentle sample movement.
                        t += 0.06;
                        m = new float[] { (float)Math.Sin(t) * 1.5f, (float)Math.Cos(t * 0.7) * 2f, (float)Math.Sin(t * 1.3) * 1f,
                            (float)Math.Sin(t) * -3f, 9f, (float)Math.Cos(t) * 2f };
                    }
                    view.Set(m);
                };
                poll.Start();
                FormClosed += delegate { poll.Stop(); poll.Dispose(); };
            }
            grid.Controls.Add(motionRow, 0, 5);
            grid.SetColumnSpan(motionRow, 3);

            EventHandler sync = delegate
            {
                rumble.Enabled = rumbleOn.Checked;
                light.Enabled = lightOn.Checked && hasLight;
                foreach (Button s in swatches)
                {
                    s.Enabled = lightOn.Checked;
                    s.FlatAppearance.BorderSize = (int)s.Tag == color ? 3 : 1;
                    s.FlatAppearance.BorderColor = (int)s.Tag == color ? Theme.Text : Theme.Muted;
                }
                rumbleValue.Text = rumbleOn.Checked ? rumble.Value + "%" : L.T("متوقف", "Off");
                lightValue.Text = lightOn.Checked ? light.Value + "%" : "—";
            };
            rumbleOn.CheckedChanged += sync;
            lightOn.CheckedChanged += sync;
            rumble.ValueChanged += sync;
            light.ValueChanged += sync;
            // Show the brightness on the pad while the slider moves.
            light.ValueChanged += delegate { Preview(); };
            lightOn.CheckedChanged += delegate { Preview(); };
            syncNow = sync;
            sync(null, EventArgs.Empty);

            FlowLayoutPanel bottom = new FlowLayoutPanel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 56;
            bottom.Padding = new Padding(10, 6, 10, 4);
            Button save = Theme.MakeButton(L.T("حفظ", "Save"), 110);
            Theme.Fill(save, Theme.Green);
            save.Click += delegate
            {
                Result = new PadOptions
                {
                    Rumble = rumbleOn.Checked ? rumble.Value : 0,
                    Light = lightOn.Checked && hasLight ? light.Value : -1,
                    Color = color,
                    Motion = !hasMotion ? start.Motion : motionOn.Checked,
                };
                DialogResult = DialogResult.OK;
            };
            Button cancel = Theme.MakeButton(L.T("إلغاء", "Cancel"), 110);
            cancel.Click += delegate
            {
                // Undo a preview.
                if (engine != null && hasLight && start.Light >= 0) engine.TryLight(id, start.Light, start.Color);
                DialogResult = DialogResult.Cancel;
            };
            bottom.Controls.Add(save);
            bottom.Controls.Add(cancel);
            AcceptButton = save;
            CancelButton = cancel;

            Controls.Add(grid);
            Controls.Add(bottom);
        }

        private EventHandler syncNow;

        private void Pick(int c)
        {
            color = c;
            syncNow(null, EventArgs.Empty);
            Preview();
        }

        private void Preview()
        {
            if (engine != null && lightOn.Checked) engine.TryLight(id, light.Value, color);
        }

        private static void Slider(TrackBar t, int value)
        {
            t.Minimum = 0;
            t.Maximum = 100;
            t.TickFrequency = 10;
            t.SmallChange = 5;
            t.LargeChange = 10;
            t.Value = Math.Max(0, Math.Min(100, value));
            t.Dock = DockStyle.Fill;
            t.BackColor = Theme.Back;
        }

        // Draws the window with sample values; no engine needed.
        public static void Preview(string output)
        {
            using (PadOptionsDialog d = new PadOptionsDialog(null, 0, "DualSense Wireless Controller",
                new PadOptions { Rumble = 60, Light = 70, Color = 0xFF00A0 }, true, true, true))
                MainForm.SaveDialogPicture(d, output);
        }
    }

    // Shows the pad's motion sensors live: a pad shape that tilts with the accelerometer,
    // and three bars for the turn rates from the gyro.
    internal sealed class MotionView : Control
    {
        private float[] m;
        private float roll, pitch; // smoothed, degrees

        public MotionView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
            Font = new Font("Segoe UI", 9f);
        }

        public void Set(float[] motion)
        {
            m = motion;
            if (m != null)
            {
                // Accelerometer = which way is up, in the pad's axes (x right, y out of the face, z toward the player).
                float r = (float)(Math.Atan2(-m[3], m[4]) * 180 / Math.PI);
                float p = (float)(Math.Atan2(-m[5], m[4]) * 180 / Math.PI);
                roll += (r - roll) * 0.35f;
                pitch += (p - pitch) * 0.35f;
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Theme.Back);
            using (System.Drawing.Drawing2D.GraphicsPath card = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 10))
            using (SolidBrush b = new SolidBrush(Theme.Card)) g.FillPath(b, card);
            bool rtl = RightToLeft == RightToLeft.Yes;
            TextFormatFlags tf = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | (rtl ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left);
            if (m == null)
            {
                TextRenderer.DrawText(g, L.T("حرّك اليد… (لا قراءة بعد)", "Move the pad… (no reading yet)"), Font, ClientRectangle, Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            // Tilt: a pad outline rotated by the roll, moved up or down by the pitch.
            float cx = rtl ? Width - 85 : 85, cy = Height / 2f + Math.Max(-30, Math.Min(30, pitch * 0.5f));
            System.Drawing.Drawing2D.GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(Math.Max(-90, Math.Min(90, roll)));
            using (System.Drawing.Drawing2D.GraphicsPath pad = new System.Drawing.Drawing2D.GraphicsPath(System.Drawing.Drawing2D.FillMode.Winding))
            {
                pad.AddEllipse(-52, -10, 34, 40);
                pad.AddEllipse(18, -10, 34, 40);
                using (System.Drawing.Drawing2D.GraphicsPath top = Theme.Rounded(new RectangleF(-46, -22, 92, 34), 14)) pad.AddPath(top, false);
                using (SolidBrush b = new SolidBrush(Theme.Blue)) g.FillPath(b, pad);
            }
            using (SolidBrush dot = new SolidBrush(Color.White))
            {
                g.FillEllipse(dot, -26, -8, 9, 9);
                g.FillEllipse(dot, 17, -8, 9, 9);
            }
            g.Restore(st);
            using (Pen level = new Pen(Theme.Muted, 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                g.DrawLine(level, cx - 70, Height / 2f, cx + 70, Height / 2f);

            // Turn rates (gyro, degrees per second), full bar = 360 deg/s.
            string[] names = { L.T("أمام/خلف", "Forward/back"), L.T("يمين/يسار", "Left/right"), L.T("ميلان جانبي", "Side tilt") };
            int[] axis = { 0, 1, 2 };
            float x0 = rtl ? 14 : 180, w = Width - 194;
            for (int i = 0; i < 3; i++)
            {
                float y = 22 + i * 38;
                double deg = m[axis[i]] * 180 / Math.PI;
                Rectangle label = new Rectangle((int)x0, (int)y - 18, (int)w, 16);
                TextRenderer.DrawText(g, names[i] + "  " + ((int)Math.Round(deg)).ToString() + "°/s", Font, label, Theme.Muted, tf);
                RectangleF track = new RectangleF(x0, y, w, 8);
                using (System.Drawing.Drawing2D.GraphicsPath tp = Theme.Rounded(track, 4))
                using (SolidBrush b = new SolidBrush(Theme.Button)) g.FillPath(b, tp);
                float k = (float)Math.Max(-1, Math.Min(1, deg / 360));
                if (rtl) k = -k;
                float mid = x0 + w / 2, len = Math.Abs(k) * w / 2;
                if (len > 1)
                    using (SolidBrush b = new SolidBrush(Math.Abs(deg) > 20 ? Theme.Green : Theme.Muted))
                        g.FillRectangle(b, k > 0 ? mid : mid - len, y, len, 8);
                using (Pen c = new Pen(Theme.Text, 1f)) g.DrawLine(c, mid, y - 2, mid, y + 10);
            }
        }
    }
}
