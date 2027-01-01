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
[assembly: AssemblyVersion("1.6.0.0")]

namespace PadSwitch
{
    internal static class Theme
    {
        public static readonly Color Green = Color.FromArgb(46, 160, 92), Blue = Color.FromArgb(45, 105, 220);
        public static Color Back, Card, Header, Button, Text, Muted, Amber, Red, Active, ActiveText, Selected,
            PicBody, PicEdge, PicPart, PicInk, PicLit;
        public static bool Dark { get; private set; }

        static Theme() { Apply(true); }

        // Dark is the default; the sun / moon buttons switch it.
        public static void Apply(bool dark)
        {
            Dark = dark;
            if (dark)
            {
                Back = Color.FromArgb(22, 24, 30); Card = Color.FromArgb(36, 39, 48); Header = Color.FromArgb(30, 33, 41);
                Button = Color.FromArgb(54, 58, 70);
                Text = Color.FromArgb(240, 242, 246); Muted = Color.FromArgb(160, 167, 182);
                Amber = Color.FromArgb(235, 170, 60); Red = Color.FromArgb(235, 90, 90);
                Active = Color.FromArgb(26, 72, 47); ActiveText = Color.FromArgb(120, 235, 160); Selected = Color.FromArgb(110, 116, 130);
                PicBody = Color.FromArgb(70, 75, 90); PicEdge = Color.FromArgb(108, 115, 134);
                PicPart = Color.FromArgb(44, 47, 58); PicInk = Color.FromArgb(200, 205, 215); PicLit = Color.FromArgb(70, 220, 120);
            }
            else
            {
                Back = Color.FromArgb(238, 240, 245); Card = Color.White; Header = Color.FromArgb(250, 251, 253);
                Button = Color.FromArgb(226, 230, 238);
                Text = Color.FromArgb(28, 31, 38); Muted = Color.FromArgb(96, 103, 118);
                Amber = Color.FromArgb(185, 115, 10); Red = Color.FromArgb(200, 45, 45);
                Active = Color.FromArgb(214, 242, 224); ActiveText = Color.FromArgb(20, 125, 65); Selected = Color.FromArgb(140, 147, 162);
                PicBody = Color.FromArgb(214, 218, 228); PicEdge = Color.FromArgb(140, 147, 162);
                PicPart = Color.FromArgb(244, 245, 248); PicInk = Color.FromArgb(70, 76, 90); PicLit = Color.FromArgb(30, 175, 85);
            }
        }

        // Lighter (amount > 0) or darker (amount < 0).
        public static Color Shade(Color c, float amount)
        {
            int t = amount > 0 ? 255 : 0;
            float a = Math.Abs(amount);
            return Color.FromArgb(c.A, (int)(c.R + (t - c.R) * a), (int)(c.G + (t - c.G) * a), (int)(c.B + (t - c.B) * a));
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
            Button b = new RoundButton();
            b.Text = text;
            b.Size = new Size(width, 38);
            b.BackColor = Button;
            b.ForeColor = Text;
            b.Margin = new Padding(4);
            return b;
        }

        // A disabled check box draws its text in the system's dark grey, unreadable on the dark
        // theme; a locked one keeps a readable muted colour and just ignores clicks.
        public static void Lock(CheckBox c, bool locked)
        {
            c.AutoCheck = !locked;
            c.ForeColor = locked ? Muted : Text;
            c.Cursor = locked ? Cursors.No : Cursors.Default;
            c.TabStop = !locked;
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
            l.BackColor = Color.Transparent;
            return l;
        }

        public static System.Drawing.Drawing2D.GraphicsPath Rounded(RectangleF r, float radius)
        {
            System.Drawing.Drawing2D.GraphicsPath p = new System.Drawing.Drawing2D.GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // A flat button with rounded corners and a hover shade.
    internal sealed class RoundButton : Button
    {
        private bool hover, down;

        public RoundButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            if (Parent != null)
            {
                System.Drawing.Drawing2D.GraphicsState st = g.Save();
                g.TranslateTransform(-Left, -Top);
                using (PaintEventArgs pe = new PaintEventArgs(g, new Rectangle(Left, Top, Width, Height))) InvokePaintBackground(Parent, pe);
                g.Restore(st);
            }
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Color fill = !Enabled ? BackColor : down ? Theme.Shade(BackColor, Theme.Dark ? 0.18f : -0.14f)
                : hover ? Theme.Shade(BackColor, Theme.Dark ? 0.10f : -0.07f) : BackColor;
            using (System.Drawing.Drawing2D.GraphicsPath path = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 8))
            using (SolidBrush b = new SolidBrush(fill))
                g.FillPath(b, path);
            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            if (RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(4, 0, Width - 8, Height), Enabled ? ForeColor : Theme.Muted, flags);
            if (Focused && ShowFocusCues)
                using (Pen p = new Pen(Theme.Shade(BackColor, Theme.Dark ? 0.35f : -0.3f), 1.5f))
                using (System.Drawing.Drawing2D.GraphicsPath path = Theme.Rounded(new RectangleF(1.5f, 1.5f, Width - 3f, Height - 3f), 7))
                    g.DrawPath(p, path);
        }
    }

