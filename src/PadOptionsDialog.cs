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

        private readonly CheckBox rumbleOn = new CheckBox(), lightOn = new CheckBox();
        private readonly TrackBar rumble = new TrackBar(), light = new TrackBar();
        private readonly Label rumbleValue = Theme.MakeLabel(10f, Theme.Text), lightValue = Theme.MakeLabel(10f, Theme.Text);
        private readonly List<Button> swatches = new List<Button>();
        private readonly Engine engine;
        private readonly uint id;
        private int color;
        public PadOptions Result;

        public PadOptionsDialog(Engine engine, uint id, string padName, PadOptions current, bool hasLight, bool playStation)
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
            ClientSize = new Size(540, colors ? 400 : 330);
            Theme.TitleBar(this);

            TableLayoutPanel grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Fill;
            grid.Padding = new Padding(14, 10, 14, 4);
            grid.ColumnCount = 3;
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            grid.RowCount = 6;
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, colors ? 64 : 0));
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
            lightOn.Enabled = hasLight;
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
                new PadOptions { Rumble = 60, Light = 70, Color = 0xFF00A0 }, true, true))
                MainForm.SaveDialogPicture(d, output);
        }
    }
}
