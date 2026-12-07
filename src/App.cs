using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("PadSwitch")]
[assembly: AssemblyVersion("1.1.0.0")]

namespace PadSwitch
{
    internal static class Theme
    {
        public static readonly Color Green = Color.FromArgb(46, 160, 92), Blue = Color.FromArgb(45, 105, 220);
        public static Color Back, Card, Button, Text, Muted, Amber, Red, Active, ActiveText, Selected,
            PicBody, PicEdge, PicPart, PicInk, PicLit;
        public static bool Dark { get; private set; }

        static Theme() { Apply(true); }

        // Dark is the default; the sun / moon buttons switch it.
        public static void Apply(bool dark)
        {
            Dark = dark;
            if (dark)
            {
                Back = Color.FromArgb(24, 26, 32); Card = Color.FromArgb(37, 40, 49); Button = Color.FromArgb(56, 60, 72);
                Text = Color.White; Muted = Color.FromArgb(175, 181, 194);
                Amber = Color.FromArgb(235, 170, 60); Red = Color.FromArgb(235, 90, 90);
                Active = Color.FromArgb(28, 78, 50); ActiveText = Color.FromArgb(120, 235, 160); Selected = Color.Gray;
                PicBody = Color.FromArgb(66, 71, 86); PicEdge = Color.FromArgb(105, 112, 130);
                PicPart = Color.FromArgb(44, 47, 58); PicInk = Color.FromArgb(200, 205, 215); PicLit = Color.FromArgb(70, 220, 120);
            }
            else
            {
                Back = Color.FromArgb(240, 242, 246); Card = Color.White; Button = Color.FromArgb(224, 228, 236);
                Text = Color.FromArgb(28, 31, 38); Muted = Color.FromArgb(96, 103, 118);
                Amber = Color.FromArgb(185, 115, 10); Red = Color.FromArgb(200, 45, 45);
                Active = Color.FromArgb(214, 242, 224); ActiveText = Color.FromArgb(20, 125, 65); Selected = Color.FromArgb(150, 156, 170);
                PicBody = Color.FromArgb(205, 210, 220); PicEdge = Color.FromArgb(140, 147, 162);
                PicPart = Color.FromArgb(240, 242, 246); PicInk = Color.FromArgb(70, 76, 90); PicLit = Color.FromArgb(30, 175, 85);
            }
        }

        // A coloured button keeps white text in both themes.
        public static void Fill(Button b, Color back)
        {
            b.BackColor = back;
            b.ForeColor = back == Button ? Text : Color.White;
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        // Dark or light title bar to match (Windows 10 2004 and later).
        public static void TitleBar(Form f)
        {
            f.HandleCreated += delegate { int on = Dark ? 1 : 0; DwmSetWindowAttribute(f.Handle, 20, ref on, 4); };
            if (f.IsHandleCreated) { int on = Dark ? 1 : 0; DwmSetWindowAttribute(f.Handle, 20, ref on, 4); }
        }

        public static Button MakeButton(string text, int width)
        {
            Button b = new Button();
            b.Text = text;
            b.Size = new Size(width, 38);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = Button;
            b.ForeColor = Text;
            b.Cursor = Cursors.Hand;
            b.Margin = new Padding(4);
            return b;
        }

        public static Label MakeLabel(float size, Color color)
        {
            Label l = new Label();
            l.AutoSize = false;
            l.AutoEllipsis = true;
            l.Dock = DockStyle.Fill;
            l.TextAlign = ContentAlignment.MiddleLeft; // mirrored to the right in RTL
            l.Font = new Font("Segoe UI", size);
            l.ForeColor = color;
            return l;
        }
    }

    internal sealed class PadCard : TableLayoutPanel
    {
        private readonly Label title = Theme.MakeLabel(11.5f, Theme.Text), detail = Theme.MakeLabel(9f, Theme.Muted);
        private readonly Label battery = Theme.MakeLabel(11f, Theme.Text);
        private readonly Button[] choices = new Button[3];
        private readonly Button calibrate = Theme.MakeButton(L.T("معايرة", "Calibrate"), 130);
        private readonly Button remap = Theme.MakeButton(L.T("الأزرار", "Buttons"), 82);
        private readonly PadPicture picture = new PadPicture();
        private readonly Button settings = Theme.MakeButton(L.T("إعدادات", "Settings"), 82);
        private PadOptions currentOptions;
        private bool hasLight, playStation;
        private bool calibrated;
        private Remap currentRemap;
        private string padName = "";

        // Lights the card green while any button on the pad is held, and a moment after,
        // so a quick press is easy to spot.
        private long activeUntil;
        private bool active;

        public void SetLive(int type, PadState s)
        {
            picture.SetPad(type, s);
            SetActive((s.Buttons != 0) || s.LT > 9830 || s.RT > 9830);
        }

        public void SetActive(bool held)
        {
            long now = Environment.TickCount;
            if (held) activeUntil = now + 400;
            bool on = held || now < activeUntil;
            if (on == active) return;
            active = on;
            BackColor = on ? Theme.Active : Theme.Card;
            title.ForeColor = on ? Theme.ActiveText : Theme.Text;
        }