    // One line of text that ends with "…" when it does not fit.
    internal sealed class LineLabel : Label
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            TextFormatFlags f = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.Bottom | TextFormatFlags.NoPrefix;
            if (RightToLeft == RightToLeft.Yes) f |= TextFormatFlags.Right | TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, 0, Width, Height - 2), ForeColor, f);
        }
    }

    // A small battery drawing with the level, and the text beside it.
    internal sealed class BatteryGauge : Control
    {
        private int level = -1;
        private Color tint;
        private string label = "";

        public BatteryGauge()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Font = new Font("Segoe UI Semibold", 10.5f);
        }

        public string Label_ { get { return label; } }

        public void Set(int percent, string text, Color color)
        {
            if (percent == level && text == label && color == tint) return;
            level = percent; label = text; tint = color;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            bool rtl = RightToLeft == RightToLeft.Yes;
            float w = 30, h = 15, y = (Height - h) / 2f;
            float x = rtl ? Width - w - 6 : 2;
            RectangleF shell = new RectangleF(x, y, w, h);
            using (Pen p = new Pen(level >= 0 ? tint : Theme.Muted, 1.6f))
            using (System.Drawing.Drawing2D.GraphicsPath path = Theme.Rounded(shell, 3.5f))
                g.DrawPath(p, path);
            using (SolidBrush cap = new SolidBrush(level >= 0 ? tint : Theme.Muted))
                g.FillRectangle(cap, rtl ? x - 3 : x + w, y + h / 2 - 3, 3, 6);
            if (level >= 0)
            {
                float fillW = Math.Max(2, (w - 5) * Math.Min(100, level) / 100f);
                RectangleF bar = new RectangleF(rtl ? x + w - 2.5f - fillW : x + 2.5f, y + 2.5f, fillW, h - 5);
                using (SolidBrush b = new SolidBrush(tint))
                using (System.Drawing.Drawing2D.GraphicsPath path = Theme.Rounded(bar, 1.5f))
                    g.FillPath(b, path);
            }
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            if (rtl) flags |= TextFormatFlags.RightToLeft | TextFormatFlags.Right;
            Rectangle text = rtl ? new Rectangle(0, 0, (int)x - 8, Height) : new Rectangle((int)(x + w + 10), 0, Width - (int)(x + w + 10), Height);
            TextRenderer.DrawText(g, label, Font, text, level >= 0 ? tint : Theme.Muted, flags);
        }
    }

    internal sealed class PadCard : TableLayoutPanel
    {
        private readonly Label title = new LineLabel(), detail = Theme.MakeLabel(9.5f, Theme.Muted);
        private readonly BatteryGauge battery = new BatteryGauge();
        private readonly Button[] choices = new Button[3];
        private readonly Button calibrate = Theme.MakeButton(L.T("معايرة", "Calibrate"), 128);
        private readonly Button remap = Theme.MakeButton(L.T("الأزرار", "Buttons"), 84);
        private readonly PadPicture picture = new PadPicture();
        private readonly Button settings = Theme.MakeButton(L.T("إعدادات", "Settings"), 84);
        private PadOptions currentOptions;
        private bool hasLight, hasMotion, playStation;
        private bool calibrated;
        private Remap currentRemap;
        private string padName = "";
        private PadShape shape;
        private int lightColor = PadOptions.DefaultColor;
        private Color accent = Color.Empty;

        // Lights the card green while any button on the pad is held, and a moment after,
        // so a quick press is easy to spot.
        private long activeUntil;
        private bool active;

        public PadShape Shape { get { return shape; } }
        public bool Paused;

        public void SetLive(PadState s)
        {
            picture.SetPad(shape, s, lightColor);
            SetActive((s.Buttons != 0) || s.LT > 9830 || s.RT > 9830);
        }

        public void SetActive(bool held)
        {
            long now = Environment.TickCount;
            if (held) activeUntil = now + 400;
            bool on = held || now < activeUntil;
            if (on == active) return;
            active = on;
            title.ForeColor = on ? Theme.ActiveText : Theme.Text;
            Invalidate(true);
        }

        public PadCard(Engine engine, uint id)
        {
            RightToLeft = L.English ? RightToLeft.No : RightToLeft.Yes;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            BackColor = Theme.Back;
            Size = new Size(1240, 104);
            Margin = new Padding(6, 5, 6, 5);
            Padding = new Padding(14, 8, 12, 8);
            ColumnCount = 4;
            RowCount = 2;
            ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 156));
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 664));
            RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); // one line: a long name ends with "…"
            RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            title.Font = new Font("Segoe UI Semibold", 12f);
            title.Dock = DockStyle.Fill;
            title.BackColor = Color.Transparent;
            title.ForeColor = Theme.Text;
            detail.TextAlign = ContentAlignment.TopLeft;
            detail.Padding = new Padding(0, 4, 0, 0);
            picture.Dock = DockStyle.Fill;
            Controls.Add(picture, 0, 0);
            SetRowSpan(picture, 2);
            Controls.Add(title, 1, 0);
            Controls.Add(detail, 1, 1);
            battery.Dock = DockStyle.Fill;
            Controls.Add(battery, 2, 0);
            SetRowSpan(battery, 2);
            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.WrapContents = false;
            buttons.BackColor = Color.Transparent;
            buttons.Padding = new Padding(0, 16, 0, 0);
            string[] names = { L.T("الأصلية", "Original"), "Xbox", "PS4" };
            for (int i = 0; i < 3; i++)
            {
                PadMode mode = (PadMode)i;
                choices[i] = Theme.MakeButton(names[i], 78);
                choices[i].Margin = new Padding(i == 0 ? 4 : 1, 4, i == 2 ? 10 : 1, 4);
                choices[i].Click += delegate { engine.SetMode(id, mode); };
                buttons.Controls.Add(choices[i]);
            }
            Button find = Theme.MakeButton(L.T("اهتزاز", "Rumble"), 74);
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
                using (PadOptionsDialog d = new PadOptionsDialog(engine, id, padName, currentOptions, hasLight, playStation, hasMotion))
                    if (d.ShowDialog(FindForm()) == DialogResult.OK) engine.SetOptions(id, d.Result);
            };
            buttons.Controls.Add(settings);
            Controls.Add(buttons, 3, 0);
            SetRowSpan(buttons, 2);
        }

        // Rounded card, and a coloured edge on the reading side for the chosen type.
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Back);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (System.Drawing.Drawing2D.GraphicsPath path = Theme.Rounded(r, 12))
            using (SolidBrush b = new SolidBrush(active ? Theme.Active : Theme.Card))
            {
                g.FillPath(b, path);
                if (accent != Color.Empty)
                {
                    GraphicsState_ saved = new GraphicsState_(g);
                    g.SetClip(path);
                    using (SolidBrush a = new SolidBrush(accent))
                        g.FillRectangle(a, RightToLeft == RightToLeft.Yes ? Width - 5 : 0, 0, 5, Height);
                    saved.Restore();
                }
            }
        }

        private sealed class GraphicsState_
        {
            private readonly Graphics g;
            private readonly System.Drawing.Drawing2D.GraphicsState s;
            public GraphicsState_(Graphics g) { this.g = g; s = g.Save(); }
            public void Restore() { g.Restore(s); }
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
            string known = KnownPads.NameOf(p.Vendor, p.Product);
            string type = known ?? (p.Type >= 0 && p.Type < types.Length ? types[p.Type] : L.T("يد", "Pad"));
            title.Text = number + (L.English ? ".  " : ".‏  ") + p.Name; // RLM keeps the number on the right in Arabic
            string state = !p.CanConvert ? L.T("لا يمكن تحويلها", "Cannot be converted")
                : p.Converted ? L.T("تظهر أيضًا كيد ", "Also shows as ") + (p.Mode == PadMode.Xbox ? "Xbox" : "PS4")
                : p.Mode != PadMode.Original ? L.T("من هذا النوع أصلًا", "Already this type") : L.T("دون تحويل", "Not converted");
            string what = p.Calibrated && p.Remap != null ? L.T("مصحَّحة ومعيَّنة", "Calibrated and remapped") : p.Calibrated ? L.T("مصحَّحة", "Calibrated") : L.T("أزرارها معيَّنة", "Buttons remapped");
            if (p.Calibrated || p.Remap != null)
                state = p.Converted ? what + L.T(" كيد ", " as ") + (p.Mode == PadMode.Xbox ? "Xbox" : "PS4") : what + L.T("، اختر Xbox أو PS4", ", pick Xbox or PS4");
            if (p.Converted && p.Mode == PadMode.Ps4 && p.HasMotion && (p.Options == null || p.Options.Motion))
                state += L.T(" · الحركة (Gyro) تعمل", " · motion (gyro) on");
            currentRemap = p.Remap;
            currentOptions = p.Options;
            hasLight = p.HasLight;
            hasMotion = p.HasMotion;
            bool changed = p.Options != null && !p.Options.IsDefault;
            Theme.Fill(settings, changed ? Theme.Blue : Theme.Button);
            shape = KnownPads.ShapeOf(p.Vendor, p.Product, p.Type, p.Name);
            playStation = p.Type == 4 || p.Type == 5 || p.Type == 6;
            lightColor = p.Options != null && p.Options.Light >= 0 ? (p.Options.Light == 0 ? 0x303030 : p.Options.Color) : PadOptions.DefaultColor;
            padName = p.Name;
            remap.Enabled = p.CanConvert;
            Theme.Fill(remap, p.Remap != null ? Theme.Blue : Theme.Button);
            if (Paused && p.Mode != PadMode.Original) state = L.T("متوقف مؤقتًا، اختيارك محفوظ: ", "Paused, your choice is kept: ") + (p.Mode == PadMode.Xbox ? "Xbox" : "PS4");
            detail.Text = type + "  ·  " + (p.Note.Length > 0 ? p.Note : state);
            detail.ForeColor = p.Note.Length > 0 ? Theme.Amber : Theme.Muted;
            calibrated = p.Calibrated;
            calibrate.Text = p.Calibrated ? L.T("إلغاء المعايرة", "Clear calibration") : L.T("معايرة", "Calibrate");
            calibrate.Enabled = p.CanConvert;
            battery.Set(p.Battery, BatteryText(p), p.Battery < 0 ? Theme.Muted : p.Battery <= 20 ? Theme.Red : p.Battery <= 45 ? Theme.Amber : Theme.Green);
            for (int i = 0; i < 3; i++)
            {
                bool on = (int)p.Mode == i;
                Theme.Fill(choices[i], !on ? Theme.Button : i == 1 ? Theme.Green : i == 2 ? Theme.Blue : Theme.Selected);
                choices[i].Enabled = i == 0 || p.CanConvert;
            }
            Color edge = p.Mode == PadMode.Xbox ? Theme.Green : p.Mode == PadMode.Ps4 ? Theme.Blue : Color.Empty;
            if (edge != accent) { accent = edge; Invalidate(); }
            // Disabled buttons fade into the card so they do not look clickable.
            foreach (Button b in new[] { choices[1], choices[2], calibrate, remap })
                if (!b.Enabled) b.BackColor = Theme.Card;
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
        private CheckBox hideBox;
        private CheckBox autostart;
        private Button profileButton;
        private List<PadProfile> profiles = ProfileStore.Load();
        private string shownProfile;
        private Button pauseButton;
        private bool shownPaused;
        private List<ProfileShortcut> shortcuts = ShortcutStore.Load();
        private string shortcutProblem = "";
        private readonly Dictionary<int, string> hotkeys = new Dictionary<int, string>();

        public MainForm()
        {
            Text = "PadSwitch";
            new System.Threading.Thread(delegate ()
            {
                try { DriverCheck.Run(HidHide.Cli); engine.ReportSoon(); } catch (Exception) { }
            }) { IsBackground = true }.Start();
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
            engine.ComboPressed += delegate(uint combo)
            {
                ProfileShortcut sc = shortcuts.FirstOrDefault(x => x.Combo == combo);
                if (sc != null && IsHandleCreated) BeginInvoke((Action)delegate { UseProfileById(sc.Id); });
            };
            engine.SetCombos(shortcuts.Select(x => x.Combo));
            HandleCreated += delegate { RegisterShortcuts(); };
            FormClosing += delegate { UnregisterShortcuts(); };
            timer.Interval = 50;
            timer.Tick += delegate { RefreshPads(); };
            Shown += delegate { StartEngine(); RefreshPads(); };
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape && picking != null) { FinishPicking(); e.Handled = true; } };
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
            top.Height = 62;
            top.AutoSize = true; // wraps to a second row when the window is narrow
            top.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            top.MinimumSize = new Size(0, 62);
            top.Padding = new Padding(12, 8, 12, 6);
            top.BackColor = Theme.Header;
            PictureBox logo = new PictureBox();
            logo.Size = new Size(30, 30);
            logo.Margin = new Padding(2, 8, 6, 4);
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            try { logo.Image = new Icon(Icon, 32, 32).ToBitmap(); } catch (Exception) { }
            top.Controls.Add(logo);
            Label name = new Label();
            name.Text = "PadSwitch";
            name.AutoSize = true;
            name.Font = new Font("Segoe UI Semibold", 14f);
            name.ForeColor = Theme.Text;
            name.Margin = new Padding(0, 9, 18, 4);
            top.Controls.Add(name);
            profileButton = Theme.MakeButton("", 270);
            profileButton.Margin = new Padding(4, 6, 8, 4);
            Theme.Fill(profileButton, Theme.Blue);
            profileButton.Click += delegate { ShowProfileMenu(); };
            top.Controls.Add(profileButton);
            shownProfile = null;
            pauseButton = Theme.MakeButton("", 128);
            pauseButton.Margin = new Padding(0, 6, 10, 4);
            pauseButton.Click += delegate { engine.SetPaused(!engine.Paused); ShowPaused(!engine.Paused, true); };
            top.Controls.Add(pauseButton);
            ShowPaused(engine.Paused, true);
            bool hidHide = HidHide.Installed;
            CheckBox hide = new CheckBox();
            hide.Text = L.T("إخفاء الأيدي الأصلية المحوَّلة عن الألعاب", "Hide converted original pads from games")
                + (hidHide ? "" : L.T(" (يتطلب HidHide)", " (needs HidHide)"));
            hide.AutoSize = true;
            hide.Margin = new Padding(12, 12, 4, 4);
            hide.Checked = hideOn && hidHide;
            hideBox = hide;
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
            autostart = new CheckBox();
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

            status.BackColor = Theme.Header;
            status.Click += delegate { if (picking != null) FinishPicking(); };
            Panel line = new Panel();
            line.Dock = DockStyle.Top;
            line.Height = 1;
            line.BackColor = Theme.Dark ? Color.FromArgb(48, 52, 63) : Color.FromArgb(220, 224, 232);
            Controls.Add(list);
            Controls.Add(empty);
            Controls.Add(line);
            Controls.Add(top);
            Controls.Add(status);
            ResumeLayout(true);
        }

        // ---------------------------------------------------------------- player order
        // Players press A one after the other; the virtual pads are then plugged in that order.
        private List<string> picking;                 // keys picked so far, null when not picking
        private readonly HashSet<uint> aDown = new HashSet<uint>();

        private void StartPicking()
        {
            if (engine.Paused) { engine.SetPaused(false); ShowPaused(false, true); }
            picking = new List<string>();
            aDown.Clear();
            foreach (PadInfo p in engine.Snapshot) if ((engine.LiveInputs(p.Id) & 1) != 0) aDown.Add(p.Id); // already held: wait for a new press
        }

        private void PickPlayers(List<PadInfo> pads)
        {
            foreach (PadInfo p in pads)
            {
                bool down = (engine.LiveInputs(p.Id) & 1) != 0; // bit 0: A / cross
                if (!down) { aDown.Remove(p.Id); continue; }
                if (aDown.Contains(p.Id)) continue;
                aDown.Add(p.Id);
                if (picking.Contains(p.Key, StringComparer.OrdinalIgnoreCase)) continue;
                picking.Add(p.Key);
                engine.Identify(p.Id); // a buzz: this pad is now player N
            }
            if (picking.Count >= pads.Count && pads.Count > 0) FinishPicking();
        }

        private void FinishPicking()
        {
            if (picking == null) return;
            List<string> keys = picking;
            picking = null;
            if (keys.Count > 0) engine.SetOrder(keys);
        }

        // ---------------------------------------------------------------- tray
        // Closing the window keeps PadSwitch in the tray (conversion needs it running);
        // Exit in the tray menu really closes it. Only the real app does this, not the tests.
        public bool UseTray;
        public bool StartHidden;
        private NotifyIcon tray;
        private bool exiting;

        public void SetUpTrayIfWanted() { if (UseTray) SetUpTray(); }

        private void SetUpTray()
        {
            tray = new NotifyIcon();
            tray.Icon = Icon;
            tray.Text = "PadSwitch";
            tray.Visible = true;
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowFromTray(); };
            tray.ContextMenuStrip = new ContextMenuStrip();
            tray.ContextMenuStrip.Opening += delegate { FillTrayMenu(tray.ContextMenuStrip); };
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (exiting || e.CloseReason != CloseReason.UserClosing) return;
                e.Cancel = true;
                Hide();
                if (SettingsStore.LoadValue("trayTip") != "1")
                {
                    tray.ShowBalloonTip(4000, "PadSwitch", L.T("PadSwitch ما زال يعمل هنا ليبقى التحويل شغالًا. للإغلاق: زر أيمن ← خروج.",
                        "PadSwitch keeps running here so your pads stay converted. To close it: right-click, Exit."), ToolTipIcon.Info);
                    try { SettingsStore.SaveValue("trayTip", "1"); } catch (Exception) { }
                }
            };
            FormClosed += delegate { tray.Visible = false; tray.Dispose(); };
        }

        private void FillTrayMenu(ContextMenuStrip menu)
        {
            menu.Items.Clear();
            menu.Renderer = new MenuLook();
            menu.RightToLeft = L.English ? RightToLeft.No : RightToLeft.Yes;
            menu.Font = new Font("Segoe UI", 10f);
            menu.ShowCheckMargin = true;
            menu.ShowImageMargin = false;
            ToolStripMenuItem open = new ToolStripMenuItem(L.T("فتح PadSwitch", "Open PadSwitch"));
            open.Font = new Font(menu.Font, FontStyle.Bold);
            open.Click += delegate { ShowFromTray(); };
            menu.Items.Add(open);
            ToolStripMenuItem pause = new ToolStripMenuItem(engine.Paused ? L.T("تشغيل", "Resume") : L.T("إيقاف مؤقت", "Pause"));
            pause.Click += delegate { engine.SetPaused(!engine.Paused); ShowPaused(!engine.Paused, true); };
            menu.Items.Add(pause);
            ToolStripMenuItem profilesItem = new ToolStripMenuItem(L.T("البروفايل", "Profile"));
            foreach (PadProfile pr in PadProfile.BuiltIns().Concat(profiles))
            {
                PadProfile chosen = pr;
                ToolStripMenuItem item = new ToolStripMenuItem(pr.Name);
                item.Checked = engine.Profile == pr.Id;
                item.Click += delegate { UseProfile(chosen); };
                profilesItem.DropDownItems.Add(item);
            }
            menu.Items.Add(profilesItem);
            ToolStripMenuItem orderItem = new ToolStripMenuItem(L.T("ترتيب اللاعبين…", "Player order…"));
            orderItem.Click += delegate { ShowFromTray(); StartPicking(); };
            menu.Items.Add(orderItem);
            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem exit = new ToolStripMenuItem(L.T("خروج", "Exit"));
            exit.Click += delegate { exiting = true; Close(); };
            menu.Items.Add(exit);
        }

        public void ShowFromTray()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        // Started by Windows at sign-in: the window stays hidden in the tray, the engine runs.
        private bool keptHidden;
        protected override void SetVisibleCore(bool value)
        {
            if (value && StartHidden && !keptHidden)
            {
                keptHidden = true;
                if (!IsHandleCreated) CreateHandle();
                StartEngine();
                value = false;
            }
            base.SetVisibleCore(value);
        }

        private bool engineStarted;
        private void StartEngine()
        {
            if (engineStarted || sample != null) return;
            engineStarted = true;
            engine.Start();
            timer.Start();
        }

        // ---------------------------------------------------------------- remote control (Console Mode)
        // Console Mode runs "PadSwitch.exe --profile *ps4", "--pause", "--resume" or "--show": a running
        // PadSwitch gets it through Remote.Event and does it here. What runs now goes to Remote.StatusFile.
        public void RunRemote(string command)
        {
            if (command == null) return;
            if (command == "show") { ShowFromTray(); return; }
            // player order from another app: players press A in turn, "order-stop" ends it early
            if (command == "order") { StartPicking(); lastRemoteStatus = null; WriteRemoteStatus(); return; }
            if (command == "order-stop") { FinishPicking(); lastRemoteStatus = null; WriteRemoteStatus(); return; }
            if (command.StartsWith("companion ")) { engine.AddCompanion(command.Substring(10).Trim()); return; }
            if (command == "pause" || command == "resume")
            {
                bool on = command == "pause";
                if (engine.Paused != on) { engine.SetPaused(on); ShowPaused(on, true); }
                WriteRemoteStatus();
                return;
            }
            if (command.StartsWith("profile "))
            {
                string id = command.Substring(8).Trim();
                PadProfile pr = PadProfile.BuiltIns().Concat(profiles).FirstOrDefault(p => p.Id == id);
                if (pr == null) return;
                if (engine.Paused) { engine.SetPaused(false); ShowPaused(false, true); }
                UseProfile(pr);
                WriteRemoteStatus();
                return;
            }
            if (command == "hide on" || command == "hide off")
            {
                if (hideBox != null) hideBox.Checked = command == "hide on"; // the box's own handler checks HidHide
                return;
            }
            if (command == "startup on" || command == "startup off")
            {
                bool on = command == "startup on";
                try { Startup.Set(on, Application.ExecutablePath); if (autostart != null) autostart.Checked = on; } catch (Exception) { }
                lastRemoteStatus = null;
                WriteRemoteStatus();
                return;
            }
            // "mode Xbox <pad>", "rumble 50 <pad>", "light 25 <pad>": the pad is its key from the status file
            string[] parts = command.Split(new[] { ' ' }, 3);
            if (parts.Length < 3) return;
            PadInfo pad = engine.Snapshot.FirstOrDefault(x => RemoteKey(x) == parts[2]);
            if (pad == null) return;
            PadMode mode;
            int percent;
            if (parts[0] == "mode" && Enum.TryParse(parts[1], out mode) && Enum.IsDefined(typeof(PadMode), mode))
            {
                if (engine.Paused) { engine.SetPaused(false); ShowPaused(false, true); }
                engine.SetMode(pad.Id, mode);
            }
            else if ((parts[0] == "rumble" || parts[0] == "light") && int.TryParse(parts[1], out percent))
            {
                PadOptions o = pad.Options.Copy();
                if (parts[0] == "rumble") o.Rumble = Math.Max(0, Math.Min(100, percent));
                else o.Light = Math.Max(-1, Math.Min(100, percent));
                engine.SetOptions(pad.Id, o);
            }
        }

        private static string RemoteKey(PadInfo p) { return string.IsNullOrEmpty(p.Key) ? "#" + p.Id : p.Key; }

        private string lastRemoteStatus;
        private void WriteRemoteStatus()
        {
            if (sample != null) return;
            StringBuilder text = new StringBuilder();
            text.Append("exe=" + Application.ExecutablePath + "\nprofile=" + (engine.Profile ?? "") + "\npaused=" + (engine.Paused ? "1" : "0") + "\n");
            text.Append("hide=" + (hideOn && HidHide.Installed ? "1" : "0") + "\nhidhide=" + (HidHide.Installed ? "1" : "0") + "\nstartup=" + (Startup.IsEnabled() ? "1" : "0") + "\n");
            // player order in progress: players picked so far / pads connected
            if (picking != null) text.Append("picking=" + picking.Count + "/" + engine.Snapshot.Count + "\n");
            foreach (string c in engine.Companions) text.Append("companion=" + c + "\n");
            if (engine.Muted) text.Append("muted=1\n");
            // pad=key, type, can convert, rumble, light, has light, battery, name (tabs between)
            foreach (PadInfo p in engine.Snapshot)
                text.Append("pad=" + string.Join("\t", new[] { RemoteKey(p), p.Mode.ToString(), p.CanConvert ? "1" : "0", p.Options.Rumble.ToString(), p.Options.Light.ToString(),
                    p.HasLight ? "1" : "0", PadCard.BatteryText(p), (KnownPads.NameOf(p.Vendor, p.Product) ?? p.Name ?? "").Replace("\t", " ").Replace("\n", " ") }) + "\n");
            string textNow = text.ToString();
            if (textNow == lastRemoteStatus) return;
            lastRemoteStatus = textNow;
            try
            {
                Directory.CreateDirectory(Remote.Dir);
                File.WriteAllText(Remote.StatusFile, textNow, new UTF8Encoding(false));
            }
            catch (Exception) { }
        }

        // ---------------------------------------------------------------- pause
        private void ShowPaused(bool paused, bool force)
        {
            if (pauseButton == null || (!force && paused == shownPaused)) return;
            shownPaused = paused;
            pauseButton.Text = paused ? "▶  " + L.T("تشغيل", "Resume") : "⏸  " + L.T("إيقاف", "Pause");
            Theme.Fill(pauseButton, paused ? Theme.Green : Theme.Button);
        }

        // ---------------------------------------------------------------- shortcuts
        [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private void UnregisterShortcuts()
        {
            if (!IsHandleCreated) return;
            foreach (int id in hotkeys.Keys) UnregisterHotKey(Handle, id);
            hotkeys.Clear();
        }

        // Keyboard shortcuts are system-wide, so they work while a game has the focus.
        private void RegisterShortcuts()
        {
            UnregisterShortcuts();
            shortcutProblem = "";
            if (!IsHandleCreated) return;
            int next = 1;
            foreach (ProfileShortcut sc in shortcuts.Where(x => x.Key != Keys.None))
            {
                uint mods = 0x4000; // no repeat while held
                if ((sc.Key & Keys.Alt) != 0) mods |= 1;
                if ((sc.Key & Keys.Control) != 0) mods |= 2;
                if ((sc.Key & Keys.Shift) != 0) mods |= 4;
                if (RegisterHotKey(Handle, next, mods, (uint)(sc.Key & Keys.KeyCode))) hotkeys[next++] = sc.Id;
                else shortcutProblem = L.T("الاختصار ", "The shortcut ") + ProfileShortcut.KeyText(sc.Key)
                    + L.T(" مستخدم في برنامج آخر؛ اختر غيره.", " is taken by another program; pick another.");
            }
            engine.SetCombos(shortcuts.Select(x => x.Combo));
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312) // WM_HOTKEY
            {
                string id;
                if (hotkeys.TryGetValue(m.WParam.ToInt32(), out id))
                {
                    if (UseProfileById(id)) System.Media.SystemSounds.Asterisk.Play();
                    else System.Media.SystemSounds.Hand.Play();
                }
                return;
            }
            base.WndProc(ref m);
        }

        // First press turns the profile on; pressing it again while it is on goes back to the
        // setup from before (hiding included). Returns true when it turned the profile on.
        private bool? hideBeforeShortcut;

        private bool UseProfileById(string id)
        {
            PadProfile pr = PadProfile.BuiltIns().Concat(profiles).FirstOrDefault(x => x.Id == id);
            if (pr == null) return false;
            if (engine.Paused) { engine.SetPaused(false); ShowPaused(false, true); }
            else if (engine.Profile == id)
            {
                engine.RevertProfile();
                if (hideBeforeShortcut.HasValue && hideBox.Checked != hideBeforeShortcut.Value) hideBox.Checked = hideBeforeShortcut.Value;
                hideBeforeShortcut = null;
                shownProfile = null;
                return false;
            }
            if (!hideBeforeShortcut.HasValue) hideBeforeShortcut = hideOn;
            UseProfile(pr, true);
            return true;
        }

        private string ShortcutText(string id)
        {
            ProfileShortcut sc = shortcuts.FirstOrDefault(x => x.Id == id);
            if (sc == null) return "";
            List<string> parts = new List<string>();
            if (sc.Key != Keys.None) parts.Add(ProfileShortcut.KeyText(sc.Key));
            if (sc.Combo != 0) parts.Add(ProfileShortcut.ComboText(sc.Combo));
            return string.Join("  |  ", parts.ToArray());
        }

        private void EditShortcuts()
        {
            using (ShortcutsDialog d = new ShortcutsDialog(engine, profiles, shortcuts))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                shortcuts = d.Result;
                try { ShortcutStore.Save(shortcuts); }
                catch (Exception e) { shortcutProblem = L.T("تعذر حفظ الاختصارات: ", "Could not save the shortcuts: ") + e.Message; }
                RegisterShortcuts();
            }
        }

        // ---------------------------------------------------------------- profiles
        private string ProfileTitle(string id)
        {
            if (string.IsNullOrEmpty(id)) return L.T("مخصص", "Custom");
            if (id.StartsWith("*")) return PadProfile.Title(id);
            PadProfile mine = profiles.FirstOrDefault(x => x.Id == id);
            return mine != null ? mine.Name : L.T("مخصص", "Custom");
        }

        private void ShowProfile(string id)
        {
            if (id == shownProfile || profileButton == null) return;
            shownProfile = id;
            profileButton.Text = L.T("البروفايل: ", "Profile: ") + ProfileTitle(id) + "  ▾";
        }

        private void UseProfile(PadProfile pr) { hideBeforeShortcut = null; UseProfile(pr, false); }

        private void UseProfile(PadProfile pr, bool fromShortcut)
        {
            if (pr.Hide && !hideOn)
            {
                if (HidHide.Installed) hideBox.Checked = true; // turns hiding on
                else if (AskDownload()) OpenDownloadPage();
            }
            engine.ApplyProfile(pr, fromShortcut);
            ShowProfile(pr.Id);
        }

        private void ShowProfileMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new MenuLook();
            menu.RightToLeft = RightToLeft;
            menu.Font = new Font("Segoe UI", 10.5f);
            menu.ShowCheckMargin = true;
            menu.ShowImageMargin = false;
            string current = engine.Profile;
            Action<string> heading = text =>
            {
                ToolStripLabel h = new ToolStripLabel(text);
                h.Font = new Font("Segoe UI Semibold", 9f);
                h.ForeColor = Theme.Muted;
                h.Margin = new Padding(8, 6, 8, 2);
                menu.Items.Add(h);
            };
            heading(L.T("بروفايلات جاهزة", "Ready-made profiles"));
            foreach (PadProfile pr in PadProfile.BuiltIns())
            {
                PadProfile chosen = pr;
                ToolStripMenuItem item = new ToolStripMenuItem(pr.Name);
                item.Checked = current == pr.Id;
                item.ShortcutKeyDisplayString = ShortcutText(pr.Id);
                item.Click += delegate { UseProfile(chosen); };
                if (pr.Id == PadProfile.BrawlhallaId)
                    item.ToolTipText = L.T("كل يد تصبح PS4 بمعرّف خاص بها وتُخفى الأصلية، فتعمل حتى 8 أيادٍ في Brawlhalla.",
                        "Every pad becomes a PS4 pad with its own id and the originals are hidden, so up to 8 pads work in Brawlhalla.");
                menu.Items.Add(item);
            }
            menu.Items.Add(new ToolStripSeparator());
            heading(L.T("بروفايلاتك", "Your profiles"));
            if (profiles.Count == 0)
            {
                ToolStripMenuItem none = new ToolStripMenuItem(L.T("لا يوجد بعد", "None yet"));
                none.Enabled = false;
                menu.Items.Add(none);
            }
            foreach (PadProfile pr in profiles)
            {
                PadProfile chosen = pr;
                ToolStripMenuItem item = new ToolStripMenuItem(pr.Name);
                item.Checked = current == pr.Id;
                item.ShortcutKeyDisplayString = ShortcutText(pr.Id);
                item.Click += delegate { UseProfile(chosen); };
                menu.Items.Add(item);
            }
            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem add = new ToolStripMenuItem(L.T("＋ بروفايل جديد من الإعداد الحالي…", "＋ New profile from the current setup…"));
            add.Click += delegate { EditProfile(null); };
            menu.Items.Add(add);
            ToolStripMenuItem orderItem = new ToolStripMenuItem(L.T("🎮  ترتيب اللاعبين (اضغط A بالترتيب)…", "🎮  Player order (press A in turn)…"));
            orderItem.Click += delegate { StartPicking(); };
            menu.Items.Add(orderItem);
            ToolStripMenuItem keys = new ToolStripMenuItem(L.T("⌨  اختصارات البروفايلات (كيبورد أو يد)…", "⌨  Profile shortcuts (keyboard or pad)…"));
            keys.Click += delegate { EditShortcuts(); };
            menu.Items.Add(keys);
            PadProfile active = profiles.FirstOrDefault(x => x.Id == current);
            if (active != null)
            {
                ToolStripMenuItem edit = new ToolStripMenuItem(L.T("تعديل «", "Edit “") + active.Name + L.T("»…", "”…"));
                edit.Click += delegate { EditProfile(active); };
                menu.Items.Add(edit);
                ToolStripMenuItem remove = new ToolStripMenuItem(L.T("حذف «", "Delete “") + active.Name + L.T("»", "”"));
                remove.ForeColor = Theme.Red;
                remove.Click += delegate
                {
                    if (MessageBox.Show(this, L.T("حذف البروفايل «", "Delete the profile “") + active.Name + L.T("»؟ أنواع الأيادي الحالية تبقى كما هي.", "”? The pads keep their current types."),
                        "PadSwitch", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2,
                        L.English ? (MessageBoxOptions)0 : MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign) != DialogResult.Yes) return;
                    profiles.Remove(active);
                    SaveProfiles();
                    if (shortcuts.RemoveAll(x => x.Id == active.Id) > 0)
                    {
                        try { ShortcutStore.Save(shortcuts); } catch (Exception) { }
                        RegisterShortcuts();
                    }
                    engine.ForgetProfile();
                };
                menu.Items.Add(remove);
            }
            menu.Closed += delegate { BeginInvoke((Action)menu.Dispose); };
            Point at = RightToLeft == RightToLeft.Yes ? new Point(profileButton.Width, profileButton.Height) : new Point(0, profileButton.Height);
            menu.Show(profileButton, at, RightToLeft == RightToLeft.Yes ? ToolStripDropDownDirection.BelowLeft : ToolStripDropDownDirection.BelowRight);
        }

        private void SaveProfiles()
        {
            try { ProfileStore.Save(profiles); }
            catch (Exception e) { status.ForeColor = Theme.Red; status.Text = L.T("تعذر حفظ البروفايلات: ", "Could not save the profiles: ") + e.Message; }
        }

        private void EditProfile(PadProfile old)
        {
            using (ProfileDialog d = new ProfileDialog(old, engine.Snapshot, profiles))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (old != null)
                {
                    profiles[profiles.IndexOf(old)] = d.Result;
                    foreach (ProfileShortcut sc in shortcuts.Where(x => x.Id == old.Id)) sc.Id = d.Result.Id;
                    try { ShortcutStore.Save(shortcuts); } catch (Exception) { }
                }
                else
                {
                    profiles.RemoveAll(x => string.Equals(x.Id, d.Result.Id, StringComparison.OrdinalIgnoreCase));
                    profiles.Add(d.Result);
                }
                SaveProfiles();
                UseProfile(d.Result);
            }
        }

        // Menu colours that follow the light / dark theme.
        private sealed class MenuLook : ToolStripProfessionalRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                using (SolidBrush b = new SolidBrush(Theme.Card)) e.Graphics.FillRectangle(b, e.AffectedBounds);
            }
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                using (Pen p = new Pen(Theme.Button)) e.Graphics.DrawRectangle(p, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
            }
            protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
            {
                using (SolidBrush b = new SolidBrush(Theme.Card)) e.Graphics.FillRectangle(b, e.AffectedBounds);
            }
            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                Rectangle r = new Rectangle(3, 1, e.Item.Width - 6, e.Item.Height - 2);
                using (SolidBrush b = new SolidBrush(e.Item.Selected && e.Item.Enabled ? Theme.Button : Theme.Card)) e.Graphics.FillRectangle(b, r);
            }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                if (!(e.Item is ToolStripLabel) && e.Item.ForeColor != Theme.Red) e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Muted;
                base.OnRenderItemText(e);
            }
            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                TextRenderer.DrawText(e.Graphics, "✓", new Font("Segoe UI Symbol", 11f, FontStyle.Bold), e.ImageRectangle, Theme.Green,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                using (Pen p = new Pen(Theme.Button)) e.Graphics.DrawLine(p, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2);
            }
        }

        // Draws the window with sample pads; does not start the engine.
        public static void Preview(string output) { Preview(output, false); }

        public static void Preview(string output, bool withMenu)
        {
            using (MainForm f = new MainForm())
            {
                f.sample = new List<PadInfo> {
                    new PadInfo { Id = 1, Name = "Xbox Wireless Controller", Type = 3, Vendor = 0x045E, Product = 0x0B12, Battery = 70, Power = 1, Connection = 2, Mode = PadMode.Xbox, CanConvert = true, Calibrated = true, Converted = true },
                    new PadInfo { Id = 2, Name = "DualShock 4 Wireless Controller", Type = 5, Vendor = 0x054C, Product = 0x09CC, Battery = 35, Power = 1, Connection = 2, Mode = PadMode.Xbox, Converted = true, CanConvert = true, HasLight = true, Remap = Remap.Parse("1,0,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22") },
                    new PadInfo { Id = 3, Name = "DualSense Wireless Controller", Type = 6, Vendor = 0x054C, Product = 0x0CE6, Battery = 15, Power = 3, Connection = 1, Mode = PadMode.Ps4, Converted = true, CanConvert = true, HasLight = true, HasMotion = true, Options = new PadOptions { Rumble = 0, Light = 60, Color = 0xFF00A0 } },
                    new PadInfo { Id = 4, Name = "USB Gamepad", Type = 1, Battery = -1, Power = 0, Connection = 1 } };
                f.Shown += delegate
                {
                    f.RefreshPads();
                    f.BeginInvoke((Action)delegate
                    {
                        Application.DoEvents();
                        Thread.Sleep(500);
                        if (withMenu)
                        {
                            f.ShowProfileMenu();
                            Application.DoEvents();
                            Thread.Sleep(400);
                            Application.DoEvents();
                            using (Bitmap shot = new Bitmap(f.Width, f.Height))
                            {
                                using (Graphics g = Graphics.FromImage(shot)) g.CopyFromScreen(f.Location, Point.Empty, f.Size);
                                shot.Save(output);
                            }
                            f.Close();
                            return;
                        }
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
            if (sample == null) engine.Muted = Remote.MuteWanted();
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
                if (list.Controls.GetChildIndex(card) != i) list.Controls.SetChildIndex(card, i);
                card.Paused = sample == null && engine.Paused;
                card.Show(pads[i], i + 1);
                card.SetLive(sample == null ? engine.LiveState(pads[i].Id) : SampleState(pads[i].Id));
            }
            list.Visible = pads.Count > 0;
            empty.Visible = pads.Count == 0;

            ShowProfile(sample == null ? engine.Profile : PadProfile.BrawlhallaId);
            ShowPaused(engine.Paused, false);
            WriteRemoteStatus();
            int xbox = pads.Count(p => p.Converted ? p.Mode == PadMode.Xbox : p.Type == 2 || p.Type == 3);
            string error = engine.Error;
            status.ForeColor = error.Length > 0 ? Theme.Red : xbox > 4 ? Theme.Amber : Theme.Muted;
            if (engine.Paused)
            {
                status.ForeColor = Theme.Amber;
                status.Text = L.T("PadSwitch متوقف: كل الأيادي تعمل بشكلها الأصلي ولا شيء مخفي. اضغط «تشغيل» للعودة إلى إعدادك.",
                    "PadSwitch is paused: every pad works as itself and nothing is hidden. Press Resume to go back to your setup.");
                return;
            }
            if (picking != null)
            {
                PickPlayers(pads);
                if (picking != null)
                {
                    status.ForeColor = Theme.Blue;
                    status.Text = L.T("ترتيب اللاعبين: اضغط A (أو ✕) على يد اللاعب ", "Player order: press A (or ✕) on the pad of player ") + (picking.Count + 1)
                        + L.T(".  اضغط Esc أو هنا للإنهاء.", ".  Press Esc or click here to finish.");
                    return;
                }
            }
            string driverProblem = DriverCheck.Last == null ? "" : DriverCheck.WarningFor(DriverCheck.Last);
            if (driverProblem.Length > 0 && error.Length == 0)
            {
                status.ForeColor = Theme.Amber;
                status.Text = driverProblem;
                return;
            }
            if (shortcutProblem.Length > 0 && error.Length == 0)
            {
                status.ForeColor = Theme.Amber;
                status.Text = shortcutProblem;
                return;
            }
            status.Text = error.Length > 0 ? error
                : engine.Profile == PadProfile.BrawlhallaId && !hideOn ? L.T("بروفايل Brawlhalla يحتاج إخفاء الأيدي الأصلية (HidHide)، وإلا تتجاهل اللعبة أيادي PS4.",
                    "The Brawlhalla profile needs the original pads hidden (HidHide), or the game ignores the PS4 pads.")
                : engine.Profile == PadProfile.BrawlhallaId ? L.T("Brawlhalla: في اللعبة اختر Offline Play ثم Couch Party، واجعل Max Players = 8 من الإعدادات. أبقِ PadSwitch مفتوحًا.",
                    "Brawlhalla: in the game pick Offline Play, then Couch Party, and set Max Players to 8 in Settings. Keep PadSwitch open.")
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
            PadOptions still = PadOptions.Parse("100,-1,0040FF,0");
            Check("Motion setting saved and read back; older lines keep motion on", still != null && !still.Motion && !still.IsDefault
                && PadOptions.Parse(still.Serialize()).Motion == false && PadOptions.Parse("100,-1,0040FF").Motion && PadOptions.Parse("100,-1,0040FF,7") == null, still == null ? "" : still.Serialize());
            Motion mo = new Motion { GX = 1600, GY = -3200, GZ = 4800, AX = 820, AY = 8192, AZ = -1640 };
            PadState x0 = new PadState();
            x0.Buttons = 1u << 0;
            byte[] ex = Mapper.ToDs4Ex(x0, mo, 0x1234, 75);
            Check("Extended PS4 report: buttons, timestamp, motion, battery, no finger on the touchpad", ex.Length == 63 && ex[4] == 0x28
                && BitConverter.ToUInt16(ex, 9) == 0x1234 && BitConverter.ToInt16(ex, 12) == 1600 && BitConverter.ToInt16(ex, 22) == -1640
                && ex[29] == 7 && ex[34] == 0x80 && ex[38] == 0x80 && Mapper.ToDs4Ex(x0, mo, 0, -1)[29] == 0x1B, "");
            Check("Known pads, each with its photo; unknown pads shown as Xbox", KnownPads.Count >= 15
                && Enum.GetValues(typeof(PadShape)).Cast<PadShape>().All(PadPicture.HasPhoto)
                && KnownPads.ShapeOf(0x2DC8, 0x6012, 1, "8BitDo Ultimate 2 Wireless") == PadShape.EightBitDo
                && KnownPads.ShapeOf(0x057E, 0x2009, 7) == PadShape.SwitchPro && KnownPads.ShapeOf(0x045E, 0x028E, 2) == PadShape.Xbox360
                && KnownPads.ShapeOf(0x054C, 0x09CC, 0) == PadShape.Ps4 && KnownPads.ShapeOf(0x054C, 0x0CE6, 0) == PadShape.Ps5
                && KnownPads.ShapeOf(0x054C, 0x0268, 4) == PadShape.Ps3 && KnownPads.ShapeOf(0x28DE, 0x1142, 1) == PadShape.SteamController
                && KnownPads.ShapeOf(0x057E, 0x2006, 8) == PadShape.JoyConLeft && KnownPads.ShapeOf(0x057E, 0x2007, 9) == PadShape.JoyConRight
                && KnownPads.ShapeOf(0x045E, 0x0B12, 3) == PadShape.Xbox && KnownPads.ShapeOf(0x2DC8, 0x3106, 1) == PadShape.Xbox
                && KnownPads.NameOf(0x054C, 0x0DF2) == "DualSense Edge", "");
            DriverCheck.Result dc = new DriverCheck.Result { Buses = 1, Vigem = new Version(1, 22, 0) };
            bool fine = DriverCheck.WarningFor(dc).Length == 0;
            dc.Buses = 4; bool copies = DriverCheck.WarningFor(dc).Contains("4");
            dc.Buses = 1; dc.Vigem = new Version(1, 17, 333); bool old = DriverCheck.WarningFor(dc).Contains("1.17.333");
            dc.Tools.Add("Steam (Steam Input can convert pads again)"); bool steamQuiet = DriverCheck.WarningFor(dc).Contains("1.17.333");
            dc.Tools.Add("DS4Windows"); bool tool = DriverCheck.WarningFor(dc).Contains("DS4Windows");
            dc.Inverse = true; bool inverse = DriverCheck.WarningFor(dc).Contains("Inverse");
            Check("Driver check warns about bus copies, an old ViGEmBus, other pad tools and HidHide Inverse (not about Steam)",
                fine && copies && old && steamQuiet && tool && inverse, "");
            Check("Steam Input's virtual pad is skipped, real Valve pads are not", Engine.IsSteamVirtual(0x28DE, 0x11FF, null)
                && Engine.IsSteamVirtual(0x045E, 0x028E, "Steam Virtual Gamepad") && !Engine.IsSteamVirtual(0x28DE, 0x1142, "Steam Controller")
                && !Engine.IsSteamVirtual(0x045E, 0x028E, "Xbox 360 Controller"), "");
            string realOrderFile = PlayerOrderStore.File_;
            PlayerOrderStore.File_ = Path.Combine(Path.GetTempPath(), "padswitch-order-unit.txt");
            PlayerOrderStore.Save(new List<string> { "HID\\B", "HID\\A" });
            List<string> orderBack = PlayerOrderStore.Load();
            File.Delete(PlayerOrderStore.File_);
            PlayerOrderStore.File_ = realOrderFile;
            Check("Player order is saved and read back in order", orderBack.Count == 2 && orderBack[0] == "HID\\B" && orderBack[1] == "HID\\A", "");
            XusbPad xt = XusbPad.ForTest();
            BitConverter.GetBytes((short)30000).CopyTo(xt.Raw, 15);
            bool same = true;
            for (int i = 0; i < 200; i++) same &= xt.Agrees(29000, 0) && xt.Agrees(0, 0);
            bool other = true;
            for (int i = 0; i < 100; i++) other = xt.Agrees(-30000, 0);
            Check("Xbox driver reading is kept while its sticks match SDL's, dropped when they keep disagreeing", same && !other, "");
            string realProfiles = ProfileStore.File_;
            string tempProfiles = Path.Combine(Path.GetTempPath(), "padswitch-profiles-test.txt");
            try
            {
                ProfileStore.File_ = tempProfiles;
                PadProfile fifa = new PadProfile { Id = "FIFA", Name = "FIFA", Others = PadMode.Ps4 };
                fifa.Pads[@"HID\VID_045E&PID_0B12\1"] = PadMode.Xbox;
                fifa.Labels[@"HID\VID_045E&PID_0B12\1"] = "Xbox Wireless Controller";
                PadProfile mine = new PadProfile { Id = "يدي", Name = "يدي" };
                mine.Pads[@"HID\B"] = PadMode.Ps4;
                ProfileStore.Save(new List<PadProfile> { fifa, mine, PadProfile.Brawlhalla() });
                List<PadProfile> back2 = ProfileStore.Load();
                Check("Profiles saved and read back (Arabic names, built-ins not stored)", back2.Count == 2 && back2[0].Others == PadMode.Ps4
                    && back2[0].Pads.Count == 1 && back2[0].Labels.Values.First() == "Xbox Wireless Controller" && back2[1].Name == "يدي" && !back2[1].Others.HasValue,
                    File.ReadAllText(tempProfiles).Replace("\r\n", " | "));
                File.WriteAllBytes(tempProfiles, new byte[] { 0x5B, 0xFF, 0x00, 0x0A, 0x70, 0x61, 0x64, 0x3D, 0x09, 0x0A, 0x5B, 0x2A, 0x78, 0x5D });
                Check("Damaged profiles file is ignored", ProfileStore.Load().All(q => !q.BuiltIn), "");
                Check("Profile names: no empty, no * start, no brackets", PadProfile.ValidName("FIFA 23") && !PadProfile.ValidName(" ") && !PadProfile.ValidName("*x") && !PadProfile.ValidName("a]b"), "");
            }
            finally { ProfileStore.File_ = realProfiles; try { File.Delete(tempProfiles); } catch (Exception) { } }
            string realShortcuts = ShortcutStore.File_;
            string tempShortcuts = Path.Combine(Path.GetTempPath(), "padswitch-shortcuts-test.txt");
            try
            {
                ShortcutStore.File_ = tempShortcuts;
                ShortcutStore.Save(new List<ProfileShortcut> {
                    new ProfileShortcut { Id = PadProfile.BrawlhallaId, Key = Keys.Control | Keys.Alt | Keys.D1, Combo = (1u << 5) | (1u << 11) },
                    new ProfileShortcut { Id = "يدي", Key = Keys.F9 },
                    new ProfileShortcut { Id = "empty" } });
                List<ProfileShortcut> sc = ShortcutStore.Load();
                Check("Shortcuts saved and read back", sc.Count == 2 && sc[0].Key == (Keys.Control | Keys.Alt | Keys.D1) && sc[0].Combo == 0x820
                    && sc[1].Id == "يدي" && sc[1].Key == Keys.F9 && sc[1].Combo == 0, File.ReadAllText(tempShortcuts).Replace("\r\n", " | "));
                Check("Shortcut rules: a modifier or F key, and two pad buttons", ProfileShortcut.ValidKey(Keys.Control | Keys.D1) && ProfileShortcut.ValidKey(Keys.F9)
                    && !ProfileShortcut.ValidKey(Keys.A) && !ProfileShortcut.ValidKey(Keys.Control | Keys.ControlKey)
                    && ProfileShortcut.ValidCombo(0x820) && !ProfileShortcut.ValidCombo(1u << 5)
                    && ProfileShortcut.KeyText(Keys.Control | Keys.Alt | Keys.D1) == "Ctrl+Alt+1" && ProfileShortcut.ComboText(0x820) == "Home/PS + ↑", ProfileShortcut.ComboText(0x820));
            }
            finally { ShortcutStore.File_ = realShortcuts; try { File.Delete(tempShortcuts); } catch (Exception) { } }
            Check("Brawlhalla profile: all PS4, own ids, hiding on", PadProfile.Brawlhalla().Others == PadMode.Ps4 && PadProfile.Brawlhalla().UniqueIds && PadProfile.Brawlhalla().Hide, "");
            string realSettings = SettingsStore.File_;
            string tempSettings = Path.Combine(Path.GetTempPath(), "padswitch-settings-profile-test.txt");
            try
            {
                SettingsStore.File_ = tempSettings;
                Dictionary<string, PadMode> ms = new Dictionary<string, PadMode>();
                ms["A"] = PadMode.Original; ms["B"] = PadMode.Ps4; ms["C"] = PadMode.Xbox;
                SettingsStore.Save(true, ms, PadMode.Xbox, true, PadProfile.BrawlhallaId);
                Dictionary<string, PadMode> read = SettingsStore.LoadModes();
                Check("Profile, default type and own ids saved; a pad kept Original under an Xbox default", SettingsStore.LoadValue("default") == "Xbox"
                    && SettingsStore.LoadValue("unique") == "1" && SettingsStore.LoadValue("profile") == PadProfile.BrawlhallaId
                    && read.Count == 2 && read["A"] == PadMode.Original && read["B"] == PadMode.Ps4, File.ReadAllText(tempSettings).Replace("\r\n", " | "));
            }
            finally { SettingsStore.File_ = realSettings; try { File.Delete(tempSettings); } catch (Exception) { } }
            Check("HidHide refusal (its window is open) is told plainly",
                HidHide.Busy("Error code 0x0005 at src\\FilterDriverProxy.cpp(33) `anonymous-namespace'::Device: Access is denied.")
                && !HidHide.Busy("--cloak-on\r\n--inv-off") && !HidHide.Busy(null) && HidHide.BusyMessage.Length > 0, "");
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

                    int slotsBefore = 0;
                    bool[] usedBefore = new bool[4];
                    for (uint i = 0; i < 4; i++) if (usedBefore[i] = XInputGetState(i, new byte[16]) == 0) slotsBefore++;
                    using (VirtualPad xbox = bus.Plug(PadMode.Xbox))
                    {
                        int slotsNow = slotsBefore;
                        bool slot = slotsBefore >= 4 || Until(delegate
                        {
                            slotsNow = 0;
                            for (uint i = 0; i < 4; i++) if (XInputGetState(i, new byte[16]) == 0) slotsNow++;
                            return slotsNow > slotsBefore;
                        }, 5000);
                        Check("Virtual Xbox gets an XInput slot", slot, slotsBefore + " -> " + slotsNow);
                        uint index = 0;
                        for (uint i = 0; i < 4; i++) if (!usedBefore[i] && XInputGetState(i, new byte[16]) == 0) { index = i; break; }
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

        private const string ShowEvent = "PadSwitch.Show";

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
                else if (args[0] == "--preview-menu") MainForm.Preview(args[1], true);
                else if (args[0] == "--preview-options") PadOptionsDialog.Preview(args[1]);
                else if (args[0] == "--preview-profile") ProfileDialog.Preview(args[1]);
                else if (args[0] == "--preview-shortcuts") ShortcutsDialog.Preview(args[1]);
                else if (args[0] == "--preview-pads") PadPicture.PreviewAll(args[1]);
                else RemapDialog.Preview(args[1]);
                return 0;
            }
            bool first;
            using (Mutex mutex = new Mutex(true, "PadSwitch.SingleInstance", out first))
            {
                if (!first)
                {
                    string remote = Remote.Parse(args);
                    if (remote != null)
                    {
                        try { Remote.Send(remote); EventWaitHandle.OpenExisting(Remote.Event).Set(); return 0; }
                        catch (Exception) { return 4; }
                    }
                    // Opening PadSwitch again brings the running one forward (it may be in the tray).
                    if (args.Length == 0)
                    {
                        try { EventWaitHandle.OpenExisting(ShowEvent).Set(); }
                        catch (Exception) { MessageBox.Show(L.T("PadSwitch مفتوح بالفعل.", "PadSwitch is already open."), "PadSwitch"); }
                    }
                    return 2;
                }
                if (args.Length == 2 && args[0] == "--selftest") return SelfTest.Run(args[1]);
                if (args.Length == 2 && args[0] == "--probe") return SelfTest.Probe(args[1]);
                if (args.Length == 2 && args[0] == "--trigger-test") return EngineTest.TriggerTest(args[1]);
                if (args.Length == 2 && args[0] == "--order-test") return EngineTest.OrderTest(args[1]);
                if (args.Length == 2 && args[0] == "--unique-test") return EngineTest.UniqueTest(args[1]);
                if (args.Length == 2 && args[0] == "--rumble-probe") return EngineTest.RumbleProbe(args[1]);
                if (args.Length == 2 && args[0] == "--driver-check")
                {
                    DriverCheck.Result r = DriverCheck.Run(HidHide.Cli);
                    File.WriteAllText(args[1], string.Join(Environment.NewLine, r.Report.ToArray()) + Environment.NewLine + "Warning: " + r.Warning + Environment.NewLine, new UTF8Encoding(false));
                    return 0;
                }
                if (args.Length == 3 && args[0] == "--trigger-probe") {
                    foreach (string kv in args[2].Split(',')) { string[] q = kv.Split('='); if (q.Length == 2) Sdl.ExtraHints[q[0]] = q[1]; }
                    return EngineTest.TriggerProbe(args[1], false);
                }
                if (args.Length == 2 && args[0] == "--battery") return SelfTest.Battery(args[1]);
                if (args.Length == 2 && args[0] == "--engine-test") return EngineTest.Run(args[1]);
                if (args.Length == 2 && args[0] == "--live") return SelfTest.Live(args[1]);
                if (args.Length == 2 && args[0] == "--gyro-test") return EngineTest.GyroProbe(args[1]);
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
                string firstRemote = Remote.Parse(args);
                if (firstRemote != null) Remote.Send(firstRemote);
                MainForm main = new MainForm();
                main.UseTray = true;
                // Started by Windows at sign-in, or by Console Mode for a profile or a pause: stay out of the way, in the tray.
                main.StartHidden = (args.Length == 1 && args[0] == Startup.Argument) || (firstRemote != null && firstRemote != "show");
                using (EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEvent))
                {
                    Thread waiter = new Thread(delegate ()
                    {
                        while (show.WaitOne())
                            try { if (main.IsHandleCreated) main.BeginInvoke((Action)main.ShowFromTray); } catch (Exception) { }
                    });
                    waiter.IsBackground = true;
                    waiter.Start();
                    using (EventWaitHandle command = new EventWaitHandle(firstRemote != null, EventResetMode.AutoReset, Remote.Event))
                    {
                        Thread remoteWaiter = new Thread(delegate ()
                        {
                            while (command.WaitOne())
                            {
                                for (int i = 0; i < 200 && !main.IsHandleCreated; i++) Thread.Sleep(50);
                                foreach (string c in Remote.Take())
                                    try { if (main.IsHandleCreated) main.BeginInvoke((Action)(() => main.RunRemote(c))); } catch (Exception) { }
                            }
                        });
                        remoteWaiter.IsBackground = true;
                        remoteWaiter.Start();
                        main.SetUpTrayIfWanted();
                        Application.Run(main);
                    }
                }
                return 0;
            }
        }
    }

    // Commands from Console Mode (or any launcher): parsed from the command line, passed in a small file.
    internal static class Remote
    {
        public const string Event = "PadSwitch.Command";
        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PadSwitch");
        public static readonly string CommandFile = Path.Combine(Dir, "command.txt");
        public static readonly string StatusFile = Path.Combine(Dir, "status.txt");
        public static readonly string MuteFile = Path.Combine(Dir, "mute.txt");

        // Console Mode touches mute.txt about twice a second while its menu is over a game; a file
        // older than that (Console Mode closed or crashed) no longer mutes anything.
        public static bool MuteWanted()
        {
            try
            {
                DateTime at = File.GetLastWriteTimeUtc(MuteFile);
                double age = (DateTime.UtcNow - at).TotalMilliseconds;
                return at.Year > 2000 && age >= -2000 && age < 1500;
            }
            catch (Exception) { return false; }
        }

        public static string Parse(string[] args)
        {
            if (args.Length == 1 && (args[0] == "--pause" || args[0] == "--resume" || args[0] == "--show" || args[0] == "--order" || args[0] == "--order-stop")) return args[0].Substring(2);
            if (args.Length == 2 && args[0] == "--profile" && args[1].Trim().Length > 0) return "profile " + args[1].Trim();
            if (args.Length == 2 && (args[0] == "--hide" || args[0] == "--startup") && (args[1] == "on" || args[1] == "off")) return args[0].Substring(2) + " " + args[1];
            if (args.Length == 2 && args[0] == "--companion" && File.Exists(args[1])) return "companion " + Path.GetFullPath(args[1]);
            int n;
            if (args.Length == 3 && args[0] == "--mode" && (args[1] == "Original" || args[1] == "Xbox" || args[1] == "Ps4") && args[2].Length > 0) return "mode " + args[1] + " " + args[2];
            if (args.Length == 3 && (args[0] == "--rumble" || args[0] == "--light") && int.TryParse(args[1], out n) && args[2].Length > 0) return args[0].Substring(2) + " " + n + " " + args[2];
            return null;
        }

        // commands queue up one per line: two sent in a row both arrive
        private static readonly Mutex FileLock = new Mutex(false, "PadSwitch.CommandFile");

        private static void Locked(Action a)
        {
            bool held = false;
            try { held = FileLock.WaitOne(2000); } catch (AbandonedMutexException) { held = true; }
            try { a(); } finally { if (held) FileLock.ReleaseMutex(); }
        }

        public static void Send(string command)
        {
            Directory.CreateDirectory(Dir);
            Locked(() => File.AppendAllText(CommandFile, command.Replace("\n", " ") + "\n", new UTF8Encoding(false)));
        }

        public static string[] Take()
        {
            string[] lines = new string[0];
            try
            {
                Locked(() =>
                {
                    if (!File.Exists(CommandFile)) return;
                    lines = File.ReadAllLines(CommandFile, Encoding.UTF8).Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
                    File.Delete(CommandFile);
                });
            }
            catch (Exception) { }
            return lines;
        }
    }
}
