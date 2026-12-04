using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PadSwitch
{
    // Pick, for each button of the pad, which button the game receives.
    internal sealed class RemapDialog : Form
    {
        public static readonly int[] Order = { 0, 1, 2, 3, 9, 10, Remap.LT, Remap.RT, 7, 8, 4, 6, 5, 15, 20, 11, 12, 13, 14 };

        // Latin names such as "A / ✕" would show mirrored in the right-to-left window.
        public static string NameOf(int input)
        {
            string s = RawName(input);
            foreach (char ch in s) if (ch >= '؀' && ch <= 'ۿ') return s;
            return "‪" + s + "‬";
        }

        private static string RawName(int input)
        {
            switch (input)
            {
                case 0: return "A / ✕";
                case 1: return "B / ○";
                case 2: return "X / ▢";
                case 3: return "Y / △";
                case 4: return "Back / Share";
                case 5: return "Guide / PS";
                case 6: return "Start / Options";
                case 7: return L.T("L3 (ضغط العصا اليسرى)", "L3 (left stick click)");
                case 8: return L.T("R3 (ضغط العصا اليمنى)", "R3 (right stick click)");
                case 9: return "LB / L1";
                case 10: return "RB / R1";
                case 11: return L.T("الأسهم: أعلى", "D-pad up");
                case 12: return L.T("الأسهم: أسفل", "D-pad down");
                case 13: return L.T("الأسهم: يسار", "D-pad left");
                case 14: return L.T("الأسهم: يمين", "D-pad right");
                case 15: return "Share (Xbox Series)";
                case 20: return "Touchpad";
                case Remap.LT: return "LT / L2";
                case Remap.RT: return "RT / R2";
                default: return L.T("لا شيء", "Nothing");
            }
        }

        private sealed class Choice
        {
            public int Value;
            public override string ToString() { return NameOf(Value); }
        }

        private readonly Engine engine;
        private readonly uint id;
        private readonly Label[] labels = new Label[Order.Length];
        private readonly ComboBox[] boxes = new ComboBox[Order.Length];
        private readonly CheckBox swap = new CheckBox();
        private readonly Timer timer = new Timer();
        public Remap Result;

        public RemapDialog(Engine engine, uint id, string padName, Remap current)
        {
            this.engine = engine;
            this.id = id;
            Text = L.T("تعيين الأزرار: ", "Buttons: ") + padName;
            RightToLeft = L.English ? RightToLeft.No : RightToLeft.Yes;
            RightToLeftLayout = false;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10);
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            Theme.TitleBar(this);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            ShowIcon = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(760, 560);

            Label help = Theme.MakeLabel(9.5f, Theme.Muted);
            help.Dock = DockStyle.Top;
            help.Height = 58;
            help.Padding = new Padding(12, 8, 12, 0);
            help.Text = L.T("اضغط أي زر في اليد ليُضاء سطره. اختر بجانبه الزر الذي تستقبله اللعبة.\n",
                "Press any button on the pad to light up its row. Next to it, pick the button the game receives.\n")
                + L.T("يعمل التعيين عند اختيار Xbox أو PS4، ومع إخفاء الأيدي الأصلية.", "The layout works when Xbox or PS4 is picked and the original pads are hidden.");

            TableLayoutPanel grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Fill;
            grid.Padding = new Padding(10, 4, 10, 4);
            grid.ColumnCount = 4;
            grid.RowCount = (Order.Length + 1) / 2;
            for (int c = 0; c < 2; c++)
            {
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 185));
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 185));
            }
            for (int r = 0; r < grid.RowCount; r++) grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

            Remap start = current ?? new Remap();
            for (int i = 0; i < Order.Length; i++)
            {
                int input = Order[i];
                labels[i] = Theme.MakeLabel(10f, Theme.Text);
                labels[i].Text = NameOf(input);
                labels[i].Margin = new Padding(2);
                labels[i].Padding = new Padding(6, 0, 6, 0);
                ComboBox box = new ComboBox();
                box.DropDownStyle = ComboBoxStyle.DropDownList;
                box.Dock = DockStyle.Fill;
                box.Margin = new Padding(2, 6, 2, 2);
                box.Items.Add(new Choice { Value = Remap.None });
                foreach (int o in Order) box.Items.Add(new Choice { Value = o });
                int target = start.Target[input];
                foreach (Choice c in box.Items) if (c.Value == target) box.SelectedItem = c;
                if (box.SelectedIndex < 0) box.SelectedIndex = 0;
                boxes[i] = box;
                int col = (i % 2) * 2, row = i / 2;
                grid.Controls.Add(labels[i], col, row);
                grid.Controls.Add(box, col + 1, row);
            }

            swap.Text = L.T("تبديل العصا اليسرى مع اليمنى", "Swap left and right sticks");
            swap.Checked = start.SwapSticks;
            swap.AutoSize = true;
            swap.Margin = new Padding(12, 12, 12, 4);

            FlowLayoutPanel bottom = new FlowLayoutPanel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 56;
            bottom.Padding = new Padding(8, 6, 8, 4);
            Button save = Theme.MakeButton(L.T("حفظ", "Save"), 110);
            Theme.Fill(save, Theme.Green);
            save.Click += delegate { Result = Build(); DialogResult = DialogResult.OK; };
            Button reset = Theme.MakeButton(L.T("الأزرار الأصلية", "Default buttons"), 140);
            reset.Click += delegate
            {
                for (int i = 0; i < Order.Length; i++)
                    foreach (Choice c in boxes[i].Items) if (c.Value == Order[i]) boxes[i].SelectedItem = c;
                swap.Checked = false;
            };
            Button cancel = Theme.MakeButton(L.T("إلغاء", "Cancel"), 110);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            bottom.Controls.Add(save);
            bottom.Controls.Add(reset);
            bottom.Controls.Add(cancel);
            bottom.Controls.Add(swap);
            AcceptButton = save;
            CancelButton = cancel;

            Controls.Add(grid);
            Controls.Add(help);
            Controls.Add(bottom);

            timer.Interval = 50;
            timer.Tick += delegate { Highlight(); };
            Shown += delegate { timer.Start(); };
            FormClosed += delegate { timer.Stop(); };
        }

        [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint flags);

        // Draws the window with a sample layout; no engine needed.
        public static void Preview(string output)
        {
            Remap sample = new Remap();
            sample.Target[0] = 1; sample.Target[1] = 0; sample.Target[Remap.LT] = 9;
            using (RemapDialog d = new RemapDialog(null, 0, "Xbox Series X Controller", sample))
            {
                d.StartPosition = FormStartPosition.CenterScreen;
                d.Shown += delegate
                {
                    d.labels[0].BackColor = Theme.Green; // as if A were held
                    d.BeginInvoke((Action)delegate
                    {
                        d.timer.Stop();
                        d.labels[0].BackColor = Theme.Green;
                        Application.DoEvents();
                        System.Threading.Thread.Sleep(400);
                        using (Bitmap b = new Bitmap(d.Width, d.Height))
                        {
                            using (Graphics g = Graphics.FromImage(b))
                            {
                                IntPtr dc = g.GetHdc();
                                PrintWindow(d.Handle, dc, 2);
                                g.ReleaseHdc(dc);
                            }
                            b.Save(output);
                        }
                        d.Close();
                    });
                };
                d.ShowDialog();
            }
        }

        private Remap Build()
        {
            Remap r = new Remap();
            for (int i = 0; i < Order.Length; i++) r.Target[Order[i]] = ((Choice)boxes[i].SelectedItem).Value;
            r.SwapSticks = swap.Checked;
            return r;
        }

        private void Highlight()
        {
            uint held = engine == null ? 0 : engine.LiveInputs(id);
            for (int i = 0; i < Order.Length; i++)
                labels[i].BackColor = (held & (1u << Order[i])) != 0 ? Theme.Green : Theme.Back;
        }
    }
}
