using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PadSwitch
{
    // Names a profile and picks a type for each pad (or "no change"), and for any other pad.
    // Good for one game ("FIFA: all PS4") or for one pad ("my DualSense always PS4").
    internal sealed class ProfileDialog : Form
    {
        private sealed class Row { public string Key, Label; public ComboBox Choice; }

        private readonly TextBox name = new TextBox();
        private readonly List<Row> rows = new List<Row>();
        private readonly Label problem = Theme.MakeLabel(9.5f, Theme.Red);
        public PadProfile Result;

        private static string[] Choices()
        {
            return new[] { L.T("بدون تغيير", "No change"), L.T("الأصلية", "Original"), "Xbox", "PS4" };
        }

        private static ComboBox Combo(int index)
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.FlatStyle = FlatStyle.Flat;
            c.BackColor = Theme.Button;
            c.ForeColor = Theme.Text;
            c.Items.AddRange(Choices());
            c.SelectedIndex = index;
            c.Width = 150;
            c.Margin = new Padding(4, 4, 4, 4);
            return c;
        }

        private static int Index(PadMode? m) { return m.HasValue ? 1 + (int)m.Value : 0; }
        private static PadMode? Mode(ComboBox c) { return c.SelectedIndex <= 0 ? (PadMode?)null : (PadMode)(c.SelectedIndex - 1); }

        public ProfileDialog(PadProfile old, List<PadInfo> pads, List<PadProfile> existing)
        {
            Text = old == null ? L.T("بروفايل جديد", "New profile") : L.T("تعديل البروفايل", "Edit profile");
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
            Theme.TitleBar(this);

            TableLayoutPanel grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Fill;
            grid.AutoScroll = true;
            grid.Padding = new Padding(16, 12, 16, 6);
            grid.ColumnCount = 2;
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));

            Label nameLabel = Theme.MakeLabel(10f, Theme.Text);
            nameLabel.Text = L.T("اسم البروفايل (مثل اسم اللعبة):", "Profile name (for example the game):");
            grid.Controls.Add(nameLabel);
            grid.SetColumnSpan(nameLabel, 2);
            name.Dock = DockStyle.Fill;
            name.BackColor = Theme.Button;
            name.ForeColor = Theme.Text;
            name.BorderStyle = BorderStyle.FixedSingle;
            name.Font = new Font("Segoe UI", 11);
            name.MaxLength = 40;
            name.Text = old != null ? old.Name : "";
            grid.Controls.Add(name);
            grid.SetColumnSpan(name, 2);

            Label padsLabel = Theme.MakeLabel(9.5f, Theme.Muted);
            padsLabel.Text = L.T("نوع كل يد في هذا البروفايل:", "Type of each pad in this profile:");
            grid.Controls.Add(padsLabel);
            grid.SetColumnSpan(padsLabel, 2);

            // Pads connected now, then pads the profile already names that are not connected.
            int n = 0;
            foreach (PadInfo p in pads.Where(x => x.CanConvert && !string.IsNullOrEmpty(x.Key)))
            {
                n++;
                PadMode m;
                PadMode? start = old == null ? (PadMode?)p.Mode : old.Pads.TryGetValue(p.Key, out m) ? m : (PadMode?)null;
                AddRow(grid, p.Key, n + ". " + p.Name, start);
            }
            if (old != null)
                foreach (KeyValuePair<string, PadMode> kv in old.Pads.Where(kv => !rows.Any(r => string.Equals(r.Key, kv.Key, StringComparison.OrdinalIgnoreCase))))
                {
                    string label;
                    old.Labels.TryGetValue(kv.Key, out label);
                    AddRow(grid, kv.Key, (string.IsNullOrEmpty(label) ? L.T("يد", "Pad") : label) + L.T(" (غير متصلة)", " (not connected)"), kv.Value);
                }
            if (rows.Count == 0)
            {
                Label none = Theme.MakeLabel(9.5f, Theme.Muted);
                none.Text = L.T("لا توجد أيدٍ متصلة يمكن تحويلها. اختر نوع كل الأيادي من الأسفل.", "No convertible pads are connected. Pick the type for all pads below.");
                grid.Controls.Add(none);
                grid.SetColumnSpan(none, 2);
            }

            Label othersLabel = Theme.MakeLabel(10f, Theme.Text);
            othersLabel.Text = L.T("أي يد أخرى (وأي يد توصلها لاحقًا):", "Any other pad (and pads you connect later):");
            grid.Controls.Add(othersLabel);
            ComboBox o = Combo(old == null ? 0 : Index(old.Others));
            otherChoice = o;
            grid.Controls.Add(o);

            problem.Text = "";
            grid.Controls.Add(problem);
            grid.SetColumnSpan(problem, 2);
            grid.RowCount = grid.Controls.Count;
            foreach (Control c in grid.Controls) if (c is Label) ((Label)c).Height = 30;
            name.Height = 30;

            FlowLayoutPanel bottom = new FlowLayoutPanel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 58;
            bottom.Padding = new Padding(12, 8, 12, 4);
            Button save = Theme.MakeButton(L.T("حفظ وتطبيق", "Save and use"), 140);
            Theme.Fill(save, Theme.Green);
            save.Click += delegate
            {
                string text = name.Text.Trim();
                if (!PadProfile.ValidName(text)) { problem.Text = L.T("اكتب اسمًا (بدون [ ] أو * في أوله).", "Type a name (no [ ] and not starting with *)."); return; }
                bool taken = existing.Any(x => (old == null || x != old) && string.Equals(x.Id, text, StringComparison.OrdinalIgnoreCase));
                if (taken && old == null && MessageBox.Show(this, L.T("يوجد بروفايل بهذا الاسم. استبداله؟", "A profile with this name exists. Replace it?"), "PadSwitch",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2,
                    L.English ? (MessageBoxOptions)0 : MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign) != DialogResult.Yes) return;
                if (taken && old != null) { problem.Text = L.T("هذا الاسم مستخدم لبروفايل آخر.", "Another profile already has this name."); return; }
                PadProfile r = new PadProfile { Id = text, Name = text, Others = Mode(otherChoice) };
                foreach (Row row in rows)
                {
                    PadMode? m = Mode(row.Choice);
                    if (!m.HasValue) continue;
                    r.Pads[row.Key] = m.Value;
                    r.Labels[row.Key] = row.Label;
                }
                if (r.Pads.Count == 0 && !r.Others.HasValue) { problem.Text = L.T("اختر نوعًا ليد واحدة على الأقل.", "Pick a type for at least one pad."); return; }
                Result = r;
                DialogResult = DialogResult.OK;
            };
            Button cancel = Theme.MakeButton(L.T("إلغاء", "Cancel"), 110);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            bottom.Controls.Add(save);
            bottom.Controls.Add(cancel);
            AcceptButton = save;
            CancelButton = cancel;

            ClientSize = new Size(600, Math.Min(640, 250 + rows.Count * 40));
            Controls.Add(grid);
            Controls.Add(bottom);
        }

        private ComboBox otherChoice;

        private void AddRow(TableLayoutPanel grid, string key, string label, PadMode? start)
        {
            Label l = Theme.MakeLabel(10f, Theme.Text);
            l.Text = label;
            l.Height = 32;
            ComboBox c = Combo(Index(start));
            grid.Controls.Add(l);
            grid.Controls.Add(c);
            // Labels keep the pad's plain name for the "not connected" line later.
            string plain = label;
            int dot = plain.IndexOf(". ", StringComparison.Ordinal);
            if (dot > 0 && dot < 4) plain = plain.Substring(dot + 2);
            rows.Add(new Row { Key = key, Label = plain.Replace(L.T(" (غير متصلة)", " (not connected)"), ""), Choice = c });
        }

        // Picture of the dialog with sample pads; no engine needed.
        public static void Preview(string output)
        {
            List<PadInfo> pads = new List<PadInfo> {
                new PadInfo { Id = 1, Key = "a", Name = "Xbox Wireless Controller", CanConvert = true, Mode = PadMode.Xbox },
                new PadInfo { Id = 2, Key = "b", Name = "DualSense Wireless Controller", CanConvert = true, Mode = PadMode.Ps4 },
                new PadInfo { Id = 3, Key = "c", Name = "DualShock 4 Wireless Controller", CanConvert = true } };
            using (ProfileDialog d = new ProfileDialog(null, pads, new List<PadProfile>()))
            {
                d.name.Text = "FIFA";
                MainForm.SaveDialogPicture(d, output);
            }
        }
    }
}