        public PadCard(Engine engine, uint id)
        {
            RightToLeft = L.English ? RightToLeft.No : RightToLeft.Yes;
            BackColor = Theme.Card;
            Size = new Size(1240, 96);
            Margin = new Padding(6);
            Padding = new Padding(10, 8, 10, 8);
            ColumnCount = 4;
            RowCount = 2;
            ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 118));
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165));
            ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 660));
            RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            picture.Dock = DockStyle.Fill;
            Controls.Add(picture, 0, 0);
            SetRowSpan(picture, 2);
            Controls.Add(title, 1, 0);
            Controls.Add(detail, 1, 1);
            Controls.Add(battery, 2, 0);
            SetRowSpan(battery, 2);
            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.WrapContents = false;
            buttons.Padding = new Padding(0, 14, 0, 0);
            string[] names = { L.T("الأصلية", "Original"), "Xbox", "PS4" };
            for (int i = 0; i < 3; i++)
            {
                PadMode mode = (PadMode)i;
                choices[i] = Theme.MakeButton(names[i], 76);
                choices[i].Click += delegate { engine.SetMode(id, mode); };
                buttons.Controls.Add(choices[i]);
            }
            Button find = Theme.MakeButton(L.T("اهتزاز", "Rumble"), 72);
            find.Click += delegate { engine.Identify(id); };
            buttons.Controls.Add(find);
            calibrate.Click += delegate
            {
                if (calibrated) { engine.ClearCalibration(id); return; }
                if (MessageBox.Show(FindForm(), L.T("ضع اليد على سطح ثابت واترك العصوين دون لمس، ثم اضغط موافق.\n\n",
                    "Put the pad on a flat surface and leave both sticks untouched, then press OK.\n\n")
                    + L.T("بعدها اختر Xbox أو PS4 وفعّل إخفاء الأيدي الأصلية، لأن التصحيح يصل إلى اليد المحوَّلة فقط.", "Then pick Xbox or PS4 and turn on hiding the original pads, because the correction only reaches the converted pad."),
                    L.T("معايرة العصا", "Stick calibration"), MessageBoxButtons.OKCancel, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1,
                    L.English ? (MessageBoxOptions)0 : MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign) == DialogResult.OK) engine.Calibrate(id);
            };
            buttons.Controls.Add(calibrate);
            remap.Click += delegate
            {
                using (RemapDialog d = new RemapDialog(engine, id, padName, currentRemap))
                    if (d.ShowDialog(FindForm()) == DialogResult.OK) engine.SetRemap(id, d.Result);
            };
            buttons.Controls.Add(remap);
            settings.Click += delegate
            {
                using (PadOptionsDialog d = new PadOptionsDialog(engine, id, padName, currentOptions, hasLight, playStation))
                    if (d.ShowDialog(FindForm()) == DialogResult.OK) engine.SetOptions(id, d.Result);
            };
            buttons.Controls.Add(settings);
            Controls.Add(buttons, 3, 0);
            SetRowSpan(buttons, 2);
        }

        public static string BatteryText(PadInfo p)
        {
            if (p.Power == 2) return L.T("بدون بطارية", "No battery");
            if (p.Battery < 0) return p.Connection == 1 ? L.T("سلكي", "Wired") : L.T("غير متاحة", "Unavailable");
            string s = (p.Type == 2 || p.Type == 3 ? L.T("نحو ", "about ") : "") + p.Battery + "%";
            if (p.Power == 3) return s + L.T(" يشحن", " charging");
            return p.Power == 4 ? s + L.T(" مكتمل", " full") : s;
        }

        public void Show(PadInfo p, int number)
        {
            string[] types = { L.T("يد", "Pad"), L.T("يد", "Pad"), "Xbox 360", "Xbox One/Series", "PS3", "PS4", "PS5", "Switch Pro" };
            string type = p.Type >= 0 && p.Type < types.Length ? types[p.Type] : L.T("يد", "Pad");
            title.Text = number + (L.English ? ". " : ".‏ ") + p.Name; // RLM keeps the number on the right in Arabic
            string state = !p.CanConvert ? L.T("لا يمكن تحويلها", "Cannot be converted")
                : p.Converted ? L.T("تظهر أيضًا كيد ", "Also shows as ") + (p.Mode == PadMode.Xbox ? "Xbox" : "PS4")
                : p.Mode != PadMode.Original ? L.T("من هذا النوع أصلًا", "Already this type") : L.T("دون تحويل", "Not converted");
            string what = p.Calibrated && p.Remap != null ? L.T("مصحَّحة ومعيَّنة", "Calibrated and remapped") : p.Calibrated ? L.T("مصحَّحة", "Calibrated") : L.T("أزرارها معيَّنة", "Buttons remapped");
            if (p.Calibrated || p.Remap != null)
                state = p.Converted ? what + L.T(" كيد ", " as ") + (p.Mode == PadMode.Xbox ? "Xbox" : "PS4") : what + L.T("، اختر Xbox أو PS4", ", pick Xbox or PS4");
            currentRemap = p.Remap;
            currentOptions = p.Options;
            hasLight = p.HasLight;
            bool changed = p.Options != null && !p.Options.IsDefault;
            Theme.Fill(settings, changed ? Theme.Blue : Theme.Button);
            playStation = p.Type == 4 || p.Type == 5 || p.Type == 6;
            padName = p.Name;
            remap.Enabled = p.CanConvert;
            Theme.Fill(remap, p.Remap != null ? Theme.Blue : Theme.Button);
            detail.Text = type + " · " + (p.Note.Length > 0 ? p.Note : state);
            detail.ForeColor = p.Note.Length > 0 ? Theme.Amber : Theme.Muted;
            calibrated = p.Calibrated;
            calibrate.Text = p.Calibrated ? L.T("إلغاء المعايرة", "Clear calibration") : L.T("معايرة", "Calibrate");
            calibrate.Enabled = p.CanConvert;
            battery.Text = L.T("البطارية: ", "Battery: ") + BatteryText(p);
            battery.ForeColor = p.Battery < 0 ? Theme.Muted : p.Battery <= 20 ? Theme.Red : p.Battery <= 45 ? Theme.Amber : Theme.Green;
            for (int i = 0; i < 3; i++)
            {
                bool on = (int)p.Mode == i;
                Theme.Fill(choices[i], !on ? Theme.Button : i == 1 ? Theme.Green : i == 2 ? Theme.Blue : Theme.Selected);
                choices[i].Enabled = i == 0 || p.CanConvert;
            }
            // Disabled buttons fade into the card so they do not look clickable.
            foreach (Button b in new[] { choices[1], choices[2], calibrate, remap })
                if (!b.Enabled) b.BackColor = Theme.Back;
        }
    }

    internal sealed class MainForm : Form
    {
        private readonly Engine engine = new Engine();
        private FlowLayoutPanel list;
        private Label status, empty;
        private readonly Dictionary<uint, PadCard> cards = new Dictionary<uint, PadCard>();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private bool hideOn;

        public MainForm()
        {
            Text = "PadSwitch";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10);
            Theme.TitleBar(this);
            ClientSize = new Size(1290, 640);
            MinimumSize = new Size(1310, 400);
            StartPosition = FormStartPosition.CenterScreen;
            engine.Persist = true;
            AskDownload = AskHidHide;
            OpenDownloadPage = OpenHidHidePage;
            hideOn = HidHide.Installed && SettingsStore.LoadHide();
            BuildUi();
            engine.SetHide(hideOn);
            timer.Interval = 50;
            timer.Tick += delegate { RefreshPads(); };
            Shown += delegate { if (sample == null) { engine.Start(); timer.Start(); } RefreshPads(); };
            FormClosed += delegate { timer.Stop(); engine.Dispose(); };
        }

        // Tests replace these so no dialog or browser opens.
        public Func<bool> AskDownload;
        public Action OpenDownloadPage;

        private bool AskHidHide()
        {
            return MessageBox.Show(this,
                L.T("خيار الإخفاء لا يعمل إلا بعد تثبيت تعريف HidHide، فهو الذي يخفي اليد الأصلية عن الألعاب.\n\n"
                    + "هل تريد فتح صفحة التحميل؟ بعد التثبيت أعد تشغيل الكمبيوتر ثم افتح PadSwitch.",
                    "Hiding works only after the HidHide driver is installed; it is what hides the original pad from games.\n\n"
                    + "Open the download page? After installing, restart the PC and open PadSwitch again."),
                "HidHide", MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1,
                L.English ? (MessageBoxOptions)0 : MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign) == DialogResult.Yes;
        }

        private static void OpenHidHidePage()
        {
            try { System.Diagnostics.Process.Start(HidHide.DownloadPage); } catch (Exception) { }
        }

        private void Segment(Control parent, string text, bool active, int gap, Action click)
        {
            Button b = Theme.MakeButton(text, 44);
            b.Height = 32;
            b.Font = new Font(text.Length == 1 ? "Segoe UI Symbol" : "Segoe UI", text.Length == 1 ? 12f : 9.5f, FontStyle.Bold);
            b.Margin = new Padding(gap, 9, 0, 4);
            b.Padding = new Padding(0);
            Theme.Fill(b, active ? Theme.Blue : Theme.Button);
            b.Click += delegate { click(); };
            parent.Controls.Add(b);
        }

        private void SetLanguage(bool english)
        {
            if (L.English == english) return;
            L.English = english;
            try { SettingsStore.SaveValue("lang", english ? "en" : "ar"); } catch (Exception) { }
            BuildUi();
            RefreshPads();
        }

        private void SetTheme(bool dark)
        {
            if (Theme.Dark == dark) return;
            Theme.Apply(dark);
            try { SettingsStore.SaveValue("theme", dark ? "dark" : "light"); } catch (Exception) { }
            Theme.TitleBar(this);
            BuildUi();
            RefreshPads();
        }

        // Builds every control in the current language and theme; called again when either changes.
        private void BuildUi()
        {
            SuspendLayout();
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            foreach (Control c in Controls.Cast<Control>().ToList()) c.Dispose();
            Controls.Clear();
            cards.Clear();
            RightToLeft = L.English ? RightToLeft.No : RightToLeft.Yes;

            FlowLayoutPanel top = new FlowLayoutPanel();
            top.Dock = DockStyle.Top;
            top.Height = 58;
            top.AutoSize = true; // wraps to a second row when the window is narrow
            top.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            top.MinimumSize = new Size(0, 58);
            top.Padding = new Padding(8, 6, 8, 4);
            AddAll(top, L.T("الكل Xbox", "All Xbox"), PadMode.Xbox);
            AddAll(top, L.T("الكل PS4", "All PS4"), PadMode.Ps4);
            AddAll(top, L.T("إيقاف التحويل", "Stop converting"), PadMode.Original);
            bool hidHide = HidHide.Installed;
            CheckBox hide = new CheckBox();
            hide.Text = L.T("إخفاء الأيدي الأصلية المحوَّلة عن الألعاب", "Hide converted original pads from games")
                + (hidHide ? "" : L.T(" (يتطلب HidHide)", " (needs HidHide)"));
            hide.AutoSize = true;
            hide.Margin = new Padding(12, 12, 4, 4);
            hide.Checked = hideOn && hidHide;
            hide.CheckedChanged += delegate
            {
                // Hiding is done by the HidHide driver; without it, explain and offer the download.
                if (hide.Checked && !HidHide.Installed)
                {
                    hide.Checked = false;
                    if (AskDownload()) OpenDownloadPage();
                    return;
                }
                hideOn = hide.Checked;
                engine.SetHide(hideOn);
            };
            top.Controls.Add(hide);
            if (!hidHide)
            {
                LinkLabel get = new LinkLabel();
                get.Text = L.T("تحميل HidHide", "Download HidHide");
                get.AutoSize = true;
                get.Margin = new Padding(0, 14, 4, 4);
                get.LinkColor = get.ActiveLinkColor = Theme.Blue;
                get.VisitedLinkColor = Theme.Blue;
                get.LinkClicked += delegate { OpenDownloadPage(); };
                top.Controls.Add(get);
            }
            // Compact switches: AR / EN and light ☀ / dark ☾.
            Segment(top, "AR", !L.English, 24, delegate { SetLanguage(false); });
            Segment(top, "EN", L.English, 0, delegate { SetLanguage(true); });
            Segment(top, "☀", !Theme.Dark, 16, delegate { SetTheme(false); });
            Segment(top, "☾", Theme.Dark, 0, delegate { SetTheme(true); });
            CheckBox autostart = new CheckBox();
            autostart.Text = L.T("التشغيل مع ويندوز", "Start with Windows");
            autostart.AutoSize = true;
            autostart.Margin = new Padding(16, 14, 4, 4);
            autostart.Checked = Startup.IsEnabled();
            autostart.CheckedChanged += delegate
            {
                try { Startup.Set(autostart.Checked, Application.ExecutablePath); }
                catch (Exception e)
                {
                    status.ForeColor = Theme.Red;
                    status.Text = L.T("تعذر تغيير التشغيل مع ويندوز: ", "Could not change Start with Windows: ") + e.Message;
                }
            };
            top.Controls.Add(autostart);

            list = new FlowLayoutPanel();
            list.Dock = DockStyle.Fill;
            list.AutoScroll = true;
            list.FlowDirection = FlowDirection.TopDown;
            list.WrapContents = false;
            list.Padding = new Padding(8, 2, 8, 8);
            empty = Theme.MakeLabel(13f, Theme.Muted);
            empty.Text = L.T("لا توجد أيدٍ متصلة.\nوصّل يدًا وستظهر هنا تلقائيًا.", "No pads connected.\nConnect a pad and it will show up here.");
            empty.TextAlign = ContentAlignment.MiddleCenter;
            status = Theme.MakeLabel(9.5f, Theme.Muted);
            status.Dock = DockStyle.Bottom;
            status.Height = 44;
            status.Padding = new Padding(12, 0, 12, 0);

            Controls.Add(list);
            Controls.Add(empty);
            Controls.Add(top);
            Controls.Add(status);
            ResumeLayout(true);
        }

        private void AddAll(Control parent, string text, PadMode mode)
        {
            Button b = Theme.MakeButton(text, 125);
            b.Click += delegate { engine.SetAll(mode); };
            parent.Controls.Add(b);
        }

        // Draws the window with sample pads; does not start the engine.
        public static void Preview(string output)
        {
            using (MainForm f = new MainForm())
            {
                f.sample = new List<PadInfo> {
                    new PadInfo { Id = 1, Name = "Xbox Wireless Controller", Type = 3, Battery = 70, Power = 1, Connection = 2, Mode = PadMode.Xbox, Converted = true, CanConvert = true, Calibrated = true },
                    new PadInfo { Id = 2, Name = "DualShock 4 Wireless Controller", Type = 5, Battery = 35, Power = 1, Connection = 2, Mode = PadMode.Xbox, Converted = true, CanConvert = true, Remap = Remap.Parse("1,0,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22") },
                    new PadInfo { Id = 3, Name = "DualSense Wireless Controller", Type = 6, Battery = 15, Power = 3, Connection = 1, CanConvert = true, HasLight = true, Options = new PadOptions { Rumble = 0, Light = 30 } },
                    new PadInfo { Id = 4, Name = "USB Gamepad", Type = 1, Battery = -1, Power = 0, Connection = 1 } };
                f.Shown += delegate
                {
                    f.RefreshPads();
                    f.BeginInvoke((Action)delegate
                    {
                        Application.DoEvents();
                        Thread.Sleep(500);
                        using (Bitmap b = new Bitmap(f.Width, f.Height))
                        {
                            using (Graphics g = Graphics.FromImage(b))
                            {
                                IntPtr dc = g.GetHdc();
                                PrintWindow(f.Handle, dc, 2);
                                g.ReleaseHdc(dc);
                            }
                            b.Save(output);
                        }
                        f.Close();
                    });
                };
                Application.Run(f);
            }
        }

        [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);

        // Shows a dialog, saves a picture of it and closes it.
        public static void SaveDialogPicture(Form d, string output)
        {
            d.StartPosition = FormStartPosition.CenterScreen;
            d.Shown += delegate
            {
                d.BeginInvoke((Action)delegate
                {
                    Application.DoEvents();
                    Thread.Sleep(400);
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

        // Preview only: pad 1 holds A and a trigger, pad 2 holds cross and tilts a stick.
        private static PadState SampleState(uint id)
        {
            PadState s = new PadState();
            if (id == 1) { s.Buttons = (1u << 0) | (1u << 11); s.RT = 24000; s.LX = -30000; }
            if (id == 2) { s.Buttons = 1u << 0 | (1u << 9); s.RY = 30000; }
            return s;
        }
        private List<PadInfo> sample;

        private void RefreshPads()
        {
            List<PadInfo> pads = sample ?? engine.Snapshot;
            foreach (uint id in cards.Keys.Where(k => pads.All(p => p.Id != k)).ToList())
            {
                list.Controls.Remove(cards[id]);
                cards[id].Dispose();
                cards.Remove(id);
            }
            for (int i = 0; i < pads.Count; i++)
            {
                PadCard card;
                if (!cards.TryGetValue(pads[i].Id, out card))
                {
                    card = new PadCard(engine, pads[i].Id);
                    card.Scale(new SizeF(CurrentAutoScaleDimensions.Width / 96f, CurrentAutoScaleDimensions.Height / 96f));
                    cards[pads[i].Id] = card;
                    list.Controls.Add(card);
                }
                card.Show(pads[i], i + 1);
                card.SetLive(pads[i].Type, sample == null ? engine.LiveState(pads[i].Id) : SampleState(pads[i].Id));
            }
            list.Visible = pads.Count > 0;
            empty.Visible = pads.Count == 0;

            int xbox = pads.Count(p => p.Converted ? p.Mode == PadMode.Xbox : p.Type == 2 || p.Type == 3);
            string error = engine.Error;
            status.ForeColor = error.Length > 0 ? Theme.Red : xbox > 4 ? Theme.Amber : Theme.Muted;
            status.Text = error.Length > 0 ? error
                : xbox > 4 ? L.T("ألعاب XInput ترى 4 أيدي Xbox فقط. حوّل الباقي إلى PS4 إذا كانت اللعبة تدعمه.", "XInput games see only 4 Xbox pads. Convert the rest to PS4 if the game supports it.")
                : L.T("الأيدي المتصلة: ", "Connected pads: ") + pads.Count + L.T(" · أبقِ البرنامج مفتوحًا أثناء اللعب.", " · Keep PadSwitch open while playing.");
        }
    }

    internal static class SelfTest
    {
        [DllImport("xinput1_4.dll")] private static extern int XInputGetState(uint index, byte[] state);
        [DllImport("xinput1_4.dll")] private static extern int XInputSetState(uint index, ref uint motors);
        private static readonly StringBuilder Log = new StringBuilder();
        private static int failed;

        private static void Check(string name, bool ok, string note)
        {
            if (!ok) failed++;
            Log.AppendLine((ok ? "PASS  " : "FAIL  ") + name + (note.Length > 0 ? "  [" + note + "]" : ""));
        }

        private static bool Until(Func<bool> test, int ms)
        {
            for (int t = 0; t < ms; t += 10)
            {
                Sdl.SDL_UpdateGamepads();
                if (test()) return true;
                Thread.Sleep(10);
            }
            return false;
        }

        private static void Mapping()
        {
            PadState s = new PadState();
            byte[] d = Mapper.ToDs4(s);
            Check("DS4 neutral", d[0] == 128 && d[1] == 128 && d[4] == 8 && d[5] == 0, "");
            s.Buttons = (1u << 0) | (1u << 11) | (1u << 14);
            s.LY = short.MinValue; s.LT = short.MaxValue;
            d = Mapper.ToDs4(s);
            Check("DS4 cross + up-right + L2", d[4] == 0x21 && d[5] == 0x04 && d[1] == 0 && d[7] == 255, "");
            byte[] x = Mapper.ToXbox(s);
            Check("Xbox A + up-right + LT, Y flipped", BitConverter.ToUInt16(x, 0) == 0x1009 && x[2] == 255
                && BitConverter.ToInt16(x, 6) == short.MaxValue, "");
            Check("No pointless conversion", !Mapper.NeedsVirtual(3, PadMode.Xbox, false) && !Mapper.NeedsVirtual(5, PadMode.Ps4, false)
                && Mapper.NeedsVirtual(3, PadMode.Ps4, false) && Mapper.NeedsVirtual(5, PadMode.Xbox, false) && Mapper.NeedsVirtual(6, PadMode.Ps4, false), "");
            Check("Calibrated pad is converted to its own type", Mapper.NeedsVirtual(3, PadMode.Xbox, true) && !Mapper.NeedsVirtual(3, PadMode.Original, true), "");
            Calibration c = new Calibration(1122, 0, 2048, -26424);
            PadState t = new PadState();
            t.LX = 1122; t.RX = 2048; t.RY = -26424;
            PadState o = c.Apply(t);
            Check("Calibration centres the drifting stick", o.LX == 0 && o.LY == 0 && o.RX == 0 && o.RY == 0, Text(o));
            t.RY = short.MinValue; short up = c.Apply(t).RY;
            t.RY = short.MaxValue; short down = c.Apply(t).RY;
            Check("Calibration keeps full travel both ways", up == short.MinValue && down == short.MaxValue, up + ", " + down);
            string problem;
            Measurement moved = new Measurement();
            moved.Add(new PadState()); moved.Add(t);
            Check("Moving stick is refused", moved.Finish(out problem) == null && problem.Length > 0, "");
            Measurement stuck = new Measurement();
            stuck.Add(t);
            Check("Stick stuck at the edge is refused", stuck.Finish(out problem) == null && problem.Length > 0, "");
            Check("Device path parsing", DeviceTree.InstanceId(@"\\?\HID#VID_045E&PID_02FF&IG_00#8&1&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}")
                == @"HID\VID_045E&PID_02FF&IG_00\8&1&0&0000", "");
            List<string> nodes = DeviceTree.NodesToHide(new List<string> { @"HID\A&IG_00\1", @"USB\A&IG_00\1", "ROOT" });
            Check("Xbox hides HID and parent", nodes.Count == 2, "");
            Remap r = new Remap();
            PadState k = new PadState();
            k.Buttons = 1u << 0; k.LT = 20000; k.LX = 100; k.RX = -100;
            Check("Unchanged layout passes everything through", r.IsIdentity && r.Apply(k).Same(k), "");
            r.Target[0] = 1; r.Target[1] = 0;            // swap A and B
            Check("A and B swapped", r.Apply(k).Buttons == 1u << 1, "0x" + r.Apply(k).Buttons.ToString("X"));
            r.Target[Remap.LT] = 9;                       // LT acts as LB
            PadState m = r.Apply(k);
            Check("Trigger past 30% presses a button", (m.Buttons & (1u << 9)) != 0 && m.LT == 0, Text(m));
            k.LT = 5000;
            Check("Light trigger touch is not a press", (r.Apply(k).Buttons & (1u << 9)) == 0, "");
            r.Target[3] = Remap.RT;                       // Y pulls RT fully
            k.Buttons = 1u << 3;
            Check("Button drives a trigger fully", r.Apply(k).RT == short.MaxValue && r.Apply(k).Buttons == 0, Text(r.Apply(k)));
            r.Target[3] = Remap.None;
            Check("Disabled button sends nothing", r.Apply(k).Buttons == 0 && r.Apply(k).RT == 0, "");
            r.SwapSticks = true;
            Check("Sticks swapped", r.Apply(k).LX == -100 && r.Apply(k).RX == 100, "");
            Remap back = Remap.Parse(r.Serialize());
            Check("Remap saved and read back", back != null && back.Serialize() == r.Serialize(), r.Serialize());
            Check("Broken remap line is ignored", Remap.Parse("1,2,x") == null && Remap.Parse(string.Join(",", Enumerable.Repeat("99", Remap.Count).ToArray())) == null, "");
            Check("Wireless address from the USB node", Engine.GipAddress(new List<string> { @"HID\VID_045E&PID_0B12&IG_00\8&1&0&0000",
                @"USB\VID_045E&PID_0B12&IG_00\01&00&0000014E3688ED7E", @"USB\VID_045E&PID_02E6\023996" }) == "0000014E3688ED7E", "");
            Check("Wired pad has no wireless address", Engine.GipAddress(new List<string> { @"HID\VID_054C&PID_05C4\1", @"USB\VID_054C&PID_05C4\5&1" }) == null, "");
            PadOptions half = new PadOptions { Rumble = 50, Light = 20 };
            Check("Rumble strength scales the motors", half.Scale(0xFFFF) == 0x7FFF && new PadOptions { Rumble = 0 }.Scale(0xFFFF) == 0
                && new PadOptions().Scale(0x1234) == 0x1234, "");
            PadOptions round = PadOptions.Parse(half.Serialize());
            Check("Pad settings saved and read back", round != null && round.Rumble == 50 && round.Light == 20, half.Serialize());
            Check("Broken pad settings are ignored", PadOptions.Parse("150,0") == null && PadOptions.Parse("50,-5") == null && PadOptions.Parse("x") == null, "");
            Check("Default settings are not stored", new PadOptions().IsDefault && !half.IsDefault, "");
            PadOptions pink = PadOptions.Parse("100,50,FF00A0");
            string realKey = Startup.KeyPath;
            try
            {
                Startup.KeyPath = @"Software\PadSwitchTest";
                Startup.Set(true, @"C:\Pads\PadSwitch.exe");
                bool on = Startup.IsEnabled();
                Startup.Refresh(@"D:\Moved\PadSwitch.exe");
                string movedTo;
                using (Microsoft.Win32.RegistryKey rk = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Startup.KeyPath))
                    movedTo = rk.GetValue(Startup.ValueName) as string;
                Startup.Set(false, "");
                Check("Start with Windows on, follows a moved exe, and off", on && movedTo == Startup.Command(@"D:\Moved\PadSwitch.exe") && !Startup.IsEnabled(), movedTo ?? "");
            }
            finally
            {
                Startup.KeyPath = realKey;
                try { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\PadSwitchTest", false); } catch (Exception) { }
            }
            string realCal = CalibrationStore.File_;
            string badCal = Path.Combine(Path.GetTempPath(), "padswitch-bad-calibration.txt");
            try
            {
                CalibrationStore.File_ = badCal;
                File.WriteAllBytes(badCal, new byte[] { 0xFF, 0xFE, 0x00, 0x41, 0x09, 0x09, 0x0A, 0xC3 });
                bool garbage = CalibrationStore.Load().Count == 0;
                File.WriteAllText(badCal, "a\tx\ty\nb\t1\t2\t3\t99999\nc\t1\t2\t3\t4\n");
                bool partial = CalibrationStore.Load().Count == 1;
                bool locked;
                using (FileStream hold = new FileStream(badCal, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    locked = CalibrationStore.Load().Count == 0;
                Check("Damaged or locked calibration file is ignored, good lines kept", garbage && partial && locked, "");
            }
            catch (Exception e) { Check("Damaged or locked calibration file is ignored, good lines kept", false, e.Message); }
            finally { CalibrationStore.File_ = realCal; try { File.Delete(badCal); } catch (Exception) { } }
            Check("SDL3.dll missing message is clear in both languages", Engine.SdlMissing.Contains("SDL3.dll"), "");
            Check("Light colour saved and dimmed", pink != null && pink.Color == 0xFF00A0 && pink.Shown(50) == 0x7F0050
                && PadOptions.Parse("100,50").Color == PadOptions.DefaultColor && PadOptions.Parse("100,50,ZZZ") == null, "");
            Check("HidHide list parsing", HidHide.Parse("--dev-hide \"HID\\A\\1\"\r\n--app-reg \"C:\\x.exe\"", "--dev-hide").SetEquals(new[] { @"HID\A\1" }), "");
        }

        private static void Devices()
        {
            Sdl.Start();
            int v = Sdl.SDL_GetVersion();
            Log.AppendLine("SDL " + v / 1000000 + "." + v / 1000 % 1000 + "." + v % 1000);
            Until(delegate { return false; }, 500);
            HashSet<uint> before = new HashSet<uint>(Sdl.Gamepads());
            Log.AppendLine("Gamepads before test: " + before.Count);
            using (VigemBus bus = new VigemBus())
            {
                Check("Connect to ViGEmBus", true, "");
                using (VirtualPad ds4 = bus.Plug(PadMode.Ps4))
                {
                    uint sonyId = 0;
                    bool seen = Until(delegate
                    {
                        sonyId = Sdl.Gamepads().FirstOrDefault(i => !before.Contains(i) && Sdl.SDL_GetGamepadVendorForID(i) == 0x054C);
                        return sonyId != 0;
                    }, 8000);
                    Check("SDL sees virtual PS4", seen, seen ? "type " + Sdl.SDL_GetRealGamepadTypeForID(sonyId) : "");
                    if (seen) CheckVirtual("PS4", sonyId);

                    using (VirtualPad xbox = bus.Plug(PadMode.Xbox))
                    {
                        uint index = 99;
                        bool slot = Until(delegate { return bus.UserIndex(xbox.Serial, out index) == 0 && index < 4; }, 5000);
                        Check("Virtual Xbox gets an XInput slot", slot, "first reported: " + index);
                        uint xboxId = 0;
                        bool xSeen = Until(delegate
                        {
                            xboxId = Sdl.Gamepads().FirstOrDefault(i => !before.Contains(i) && i != sonyId);
                            return xboxId != 0;
                        }, 8000);
                        Check("SDL sees virtual Xbox", xSeen, "");
                        if (xSeen) CheckVirtual("Xbox", xboxId);

                        // Windows has only four XInput slots; real pads may hold all of them.
                        int taken = 0;
                        for (uint i = 0; i < 4; i++) if (XInputGetState(i, new byte[16]) == 0) taken++;
                        if (seen && slot && taken == 4 && PhysicalXInputPads() >= 4)
                            Log.AppendLine("SKIP  PS4 -> Xbox end to end: real pads hold all four XInput slots");
                        else if (seen && slot) Pipeline(ds4, xbox, sonyId, index);
                    }
                }
            }
            Check("Virtual pads removed", Until(delegate { return Sdl.Gamepads().All(i => before.Contains(i)); }, 5000), "");
            Sdl.SDL_Quit();
        }

        private static void CheckVirtual(string name, uint id)
        {
            bool isVirtual;
            string path = Sdl.PathOf(id);
            DeviceTree.Chain(DeviceTree.InstanceId(path), out isVirtual);
            Check(name + " recognised as virtual (no feedback loop)", isVirtual, path);
        }

        // Virtual PS4 stands in for a real pad: PS4 -> SDL -> mapping -> Xbox -> XInput
        // Real (non-virtual) XInput-style pads that SDL lists.
        private static int PhysicalXInputPads()
        {
            int n = 0;
            foreach (uint id in Sdl.Gamepads())
            {
                int type = Sdl.SDL_GetRealGamepadTypeForID(id);
                if (type != 2 && type != 3) continue;
                bool isVirtual;
                DeviceTree.Chain(DeviceTree.InstanceId(Sdl.PathOf(id)), out isVirtual);
                if (!isVirtual) n++;
            }
            return n;
        }

        private static void Pipeline(VirtualPad ds4, VirtualPad xbox, uint sonyId, uint index)
        {
            IntPtr pad = Sdl.SDL_OpenGamepad(sonyId);
            Check("Open PS4 through SDL", pad != IntPtr.Zero, "");
            if (pad == IntPtr.Zero) return;
            PadState input = new PadState();
            input.Buttons = (1u << 0) | (1u << 9) | (1u << 11);
            input.LX = 32767;
            input.RT = 32767;
            byte[] state = new byte[16];
            bool ok = Until(delegate
            {
                ds4.Submit(input);
                xbox.Submit(Sdl.Read(pad));
                // The driver can report slot 0 before Windows assigns the real one, and a
                // physical pad may own slot 0, so find the slot that receives this input.
                for (uint i = 0; i < 4; i++)
                {
                    byte[] x = new byte[16];
                    if (XInputGetState(i, x) != 0 || BitConverter.ToUInt16(x, 4) != 0x1101
                        || x[7] <= 250 || BitConverter.ToInt16(x, 8) <= 32000) continue;
                    index = i;
                    state = x;
                    return true;
                }
                return false;
            }, 4000);
            Log.AppendLine("INFO  input arrived in XInput slot " + (ok ? index.ToString() : "none"));
            Check("PS4 -> Xbox end to end", ok, "buttons 0x" + BitConverter.ToUInt16(state, 4).ToString("X4") + ", RT " + state[7] + ", LX " + BitConverter.ToInt16(state, 8));
            int percent;
            int power = Sdl.SDL_GetGamepadPowerInfo(pad, out percent);
            Log.AppendLine("INFO  virtual PS4 battery: state " + power + ", percent " + percent);

            if (!ok) { Sdl.SDL_CloseGamepad(pad); return; } // never rumble an unrelated pad
            uint motors = 0x8000FFFF; // low motor = FFFF, high motor = 8000
            Check("Xbox rumble reaches PadSwitch", Until(delegate { XInputSetState(index, ref motors); return xbox.Rumble != 0; }, 3000), "0x" + xbox.Rumble.ToString("X4"));
            motors = 0;
            XInputSetState(index, ref motors);
            Check("PS4 rumble reaches PadSwitch", Until(delegate { Sdl.SDL_RumbleGamepad(pad, 0xFFFF, 0x8000, 500); return ds4.Rumble != 0; }, 3000), "0x" + ds4.Rumble.ToString("X4"));
            Sdl.SDL_RumbleGamepad(pad, 0, 0, 0);
            Sdl.SDL_CloseGamepad(pad);
        }

        [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr SDL_GetGamepadJoystick(IntPtr pad);
        [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int SDL_GetNumJoystickAxes(IntPtr joystick);
        [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)] private static extern short SDL_GetJoystickAxis(IntPtr joystick, int axis);
        [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr SDL_GetGamepadMapping(IntPtr pad);

        private static string Text(PadState s)
        {
            return "btn 0x" + s.Buttons.ToString("X") + " L " + s.LX + "," + s.LY + " R " + s.RX + "," + s.RY + " T " + s.LT + "," + s.RT;
        }

        private static string XInputText()
        {
            StringBuilder b = new StringBuilder();
            for (uint i = 0; i < 4; i++)
            {
                byte[] x = new byte[16];
                if (XInputGetState(i, x) != 0) continue;
                b.Append("slot" + i + " btn 0x" + BitConverter.ToUInt16(x, 4).ToString("X4") + " L " + BitConverter.ToInt16(x, 8) + "," + BitConverter.ToInt16(x, 10)
                    + " R " + BitConverter.ToInt16(x, 12) + "," + BitConverter.ToInt16(x, 14) + " T " + x[6] + "," + x[7] + "  ");
            }
            return b.Length > 0 ? b.ToString() : "none";
        }

        private static void Sample(string label, Engine engine, uint id, IntPtr real, IntPtr converted)
        {
            PadInfo p = engine.Snapshot.FirstOrDefault(x => x.Id == id);
            Log.AppendLine(label + (p == null ? " pad missing" : " battery " + p.Battery + "% state " + p.Power + " converted " + p.Converted)
                + (engine.Error.Length > 0 ? " ERROR " + engine.Error : ""));
            Log.AppendLine("   SDL real : " + Text(Sdl.Read(real)));
            Log.AppendLine("   XInput   : " + XInputText() + "(up is positive)");
            if (converted != IntPtr.Zero) Log.AppendLine("   Virtual  : " + Text(Sdl.Read(converted)));
        }

        // Runs the real engine on the first connected pad. Never turns hiding on.
        public static int Live(string output)
        {
            Engine engine = new Engine();
            try
            {
                engine.Start();
                for (int t = 0; t < 80 && !engine.Snapshot.Any(p => p.CanConvert); t++) Thread.Sleep(100);
                PadInfo pad = engine.Snapshot.FirstOrDefault(p => p.CanConvert);
                Check("Real pad found", pad != null, pad == null ? engine.Error : pad.Name);
                if (pad != null)
                {
                    Thread.Sleep(2000);
                    IntPtr real = Sdl.SDL_OpenGamepad(pad.Id);
                    IntPtr joystick = SDL_GetGamepadJoystick(real);
                    IntPtr map = SDL_GetGamepadMapping(real);
                    Log.AppendLine("mapping: " + Sdl.Utf8(map));
                    Sdl.SDL_free(map);
                    StringBuilder axes = new StringBuilder("raw axes:");
                    for (int i = 0; i < SDL_GetNumJoystickAxes(joystick); i++) axes.Append(" " + SDL_GetJoystickAxis(joystick, i));
                    Log.AppendLine(axes.ToString());
                    for (int i = 0; i < 4; i++) { Sample("BEFORE", engine, pad.Id, real, IntPtr.Zero); Thread.Sleep(500); }

                    PadMode mode = pad.Type == 5 ? PadMode.Xbox : PadMode.Ps4;
                    HashSet<uint> before = new HashSet<uint>(Sdl.Gamepads());
                    engine.SetMode(pad.Id, mode);
                    uint id = 0;
                    for (int t = 0; t < 80 && id == 0; t++)
                    {
                        Thread.Sleep(100);
                        id = Sdl.Gamepads().FirstOrDefault(i => !before.Contains(i));
                    }
                    Check("Virtual " + mode + " appeared", id != 0, "type " + (id == 0 ? 0 : Sdl.SDL_GetRealGamepadTypeForID(id)));
                    IntPtr converted = id == 0 ? IntPtr.Zero : Sdl.SDL_OpenGamepad(id);
                    if (converted != IntPtr.Zero)
                    {
                        Thread.Sleep(1500);
                        for (int i = 0; i < 12; i++) { Sample("DURING", engine, pad.Id, real, converted); Thread.Sleep(500); }
                        Check("Rumble sent to the virtual pad (should be felt)", Sdl.SDL_RumbleGamepad(converted, 0xC000, 0xC000, 700), "");
                        Thread.Sleep(1200);
                        Check("Virtual pad is not listed as a source", engine.Snapshot.All(p => p.Id != id), "");
                        Sdl.SDL_CloseGamepad(converted);
                    }
                    engine.SetMode(pad.Id, PadMode.Original);
                    Thread.Sleep(2500);
                    Sample("AFTER", engine, pad.Id, real, IntPtr.Zero);
                    Check("Virtual pad removed", id == 0 || !Sdl.Gamepads().Contains(id), "");
                    Sdl.SDL_CloseGamepad(real);
                }
            }
            catch (Exception e) { Check("Unexpected error", false, e.ToString()); }
            engine.Dispose();
            Log.AppendLine("FAILED: " + failed);
            File.WriteAllText(output, Log.ToString(), Encoding.UTF8);
            return failed == 0 ? 0 : 1;
        }

        // Calibrates the first real pad in memory only and checks both output types.
        public static int LiveCalibration(string output)
        {
            Engine engine = new Engine();
            engine.UseSavedCalibration = false;
            try
            {
                engine.Start();
                for (int t = 0; t < 80 && !engine.Snapshot.Any(p => p.CanConvert); t++) Thread.Sleep(100);
                PadInfo pad = engine.Snapshot.FirstOrDefault(p => p.CanConvert);
                Check("Real pad found", pad != null, pad == null ? engine.Error : pad.Name);
                if (pad != null)
                {
                    Thread.Sleep(2000);
                    IntPtr real = Sdl.SDL_OpenGamepad(pad.Id);
                    Sample("BEFORE", engine, pad.Id, real, IntPtr.Zero);
                    engine.Calibrate(pad.Id);
                    Thread.Sleep(3000);
                    PadInfo now = engine.Snapshot.FirstOrDefault(p => p.Id == pad.Id);
                    bool done = now != null && now.Calibrated;
                    Check("Calibration accepted", done, now == null ? "pad missing" : now.Note);
                    if (done)
                        foreach (PadMode mode in new PadMode[] { PadMode.Ps4, PadMode.Xbox })
                        {
                            HashSet<uint> before = new HashSet<uint>(Sdl.Gamepads());
                            engine.SetMode(pad.Id, mode);
                            uint id = 0;
                            for (int t = 0; t < 80 && id == 0; t++)
                            {
                                Thread.Sleep(100);
                                id = Sdl.Gamepads().FirstOrDefault(i => !before.Contains(i));
                            }
                            Check(mode + ": virtual pad appeared", id != 0, "");
                            if (id == 0) continue;
                            IntPtr converted = Sdl.SDL_OpenGamepad(id);
                            Thread.Sleep(2000);
                            int worst = 0;
                            for (int i = 0; i < 100; i++)
                            {
                                PadState s = Sdl.Read(converted);
                                worst = new int[] { worst, Math.Abs((int)s.LX), Math.Abs((int)s.LY), Math.Abs((int)s.RX), Math.Abs((int)s.RY) }.Max();
                                Thread.Sleep(20);
                            }
                            Sample(mode.ToString(), engine, pad.Id, real, converted);
                            Check(mode + ": sticks rest at the centre", worst <= 300, "largest value in 2 s: " + worst);
                            Check(mode + ": virtual pad is not a source", engine.Snapshot.All(p => p.Id != id), "");
                            Sdl.SDL_CloseGamepad(converted);
                            engine.SetMode(pad.Id, PadMode.Original);
                            Thread.Sleep(2500);
                            Check(mode + ": virtual pad removed", !Sdl.Gamepads().Contains(id), "");
                        }
                    Sample("AFTER", engine, pad.Id, real, IntPtr.Zero);
                    Sdl.SDL_CloseGamepad(real);
                }
            }
            catch (Exception e) { Check("Unexpected error", false, e.ToString()); }
            engine.Dispose();
            Log.AppendLine("FAILED: " + failed);
            File.WriteAllText(output, Log.ToString(), Encoding.UTF8);
            return failed == 0 ? 0 : 1;
        }

        // Read-only report about connected pads: no conversion and no HidHide changes.
        public static int Probe(string output)
        {
            try
            {
                Sdl.Start();
                Until(delegate { return false; }, 3000);
                uint[] ids = Sdl.Gamepads();
                Log.AppendLine("Gamepads: " + ids.Length);
                foreach (uint id in ids)
                {
                    string path = Sdl.PathOf(id);
                    bool isVirtual;
                    List<string> chain = DeviceTree.Chain(DeviceTree.InstanceId(path), out isVirtual);
                    Log.AppendLine();
                    Log.AppendLine("#" + id + " " + Sdl.NameOf(id) + " | type " + Sdl.SDL_GetRealGamepadTypeForID(id)
                        + " | " + Sdl.SDL_GetGamepadVendorForID(id).ToString("X4") + ":" + Sdl.SDL_GetGamepadProductForID(id).ToString("X4"));
                    Log.AppendLine("  path: " + path);
                    Log.AppendLine("  virtual: " + isVirtual + " | can convert: " + (chain != null && !isVirtual));
                    if (chain != null) Log.AppendLine("  chain: " + string.Join(" <- ", chain.Take(4).ToArray()));
                    IntPtr pad = Sdl.SDL_OpenGamepad(id);
                    if (pad == IntPtr.Zero) { Log.AppendLine("  could not open"); continue; }
                    for (int i = 0; i < 4; i++)
                    {
                        Until(delegate { return false; }, 1000);
                        int percent;
                        int power = Sdl.SDL_GetGamepadPowerInfo(pad, out percent);
                        PadState s = Sdl.Read(pad);
                        Log.AppendLine("  battery: state " + power + ", percent " + percent + " | connection "
                            + Sdl.SDL_GetGamepadConnectionState(pad) + " | buttons 0x" + s.Buttons.ToString("X")
                            + " | sticks " + s.LX + "," + s.LY + " " + s.RX + "," + s.RY + " | triggers " + s.LT + "," + s.RT);
                    }
                    Sdl.SDL_CloseGamepad(pad);
                }
                Sdl.SDL_Quit();
            }
            catch (Exception e) { Log.AppendLine("ERROR " + e); failed++; }
            File.WriteAllText(output, Log.ToString(), Encoding.UTF8);
            return failed == 0 ? 0 : 1;
        }

        // Read-only: no virtual pads and no HidHide changes, only battery readings.
        public static int Battery(string output)
        {
            Engine engine = new Engine();
            try
            {
                engine.Start();
                Thread.Sleep(7000);
                foreach (PadInfo p in engine.Snapshot)
                    Log.AppendLine("#" + p.Id + " " + p.Name + " | type " + p.Type + " | battery " + p.Battery + " power " + p.Power + " | " + PadCard.BatteryText(p) + " | direct rumble " + p.DirectRumble);
                if (engine.Error.Length > 0) Log.AppendLine("ERROR " + engine.Error);
            }
            catch (Exception e) { Log.AppendLine("ERROR " + e); failed++; }
            engine.Dispose();
            File.WriteAllText(output, Log.ToString(), Encoding.UTF8);
            return failed == 0 ? 0 : 1;
        }

        public static int Units(string output)
        {
            try { Mapping(); }
            catch (Exception e) { Check("Unexpected error", false, e.ToString()); }
            Log.AppendLine("FAILED: " + failed);
            File.WriteAllText(output, Log.ToString(), Encoding.UTF8);
            return failed == 0 ? 0 : 1;
        }

        public static int Run(string output)
        {
            try { Mapping(); Devices(); }
            catch (Exception e) { Check("Unexpected error", false, e.ToString()); }
            Log.AppendLine("FAILED: " + failed);
            File.WriteAllText(output, Log.ToString(), Encoding.UTF8);
            return failed == 0 ? 0 : 1;
        }
    }

    internal static class Program
    {
        // SDL3.dll next to the exe, 64-bit and loadable.
        public static bool SdlPresent()
        {
            try { Sdl.SDL_GetVersion(); return true; }
            catch (DllNotFoundException) { return false; }
            catch (BadImageFormatException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
        }

        public static string ErrorLog = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"PadSwitch\error.log");

        private static void Report(Exception e)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ErrorLog));
                File.AppendAllText(ErrorLog, DateTime.Now.ToString("s") + "  " + e + Environment.NewLine + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception) { }
            try
            {
                MessageBox.Show(L.T("حدث خطأ غير متوقع، وتابع PadSwitch العمل. إذا تكرر، أرسل الملف error.log من صفحة Issues في GitHub:\n",
                        "Something unexpected went wrong; PadSwitch kept running. If it happens again, send error.log on the GitHub Issues page:\n") + ErrorLog,
                    "PadSwitch", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1,
                    L.English ? (MessageBoxOptions)0 : MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
            }
            catch (Exception) { }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            // The watchdog runs beside the app and must not take the single-instance lock.
            int watched;
            if (args.Length == 2 && args[0] == "--watchdog" && int.TryParse(args[1], out watched)) return HidHide.Watchdog(watched);
            // Crash tests: the parent must not hold the single-instance lock, or the watchdog would stand back.
            if (args.Length == 2 && args[0] == "--crash-child") return EngineTest.CrashChild(args[1]);
            if (args.Length == 2 && args[0] == "--crash-test") return EngineTest.Crash(args[1]);
            L.English = SettingsStore.LoadEnglish();
            Theme.Apply(SettingsStore.LoadValue("theme") != "light");
            // Logic checks only (no devices, no HidHide), so they may run beside an open PadSwitch.
            if (args.Length == 2 && args[0] == "--unittest") return SelfTest.Units(args[1]);
            // Pictures of the window only: no engine, so they may run beside an open PadSwitch.
            if (args.Length == 3 && args[0].StartsWith("--preview"))
            {
                L.English = args[2].StartsWith("en");
                Theme.Apply(!args[2].Contains("light"));
                HidHide.TestMissing = args[2].Contains("nohid");
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (args[0] == "--preview") MainForm.Preview(args[1]);
                else if (args[0] == "--preview-options") PadOptionsDialog.Preview(args[1]);
                else RemapDialog.Preview(args[1]);
                return 0;
            }
            bool first;
            using (Mutex mutex = new Mutex(true, "PadSwitch.SingleInstance", out first))
            {
                if (!first)
                {
                    if (args.Length == 0) MessageBox.Show(L.T("PadSwitch مفتوح بالفعل.", "PadSwitch is already open."), "PadSwitch");
                    return 2;
                }
                if (args.Length == 2 && args[0] == "--selftest") return SelfTest.Run(args[1]);
                if (args.Length == 2 && args[0] == "--probe") return SelfTest.Probe(args[1]);
                if (args.Length == 2 && args[0] == "--battery") return SelfTest.Battery(args[1]);
                if (args.Length == 2 && args[0] == "--engine-test") return EngineTest.Run(args[1]);
                if (args.Length == 2 && args[0] == "--live") return SelfTest.Live(args[1]);
                if (args.Length == 2 && args[0] == "--live-calibration") return SelfTest.LiveCalibration(args[1]);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (args.Length == 2 && args[0] == "--preview") { MainForm.Preview(args[1]); return 0; }
                if (args.Length == 2 && args[0] == "--window-test") return EngineTest.Window(args[1]);
                if (args.Length == 2 && args[0] == "--preview-remap") { RemapDialog.Preview(args[1]); return 0; }
                Startup.Refresh(Application.ExecutablePath);
                if (!SdlPresent())
                {
                    MessageBox.Show(Engine.SdlMissing, "PadSwitch", MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1,
                        L.English ? (MessageBoxOptions)0 : MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
                    return 3;
                }
                // Anything unexpected: a clear message and a log, not a crash dialog in English.
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Report(e.Exception); };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Report(e.ExceptionObject as Exception); };
                HidHide.Guard = true;
                MainForm main = new MainForm();
                // Started by Windows at sign-in: stay out of the way on the taskbar.
                if (args.Length == 1 && args[0] == Startup.Argument) main.WindowState = FormWindowState.Minimized;
                Application.Run(main);
                return 0;
            }
        }
    }
}
