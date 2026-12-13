using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PadSwitch
{
    // One row per profile: a keyboard shortcut and a pad button combination that switch to it,
    // even while a game has the focus.
    internal sealed class ShortcutsDialog : Form
    {
        private sealed class Row
        {
            public string Id;
            public TextBox Keys;
            public Button Pad;
            public Keys Key;
            public uint Combo;
        }

        private readonly List<Row> rows = new List<Row>();
        private readonly Engine engine;
        private readonly Label hint = Theme.MakeLabel(9.5f, Theme.Muted);
        private readonly Timer poll = new Timer();
        private Row recording;
        private uint held, seen;
        private long recordUntil;
        public List<ProfileShortcut> Result;

        public ShortcutsDialog(Engine engine, List<PadProfile> profiles, List<ProfileShortcut> current)
        {
            this.engine = engine;
            Text = L.T("اختصارات البروفايلات", "Profile shortcuts");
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
            KeyPreview = true;
            Theme.TitleBar(this);

            TableLayoutPanel grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Fill;
            grid.AutoScroll = true;
            grid.Padding = new Padding(16, 10, 16, 6);
            grid.ColumnCount = 4;
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));

            hint.Text = L.T("اضغط على خانة الكيبورد ثم اضغط الاختصار (مثل Ctrl+Alt+1)، أو اضغط «من اليد» ثم اضغط زرّين أو أكثر معًا على أي يد واتركها. يعمل الاختصار والبرنامج في الخلفية، والضغط عليه مرة ثانية يُطفئ البروفايل ويعيد ما كان قبله.",
                "Click a keyboard box and press the shortcut (like Ctrl+Alt+1), or click “From pad” and hold two or more buttons together on any pad, then let go. Shortcuts work while PadSwitch is in the background. Press a shortcut again to turn its profile off.");
            hint.Height = 54;
            grid.Controls.Add(hint);
            grid.SetColumnSpan(hint, 4);
            foreach (string head in new[] { L.T("البروفايل", "Profile"), L.T("الكيبورد", "Keyboard"), L.T("اليد", "Pad"), "" })
            {
                Label h = Theme.MakeLabel(9f, Theme.Muted);
                h.Text = head;
                h.Height = 24;
                grid.Controls.Add(h);
            }

            foreach (PadProfile pr in PadProfile.BuiltIns().Concat(profiles))
            {
                ProfileShortcut sc = current.FirstOrDefault(x => x.Id == pr.Id) ?? new ProfileShortcut();
                Row row = new Row { Id = pr.Id, Key = sc.Key, Combo = sc.Combo };
                Label name = Theme.MakeLabel(10f, Theme.Text);
                name.Text = pr.Name;
                name.Height = 40;
                row.Keys = new TextBox();
                row.Keys.ReadOnly = true;
                row.Keys.BackColor = Theme.Button;
                row.Keys.ForeColor = Theme.Text;
                row.Keys.BorderStyle = BorderStyle.FixedSingle;
                row.Keys.Dock = DockStyle.Fill;
                row.Keys.Margin = new Padding(4, 7, 4, 4);
                row.Keys.Cursor = Cursors.Hand;
                row.Keys.TextAlign = HorizontalAlignment.Center;
                Row me = row;
                row.Keys.Enter += delegate { StopRecording(); me.Keys.BackColor = Theme.Blue; me.Keys.ForeColor = Color.White; if (me.Key == Keys.None) me.Keys.Text = L.T("اضغط الاختصار…", "Press the shortcut…"); };
                row.Keys.Leave += delegate { me.Keys.BackColor = Theme.Button; me.Keys.ForeColor = Theme.Text; Show(me); };
                row.Keys.KeyDown += delegate(object s, KeyEventArgs e) { e.SuppressKeyPress = true; e.Handled = true; TakeKey(me, e.KeyData); };
                row.Pad = Theme.MakeButton("", 220);
                row.Pad.Height = 36;
                row.Pad.Click += delegate { StartRecording(me); };
                Button clear = Theme.MakeButton("✕", 36);
                clear.Height = 36;
                clear.Click += delegate { StopRecording(); me.Key = Keys.None; me.Combo = 0; Show(me); };
                grid.Controls.Add(name);
                grid.Controls.Add(row.Keys);
                grid.Controls.Add(row.Pad);
                grid.Controls.Add(clear);
                rows.Add(row);
                Show(row);
            }
            Panel filler = new Panel();
            filler.Height = 1;
            grid.Controls.Add(filler);
            grid.SetColumnSpan(filler, 4);
            grid.RowCount = (grid.Controls.Count + 3) / 4;
            for (int i = 0; i < grid.RowCount; i++) grid.RowStyles.Add(new RowStyle(i == grid.RowCount - 1 ? SizeType.Percent : SizeType.AutoSize, 100));

            FlowLayoutPanel bottom = new FlowLayoutPanel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 58;
            bottom.Padding = new Padding(12, 8, 12, 4);
            Button save = Theme.MakeButton(L.T("حفظ", "Save"), 120);
            Theme.Fill(save, Theme.Green);
            save.Click += delegate
            {
                StopRecording();
                Result = rows.Where(r => r.Key != Keys.None || r.Combo != 0)
                    .Select(r => new ProfileShortcut { Id = r.Id, Key = r.Key, Combo = r.Combo }).ToList();
                DialogResult = DialogResult.OK;
            };
            Button cancel = Theme.MakeButton(L.T("إلغاء", "Cancel"), 110);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            bottom.Controls.Add(save);
            bottom.Controls.Add(cancel);
            CancelButton = cancel;

            ClientSize = new Size(720, Math.Min(660, 190 + rows.Count * 42));
            Controls.Add(grid);
            Controls.Add(bottom);

            poll.Interval = 30;
            poll.Tick += delegate { Poll(); };
            FormClosed += delegate { poll.Stop(); if (engine != null) engine.CombosOff = false; };
            Shown += delegate { ActiveControl = save; };
        }

        private void Show(Row r)
        {
            if (!r.Keys.Focused || r.Key != Keys.None) r.Keys.Text = r.Key == Keys.None ? "—" : ProfileShortcut.KeyText(r.Key);
            bool now = recording == r;
            r.Pad.Text = now ? L.T("اضغط الأزرار معًا على اليد…", "Hold the buttons on the pad…")
                : r.Combo == 0 ? "🎮 " + L.T("من اليد", "From pad") : "🎮 " + ProfileShortcut.ComboText(r.Combo);
            Theme.Fill(r.Pad, now ? Theme.Blue : Theme.Button);
        }

        private void TakeKey(Row r, Keys k)
        {
            Keys code = k & Keys.KeyCode;
            if ((code == Keys.Back || code == Keys.Delete || code == Keys.Escape) && (k & Keys.Modifiers) == 0) { r.Key = Keys.None; Show(r); return; }
            if (!ProfileShortcut.ValidKey(k)) return; // still waiting for the main key
            foreach (Row o in rows.Where(o => o != r && o.Key == k)) { o.Key = Keys.None; Show(o); } // one profile per shortcut
            r.Key = k;
            Show(r);
            ActiveControl = null;
        }

        private void StartRecording(Row r)
        {
            StopRecording();
            if (engine == null) return;
            recording = r;
            held = seen = 0;
            recordUntil = Environment.TickCount + 15000;
            engine.CombosOff = true;
            hint.ForeColor = Theme.Muted;
            Show(r);
            poll.Start();
        }

        private void StopRecording()
        {
            Row r = recording;
            recording = null;
            poll.Stop();
            if (r != null) Show(r);
        }

        // Collects every button held together; when all are let go, two or more make the combination.
        private void Poll()
        {
            if (recording == null || engine == null) return;
            uint now = 0;
            foreach (PadInfo p in engine.Snapshot) now |= engine.LiveState(p.Id).Buttons;
            if (now != 0) { seen |= now; held = now; return; }
            if (seen == 0)
            {
                if (Environment.TickCount > recordUntil) StopRecording();
                return;
            }
            Row r = recording;
            if (ProfileShortcut.ValidCombo(seen))
            {
                foreach (Row o in rows.Where(o => o != r && o.Combo == seen)) { o.Combo = 0; Show(o); }
                r.Combo = seen;
                hint.ForeColor = Theme.Muted;
            }
            else
            {
                hint.ForeColor = Theme.Amber;
                hint.Text = L.T("اضغط زرّين أو أكثر معًا (مثل Home/PS + ↑)، حتى لا يتغير البروفايل أثناء اللعب بالخطأ.",
                    "Hold two or more buttons together (like Home/PS + ↑), so a profile does not change by accident while playing.");
            }
            seen = 0;
            StopRecording();
        }

        public static void Preview(string output)
        {
            List<ProfileShortcut> sc = new List<ProfileShortcut> {
                new ProfileShortcut { Id = PadProfile.BrawlhallaId, Key = Keys.Control | Keys.Alt | Keys.B, Combo = (1u << 5) | (1u << 11) },
                new ProfileShortcut { Id = PadProfile.XboxId, Key = Keys.F9 } };
            using (ShortcutsDialog d = new ShortcutsDialog(null, new List<PadProfile> { new PadProfile { Id = "FIFA", Name = "FIFA" } }, sc))
                MainForm.SaveDialogPicture(d, output);
        }
    }
}
