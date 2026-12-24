using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace G6Tool
{
    internal sealed class MainForm : Form
    {
        static readonly Color Bg = Color.FromArgb(21, 23, 28);
        static readonly Color PanelBg = Color.FromArgb(30, 33, 40);
        static readonly Color Text1 = Color.FromArgb(228, 232, 240);
        static readonly Color Muted = Color.FromArgb(140, 148, 162);
        static readonly Color Accent = MouseView.Accent;
        static readonly Font UiFont = new Font("Leelawadee UI", 10f);
        static readonly Font BoldFont = new Font("Leelawadee UI", 10f, FontStyle.Bold);
        static readonly Font TitleFont = new Font("Segoe UI", 17f, FontStyle.Bold);
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "G6Tool";

        public static readonly uint ShowMeMessage = Native.RegisterWindowMessage("G6Tool_ShowMe");

        AppConfig config;
        readonly G6Monitor monitor;
        readonly InputHook hook;
        readonly BatteryWatcher battery;
        readonly NotifyIcon tray;
        readonly Timer statusTimer = new Timer { Interval = 2000 };
        bool exiting, trayTipShown, startHidden;

        readonly MouseView view = new MouseView();
        readonly List<RowItem> rows = new List<RowItem>();
        readonly Label lblConn = Chip(), lblBatt = Chip();
        readonly CheckBox chkEnable = new CheckBox(), chkStartup = new CheckBox();
        readonly Label lblLast = new Label(), lblHint = new Label(), lblEditTitle = new Label();
        readonly ComboBox cboKind = new ComboBox();
        readonly TextBox txtKeys = new TextBox(), txtPath = new TextBox(), txtText = new TextBox();
        readonly Button btnBrowse = new Button(), btnSave = new Button(), btnReset = new Button(), btnTypeKeys = new Button();
        G6Button current = G6Button.Web;
        ToolStripMenuItem miEnable, miStartup, miProfiles;

        // 5 fixed profiles: the selected one is the one in use and the one being edited,
        // the same for every program
        readonly Toast toast = new Toast();
        readonly Label lblProfile = Chip();
        readonly RadioButton[] profileButtons = new RadioButton[AppConfig.ProfileCount];
        readonly Button btnCopyTo = new Button(), btnExport = new Button(), btnImport = new Button();
        bool fillingProfiles;
        bool typingKeys; // true = txtKeys takes typed text like "Win+Shift+S" instead of captured key presses
        readonly Button btnMacro = new Button();
        readonly Label lblMacro = new Label();
        ButtonAction pendingMacro; // macro being edited for the current button, saved by SaveCurrent
        ButtonAction webHeld;      // action started by the Web button press, ended by its release

        // profile 5 "per program": which program's overrides the editor shows (null = profile 5 itself)
        readonly CheckBox chkPerApp = new CheckBox();
        readonly ComboBox cboApp = new ComboBox();
        readonly Button btnAddApp = new Button(), btnRemoveApp = new Button();
        readonly Label lblAppHint = new Label();
        Panel profileBar;
        string editingApp;
        IButtonSet editing { get { return (IButtonSet)EditingRule ?? config.Active; } }

        AppRule EditingRule
        {
            get
            {
                if (editingApp == null || config.ActiveProfile != AppConfig.AppProfile || config.Active.Apps == null) return null;
                return config.Active.Apps.FirstOrDefault(r => string.Equals(r.Exe, editingApp, StringComparison.OrdinalIgnoreCase));
            }
        }

        // numbers follow the vendor manual (1-10); wheel up/down get 11/12
        static readonly KeyValuePair<int, G6Button>[] Order =
        {
            Pair(1, G6Button.Left), Pair(2, G6Button.Right), Pair(3, G6Button.Middle),
            Pair(4, G6Button.Forward), Pair(5, G6Button.Back), Pair(8, G6Button.Desktop),
            Pair(9, G6Button.Web), Pair(11, G6Button.WheelUp), Pair(12, G6Button.WheelDown)
        };

        static KeyValuePair<int, G6Button> Pair(int n, G6Button b) { return new KeyValuePair<int, G6Button>(n, b); }

        public static string ButtonName(G6Button b)
        {
            switch (b)
            {
                case G6Button.Left: return L.T("คลิกซ้าย", "Left click");
                case G6Button.Right: return L.T("คลิกขวา", "Right click");
                case G6Button.Middle: return L.T("คลิกกลาง (กดลูกกลิ้ง)", "Middle click (wheel press)");
                case G6Button.WheelUp: return L.T("หมุนลูกกลิ้งขึ้น", "Wheel up");
                case G6Button.WheelDown: return L.T("หมุนลูกกลิ้งลง", "Wheel down");
                case G6Button.Back: return L.T("ปุ่มข้าง Backward", "Side button Backward");
                case G6Button.Forward: return L.T("ปุ่มข้าง Forward", "Side button Forward");
                case G6Button.Web: return L.T("ปุ่ม Browser (Web)", "Browser button (Web)");
                case G6Button.Desktop: return L.T("ปุ่ม Show Desktop", "Show Desktop button");
            }
            return b.ToString();
        }

        public MainForm(AppConfig cfg, bool startHidden = false)
        {
            this.startHidden = startHidden;
            config = cfg;
            Text = L.AppTitle;
            Icon = AppIcon.Make();
            BackColor = Bg;
            ForeColor = Text1;
            Font = UiFont;
            ClientSize = new Size(1060, 928); // room for the profile 5 per-program row without scrolling the list
            MinimumSize = new Size(960, 700);
            StartPosition = FormStartPosition.CenterScreen;

            BuildLayout();
            UpdateAppRow();

            monitor = new G6Monitor();
            monitor.ButtonChanged += OnRawButton;
            monitor.StatusChanged += UpdateStatus;
            battery = new BatteryWatcher();
            battery.Changed += UpdateStatus;
            hook = new InputHook(() => config);
            hook.Remapped += OnRemapped;
            hook.Start();
            ActionRunner.NextProfileRequested += CycleProfile;
            ActionRunner.ScreenshotRequested += () => SnapHost.Capture(hook);
            ActionRunner.FixLanguageRequested += () => LayoutFixer.RunInForeground(hook);
            WebButton.Apply(config);
            UpdateProfileChip();
            if (!config.StartupDefaultApplied)
            {
                config.StartupDefaultApplied = true;
                SetStartup(true);
                Persist();
            }

            tray = new NotifyIcon { Icon = Icon, Text = L.AppTitle, Visible = true, ContextMenuStrip = BuildTrayMenu() };
            tray.DoubleClick += (s, e) => ShowWindow();

            statusTimer.Tick += (s, e) => UpdateStatus();
            statusTimer.Start();
            SelectButton(current);
            UpdateStatus();
            RefreshRows();
        }

        // ---------------- layout ----------------

        void BuildLayout()
        {
            var header = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = PanelBg, Padding = new Padding(20, 12, 20, 10) };
            // GAYRAY picture (round) next to the name; clicking either opens About
            var avatar = new PictureBox { Image = AppIcon.Round(54), Size = new Size(54, 54), Location = new Point(20, 10), Cursor = Cursors.Hand, BackColor = PanelBg };
            var title = new Label { Text = L.AppTitle, Font = TitleFont, ForeColor = Text1, AutoSize = true, Location = new Point(82, 8), Cursor = Cursors.Hand };
            var sub = new Label { Text = L.T("ATTACK SHARK G6 · โปรแกรมตั้งปุ่มแบบพกพา", "ATTACK SHARK G6 · portable button tool"), ForeColor = Muted, AutoSize = true, Location = new Point(85, 46) };
            avatar.Click += (s, e) => AboutDialog.Show(this);
            title.Click += (s, e) => AboutDialog.Show(this);
            header.Controls.Add(avatar);
            header.Controls.Add(title);
            header.Controls.Add(sub);

            var chips = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = PanelBg, Padding = new Padding(0, 10, 0, 0) };
            chkEnable.Text = L.T("เปิดการแปลงปุ่ม", "Remapping on");
            chkEnable.Appearance = Appearance.Button;
            chkEnable.FlatStyle = FlatStyle.Flat;
            chkEnable.AutoSize = false;
            chkEnable.Size = new Size(170, 30);
            chkEnable.TextAlign = ContentAlignment.MiddleCenter;
            chkEnable.Margin = new Padding(12, 2, 0, 0);
            chkEnable.Checked = config.RemapEnabled;
            chkEnable.CheckedChanged += (s, e) => SetEnabled(chkEnable.Checked);
            StyleToggle();
            chips.Controls.Add(lblProfile);
            chips.Controls.Add(lblConn);
            chips.Controls.Add(lblBatt);
            chips.Controls.Add(chkEnable);
            header.Controls.Add(chips);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 74, BackColor = PanelBg, Padding = new Padding(20, 8, 20, 8) };
            // top line: last press on the left, language + About on the right
            var topRow = new Panel { Dock = DockStyle.Top, Height = 32, BackColor = PanelBg };
            var tools = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, BackColor = PanelBg };
            var btnLang = new Button();
            Style(btnLang, L.T("ภาษา: ไทย ▾", "Language: English ▾"));
            btnLang.Size = new Size(150, 28);
            btnLang.Click += (s, e) => LanguageMenu().Show(btnLang, new Point(0, btnLang.Height));
            var btnAbout = new Button();
            Style(btnAbout, L.T("เกี่ยวกับ", "About"));
            btnAbout.Size = new Size(96, 28);
            btnAbout.Click += (s, e) => AboutDialog.Show(this);
            tools.Controls.Add(btnLang);
            tools.Controls.Add(btnAbout);
            lblLast.AutoSize = false;
            lblLast.Dock = DockStyle.Fill;
            lblLast.ForeColor = Accent;
            topRow.Controls.Add(lblLast);
            topRow.Controls.Add(tools);
            lblLast.Text = L.T("ลองกดปุ่มบนเมาส์ ปุ่มในรูปจะสว่างขึ้น", "Press a mouse button: it lights up in the picture");
            var dpi = new Label
            {
                Dock = DockStyle.Fill, ForeColor = Muted,
                Text = L.T("DPI ในเมาส์: 1200 · 1600 · 2000 · 2400 · 4000 — ตั้งจากปุ่ม DPI บนเมาส์ (โปรแกรมอ่านระดับปัจจุบันไม่ได้) · ปุ่ม 6, 7, 10 (สีเทา) ทำงานในตัวเมาส์ เปลี่ยนไม่ได้",
               "DPI: 1200 · 1600 · 2000 · 2400 · 4000 — set on the mouse (current level unknown) · buttons 6, 7, 10 (grey) cannot be changed")
            };
            chkStartup.Text = L.T("เปิดพร้อม Windows", "Start with Windows");
            chkStartup.AutoSize = true;
            chkStartup.Dock = DockStyle.Right;
            chkStartup.ForeColor = Text1;
            chkStartup.Checked = IsStartup();
            chkStartup.CheckedChanged += (s, e) => SetStartup(chkStartup.Checked);
            footer.Controls.Add(dpi);
            footer.Controls.Add(chkStartup);
            footer.Controls.Add(topRow);

            view.Dock = DockStyle.Left;
            view.Width = 420;
            view.BackColor = Bg;
            view.PartClicked += SelectButton;

            var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 16, 20, 12), BackColor = Bg };
            var editor = BuildEditor();
            var list = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Bg };
            foreach (var o in Order) rows.Add(new RowItem(o.Key, ButtonName(o.Value), o.Value));
            foreach (var r in rows)
            {
                r.Width = 540;
                r.Click += (s, e) => { var ri = (RowItem)s; if (ri.Button.HasValue) SelectButton(ri.Button.Value); };
                list.Controls.Add(r);
            }
            list.Resize += (s, e) => { foreach (var r in rows) r.Width = list.ClientSize.Width - 8; };
            right.Controls.Add(list);
            right.Controls.Add(BuildProfileBar());
            right.Controls.Add(editor);

            Controls.Add(right);
            Controls.Add(view);
            Controls.Add(footer);
            Controls.Add(header);
        }

        Control BuildEditor()
        {
            var p = new Panel { Dock = DockStyle.Bottom, Height = 222, BackColor = PanelBg, Padding = new Padding(14, 10, 14, 10) };
            lblEditTitle.Font = BoldFont;
            lblEditTitle.AutoSize = true;
            lblEditTitle.Location = new Point(14, 10);

            cboKind.DropDownStyle = ComboBoxStyle.DropDownList;
            cboKind.FlatStyle = FlatStyle.Flat;
            cboKind.BackColor = Bg;
            cboKind.ForeColor = Text1;
            cboKind.Location = new Point(14, 40);
            cboKind.Width = 300;
            cboKind.MaxDropDownItems = 28;
            foreach (ActionKind k in Enum.GetValues(typeof(ActionKind))) cboKind.Items.Add(new KindItem(k));
            cboKind.SelectedIndexChanged += (s, e) => UpdateEditorFields();

            foreach (var t in new[] { txtKeys, txtPath, txtText })
            {
                t.BackColor = Bg;
                t.ForeColor = Text1;
                t.BorderStyle = BorderStyle.FixedSingle;
                t.Location = new Point(14, 76);
                t.Width = 420;
            }
            txtKeys.ReadOnly = true;
            txtKeys.Cursor = Cursors.Hand;
            txtKeys.KeyDown += CaptureKey;
            txtKeys.PreviewKeyDown += (s, e) => { if (!typingKeys) e.IsInputKey = true; };
            Style(btnTypeKeys, L.T("พิมพ์เอง", "Type it"));
            btnTypeKeys.Location = new Point(442, 74);
            btnTypeKeys.Click += (s, e) => SetTypingKeys(!typingKeys);
            Style(btnMacro, L.T("แก้มาโคร…", "Edit macro…"));
            btnMacro.Location = new Point(14, 74);
            btnMacro.Width = 130;
            btnMacro.Click += (s, e) => EditMacro();
            lblMacro.AutoSize = true;
            lblMacro.Location = new Point(156, 80);
            txtText.Multiline = true;
            txtText.Height = 54;
            txtPath.Width = 340;
            Style(btnBrowse, L.T("เลือก…", "Browse…"));
            btnBrowse.Location = new Point(362, 74);
            btnBrowse.Click += (s, e) => Browse();

            lblHint.AutoSize = false;
            lblHint.Location = new Point(14, 132);
            lblHint.Size = new Size(600, 44);
            lblHint.ForeColor = Color.FromArgb(255, 196, 92);

            Style(btnSave, L.T("บันทึก", "Save"));
            btnSave.BackColor = Accent;
            btnSave.ForeColor = Color.Black;
            btnSave.Location = new Point(14, 180);
            btnSave.Click += (s, e) => SaveCurrent();
            Style(btnReset, L.T("คืนค่าเดิม", "Reset"));
            btnReset.Location = new Point(120, 180);
            btnReset.Click += (s, e) => { editing.Set(current, new ButtonAction()); Persist(); SelectButton(current); };

            p.Controls.AddRange(new Control[] { lblEditTitle, cboKind, txtKeys, btnTypeKeys, btnMacro, lblMacro, txtPath, btnBrowse, txtText, lblHint, btnSave, btnReset });
            return p;
        }

        static Label Chip()
        {
            return new Label
            {
                AutoSize = true, Padding = new Padding(10, 5, 10, 5), Margin = new Padding(8, 2, 0, 0),
                BackColor = Color.FromArgb(40, 44, 54), ForeColor = Color.FromArgb(228, 232, 240)
            };
        }

        static void Style(Button b, string text)
        {
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Color.FromArgb(70, 76, 90);
            b.BackColor = Color.FromArgb(44, 48, 58);
            b.ForeColor = Color.FromArgb(228, 232, 240);
            b.Size = new Size(96, 30);
        }

        void StyleToggle()
        {
            chkEnable.BackColor = chkEnable.Checked ? Color.FromArgb(18, 120, 80) : Color.FromArgb(120, 40, 40);
            chkEnable.ForeColor = Color.White;
            chkEnable.FlatAppearance.BorderSize = 0;
            chkEnable.Text = chkEnable.Checked ? L.T("การแปลงปุ่ม: เปิด", "Remapping: ON") : L.T("การแปลงปุ่ม: ปิด", "Remapping: OFF");
        }

        ContextMenuStrip BuildTrayMenu()
        {
            var m = new ContextMenuStrip();
            m.Items.Add(L.T("เปิดหน้าต่าง", "Open window"), null, (s, e) => ShowWindow());
            m.Items.Add(L.T("แคปหน้าจอ (Artimis-Snap v" + SnapHost.Version + ")", "Screenshot (Artimis-Snap v" + SnapHost.Version + ")"), null, (s, e) => SnapHost.Capture(hook, 180));
            m.Items.Add(L.T("เปิดโฟลเดอร์ Captures", "Open Captures folder"), null, (s, e) => SnapHost.OpenCapturesFolder());
            m.Items.Add(new ToolStripSeparator());
            miEnable = new ToolStripMenuItem(L.T("เปิดการแปลงปุ่ม", "Remapping on"), null, (s, e) => SetEnabled(!config.RemapEnabled)) { Checked = config.RemapEnabled };
            miStartup = new ToolStripMenuItem(L.T("เปิดพร้อม Windows", "Start with Windows"), null, (s, e) => SetStartup(!IsStartup())) { Checked = IsStartup() };
            m.Items.Add(miEnable);
            m.Items.Add(miStartup);
            miProfiles = new ToolStripMenuItem("Profile");
            m.Items.Add(miProfiles);
            m.Opening += (s, e) => FillTrayProfiles();
            m.Items.Add(L.T("หยุดมาโครทั้งหมด", "Stop all macros"), null, (s, e) => MacroPlayer.StopAll());
            var miLang = new ToolStripMenuItem(L.T("ภาษา / Language", "Language / ภาษา"));
            miLang.DropDown = LanguageMenu();
            m.Items.Add(miLang);
            m.Items.Add(L.T("เกี่ยวกับ", "About"), null, (s, e) => AboutDialog.Show(Visible ? this : null));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(L.T("ออกจากโปรแกรม", "Exit"), null, (s, e) => { exiting = true; Close(); });
            return m;
        }

        ContextMenuStrip LanguageMenu()
        {
            var m = new ContextMenuStrip();
            m.Items.Add(new ToolStripMenuItem("ไทย (TH)", null, (s, e) => SetLanguage(false)) { Checked = !L.En });
            m.Items.Add(new ToolStripMenuItem("English (EN)", null, (s, e) => SetLanguage(true)) { Checked = L.En });
            return m;
        }

        // texts are picked when controls are created, so a new language means a restart
        void SetLanguage(bool en)
        {
            if (en == L.En) return;
            config.Language = en ? "en" : null;
            Persist();
            if (NoSave) return;
            try
            {
                System.Diagnostics.Process.Start(Application.ExecutablePath,
                    "--after " + System.Diagnostics.Process.GetCurrentProcess().Id + (Visible ? "" : " --tray"));
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, L.AppName); return; }
            ExitNow();
        }

        // ---------------- editor ----------------

        public void SelectButton(G6Button b)
        {
            current = b;
            view.Selected = b;
            view.Invalidate();
            foreach (var r in rows) r.Selected = r.Button == b;
            var a = editing.Get(b);
            lblEditTitle.Text = L.T("ตั้งค่า: ", "Settings: ") + ButtonName(b) + (EditingRule != null ? L.T("  ·  ใน ", "  ·  in ") + editingApp : "");
            // inside a program's overrides, "Default" means "same as profile 5"
            var first = new KindItem(ActionKind.Default, EditingRule != null ? L.T("ตาม Profile 5 (ไม่ตั้งเฉพาะโปรแกรมนี้)", "Same as profile 5 (no override here)") : null);
            if (cboKind.Items[0].ToString() != first.ToString()) cboKind.Items[0] = first;
            cboKind.SelectedItem = cboKind.Items.Cast<KindItem>().First(i => i.Kind == a.Kind);
            SetTypingKeys(false);
            pendingMacro = a.Kind == ActionKind.Macro ? a.Clone() : null;
            txtKeys.Text = a.Kind == ActionKind.Keys ? a.Value ?? "" : "";
            txtPath.Text = a.Kind == ActionKind.Run ? a.Value ?? "" : "";
            txtText.Text = a.Kind == ActionKind.Text ? a.Value ?? "" : "";
            UpdateEditorFields();
        }

        void UpdateEditorFields()
        {
            var k = ((KindItem)cboKind.SelectedItem).Kind;
            txtKeys.Visible = btnTypeKeys.Visible = k == ActionKind.Keys;
            btnMacro.Visible = lblMacro.Visible = k == ActionKind.Macro;
            lblMacro.Text = pendingMacro != null && pendingMacro.Steps != null && pendingMacro.Steps.Count > 0
                ? ActionRunner.Describe(pendingMacro) : L.T("(ยังไม่มีขั้น — กด \"แก้มาโคร…\")", "(no steps yet — press \"Edit macro…\")");
            txtPath.Visible = btnBrowse.Visible = k == ActionKind.Run;
            txtText.Visible = k == ActionKind.Text;
            if (k == ActionKind.Keys && txtKeys.Text.Length == 0 && !typingKeys) txtKeys.Text = KeysPlaceholder;
            string hint = "";
            if (k == ActionKind.Keys) hint = typingKeys ? KeysTypingHint : L.T("คลิกช่องด้านบน แล้วกดคีย์ลัดจริง เช่น Ctrl+C · คีย์ที่ Windows จองไว้ (เช่น Win+Shift+S) กด \"พิมพ์เอง\" แล้วพิมพ์แทน",
                                                                  "Click the box above and press the shortcut, e.g. Ctrl+C · for keys Windows keeps (e.g. Win+Shift+S) press \"Type it\" and type them");
            if (k == ActionKind.FixLanguage)
                hint = L.T("คลุมดำเพื่อแก้เฉพาะที่เลือก หรือกดได้เลยเพื่อแก้ทั้งช่อง (แก้เฉพาะช่วงที่ผิดภาษา + คำผิดไทยพื้นฐาน เช่น เป้น→เป็น, ททดดสอบ→ทดสอบ) · ปิด CapsLock และสลับภาษาเงียบๆ",
                           "Select text to fix only the selection, or press without selecting to fix the whole box (fixes wrong-layout segments + common Thai typos) · silently turns CapsLock off and switches layout");
            if (k == ActionKind.Macro)
                hint = CanHold(current) ? L.T("หยุดมาโครที่กำลังเล่นทั้งหมดได้จากไอคอนในถาด → หยุดมาโครทั้งหมด", "Stop running macros from the tray icon → Stop all macros")
                                        : L.T("ปุ่มนี้ไม่ส่งจังหวะปล่อย: แบบกดค้างจะเล่น 1 รอบต่อการกด (กดซ้ำระหว่างเล่น = หยุด)", "This button has no release: hold mode plays once per press (press again while playing = stop)");
            if (current == G6Button.Left && k != ActionKind.Default)
                hint = L.T("ระวัง: เปลี่ยนคลิกซ้ายแล้วอาจคลิกอะไรไม่ได้ · กู้คืนได้จากไอคอนในถาด → ปิดการแปลงปุ่ม", "Careful: changing left click may leave you unable to click · undo from the tray icon → turn remapping off");
            if (current == G6Button.Desktop && k != ActionKind.Default)
                hint = L.T("• ขณะหน้าต่าง " + L.AppName + " ถูกเลือกอยู่ ปุ่มนี้จะทำงานเป็น Win+D ตามเดิม (ในโปรแกรมอื่นทำงานตามที่ตั้ง)\n"
                         + "• การกด Win+D จากคีย์บอร์ดจะทำงานแบบใหม่ไปด้วย (โปรแกรมแยกไม่ได้ว่ามาจากเมาส์หรือคีย์บอร์ด)",
                           "• While the " + L.AppName + " window is active this button stays Win+D (other programs get the new action)\n"
                         + "• Win+D typed on the keyboard gets the new action too (the program cannot tell mouse and keyboard apart)");
            lblHint.Text = hint;
        }

        static string KeysPlaceholder { get { return L.T("(คลิกที่นี่แล้วกดคีย์ที่ต้องการ)", "(click here and press the keys)"); } }
        static string KeysTypingHint { get { return L.T("พิมพ์คีย์คั่นด้วย + เช่น Win+Shift+S หรือ Alt+F4 แล้วกดบันทึก\nชื่อคีย์: ", "Type keys separated by +, e.g. Win+Shift+S or Alt+F4, then Save\nKey names: ") + KeyCombo.Names; } }

        void SetTypingKeys(bool on)
        {
            typingKeys = on;
            txtKeys.ReadOnly = !on;
            txtKeys.Cursor = on ? Cursors.IBeam : Cursors.Hand;
            btnTypeKeys.Text = on ? L.T("กดคีย์จริง", "Press keys") : L.T("พิมพ์เอง", "Type it");
            if (on && txtKeys.Text == KeysPlaceholder) txtKeys.Text = "";
            if (!on && txtKeys.Text.Trim().Length == 0) txtKeys.Text = KeysPlaceholder;
            if (on) { txtKeys.Focus(); txtKeys.SelectAll(); }
            if (cboKind.SelectedItem != null) UpdateEditorFields();
        }

        void CaptureKey(object sender, KeyEventArgs e)
        {
            if (typingKeys) return;
            e.SuppressKeyPress = true;
            e.Handled = true;
            // Win is not a WinForms modifier: Shift then Win arrives as KeyData Shift|LWin → "Shift+Win".
            // Drop that trailing Win and put one Win in front, so Win+Shift shows as "Win+Shift", not "Win+Shift+Win".
            string s = string.Join("+", KeyCombo.Format(e.KeyData).Split('+').Where(p => p.Length > 0 && p != "Win"));
            bool win = (Native.GetKeyState(0x5B) & 0x8000) != 0 || (Native.GetKeyState(0x5C) & 0x8000) != 0;
            if (win) s = s.Length > 0 ? "Win+" + s : "Win";
            if (s.Length > 0) txtKeys.Text = s;
        }

        // wheel notches and the Win+D burst have no release, so hold mode cannot work there
        static bool CanHold(G6Button b)
        {
            return b != G6Button.WheelUp && b != G6Button.WheelDown && b != G6Button.Desktop;
        }

        void EditMacro()
        {
            var r = MacroDialog.Edit(this, ButtonName(current), CanHold(current), pendingMacro ?? new ButtonAction(ActionKind.Macro));
            if (r == null) return;
            pendingMacro = r;
            SaveCurrent();
            UpdateEditorFields();
        }

        void Browse()
        {
            using (var d = new OpenFileDialog { Title = L.T("เลือกโปรแกรมหรือไฟล์", "Choose a program or file"), Filter = L.T("ทุกไฟล์|*.*", "All files|*.*") })
                if (d.ShowDialog(this) == DialogResult.OK) txtPath.Text = d.FileName;
        }

        void SaveCurrent()
        {
            var k = ((KindItem)cboKind.SelectedItem).Kind;
            string value = null;
            if (k == ActionKind.Keys)
            {
                value = txtKeys.Text == KeysPlaceholder ? "" : txtKeys.Text.Trim();
                var bad = KeyCombo.Unknown(value);
                if (bad.Count > 0) { lblHint.Text = L.T("ไม่รู้จักชื่อคีย์: ", "Unknown key name: ") + string.Join(", ", bad) + L.T("\nชื่อคีย์: ", "\nKey names: ") + KeyCombo.Names; return; }
                if (KeyCombo.Parse(value).Count == 0) { lblHint.Text = typingKeys ? L.T("ยังไม่ได้พิมพ์คีย์ลัด", "No shortcut typed yet") : L.T("ยังไม่ได้กดคีย์ลัด", "No shortcut pressed yet"); return; }
            }
            if (k == ActionKind.Run) value = txtPath.Text.Trim();
            if (k == ActionKind.Text) value = txtText.Text;
            var action = new ButtonAction(k, value);
            if (k == ActionKind.Macro)
            {
                if (pendingMacro == null || pendingMacro.Steps == null || pendingMacro.Steps.Count == 0) { lblHint.Text = L.T("ยังไม่มีขั้นในมาโคร — กด \"แก้มาโคร…\"", "The macro has no steps — press \"Edit macro…\""); return; }
                action = pendingMacro.Clone();
            }
            editing.Set(current, action);
            Persist();
            lblHint.Text = L.T("บันทึกแล้ว ✓", "Saved ✓");
        }

        // --snapshot runs on a throw-away config: it must never reach the user's G6Tool.json
        public static bool NoSave;

        void Persist()
        {
            MacroPlayer.StopAll(); // a running macro may belong to a setting that just changed
            if (NoSave) { RefreshRows(); return; }
            try { config.Save(AppConfig.DefaultPath); }
            catch (Exception ex) { MessageBox.Show(this, L.T("บันทึกค่าไม่ได้: ", "Cannot save settings: ") + ex.Message, L.AppName); }
            WebButton.Apply(config);
            RefreshRows();
        }

        void RefreshRows()
        {
            var rule = EditingRule;
            foreach (var r in rows)
            {
                if (!r.Button.HasValue) { r.Detail = L.T("ทำงานในตัวเมาส์ (เปลี่ยนไม่ได้)", "Works inside the mouse (cannot change)"); continue; }
                var a = editing.Get(r.Button.Value);
                r.Detail = rule != null && a.Kind == ActionKind.Default
                    ? L.T("ตาม Profile 5: ", "Profile 5: ") + ActionRunner.Describe(config.Active.Get(r.Button.Value))
                    : ActionRunner.Describe(a);
            }
        }

        // ---------------- status / events ----------------

        void SetEnabled(bool on)
        {
            config.RemapEnabled = on;
            if (chkEnable.Checked != on) chkEnable.Checked = on;
            if (miEnable != null) miEnable.Checked = on;
            StyleToggle();
            Persist();
        }

        void OnRawButton(G6Button b, bool down, G6Mode mode)
        {
            view.Press(b, down);
            // what the mouse does now; the Web release goes to the action its press ran
            var a = b == G6Button.Web && !down && webHeld != null ? webHeld : config.Resolve(b, ForegroundApp.ExeName);
            if (b == G6Button.Web) webHeld = down ? a : null;
            if (b == G6Button.Web && !SnapHost.IsActive && config.RemapEnabled && a.Kind != ActionKind.Default)
            {
                // the Web button is only visible to Raw Input, so its action runs from here
                if (down) ActionRunner.Down(a); else ActionRunner.Up(a);
                if (down) lblLast.Text = L.T("กด: ", "Pressed: ") + ButtonName(b) + "  →  " + ActionRunner.Describe(a) + RuleNote(b);
                return;
            }
            // Explorer's browser launch is blocked whenever some program in profile 5 sets the
            // Web button, so in the other programs open the browser ourselves
            if (b == G6Button.Web && down && config.RemapEnabled && WebButton.Needed(config))
                WebButton.OpenBrowser();
            if (down && a.Kind == ActionKind.Default)
                lblLast.Text = L.T("กด: ", "Pressed: ") + ButtonName(b) + L.T(" (ค่าเดิม)", " (default)");
        }

        void OnRemapped(G6Button b, bool down, ButtonAction a)
        {
            view.Press(b, down);
            if (down) lblLast.Text = L.T("กด: ", "Pressed: ") + ButtonName(b) + "  →  " + ActionRunner.Describe(a) + RuleNote(b);
        }

        // " (ตั้งเฉพาะ ARCHICAD.exe)" when profile 5 used a program's override for this press
        string RuleNote(G6Button b)
        {
            if (!config.UsesApps) return "";
            var r = config.RuleFor(ForegroundApp.ExeName());
            return r != null && r.Get(b).Kind != ActionKind.Default ? L.T("  (ตั้งเฉพาะ ", "  (set for ") + r.Exe + ")" : "";
        }

        void UpdateStatus()
        {
            battery.Update(monitor.BluetoothPresent ? monitor.BluetoothPath : null);
            G6Mode mode = monitor.CurrentMode;
            string conn = monitor.ModeText;
            if (mode == G6Mode.Bluetooth && monitor.BluetoothPresent && !battery.Connected && battery.Note != null && battery.Percent == null && battery.NoDevice)
                conn = L.T("Bluetooth (ไม่ได้เชื่อมต่อ)", "Bluetooth (not connected)");
            lblConn.Text = L.T("การเชื่อมต่อ: ", "Connection: ") + conn;
            lblConn.ForeColor = mode == G6Mode.None ? Color.FromArgb(255, 120, 120) : Color.FromArgb(120, 230, 170);

            string batt;
            if (mode == G6Mode.Wired) batt = L.T("ชาร์จผ่านสาย", "charging by cable");
            else if (mode == G6Mode.Bluetooth) batt = battery.Percent.HasValue ? battery.Percent + "%" : battery.Note;
            else if (mode == G6Mode.Dongle) batt = battery.Percent.HasValue ? battery.Percent + L.T("% (ค่าล่าสุดจาก BT)", "% (last BT reading)") : L.T("ไม่รองรับใน 2.4G", "n/a on 2.4G");
            else batt = "—";
            lblBatt.Text = L.T("แบต: ", "Battery: ") + batt;
            string tip = "G6: " + conn + L.T(" · แบต ", " · battery ") + batt;
            tray.Text = tip.Length > 63 ? "G6: " + conn : tip;
        }

        // ---------------- startup / window ----------------

        static string StartupCommand { get { return "\"" + Application.ExecutablePath + "\" --tray"; } }

        static bool IsStartup()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && string.Equals(k.GetValue(RunName) as string, StartupCommand, StringComparison.OrdinalIgnoreCase);
        }

        void SetStartup(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(RunName, StartupCommand);
                else if (k.GetValue(RunName) != null) k.DeleteValue(RunName);
            }
            bool now = IsStartup();
            if (chkStartup.Checked != now) chkStartup.Checked = now;
            if (miStartup != null) miStartup.Checked = now;
        }

        public void ExitNow()
        {
            exiting = true;
            Close();
        }

        protected override void SetVisibleCore(bool value)
        {
            if (startHidden && value)
            {
                startHidden = false;
                if (!IsHandleCreated) CreateHandle();
                value = false;
            }
            base.SetVisibleCore(value);
        }

        public void ShowWindow()
        {
            startHidden = false;
            if (!ShowInTaskbar) ShowInTaskbar = true;
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
                Native.ShowWindow(Handle, Native.SW_RESTORE);
            }
            if (!Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(Bounds)))
            {
                var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
                Location = new Point(
                    wa.Left + Math.Max(0, (wa.Width - Width) / 2),
                    wa.Top + Math.Max(0, (wa.Height - Height) / 2));
            }
            BringToFront();
            Activate();
            Native.SetForegroundWindow(Handle);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == ShowMeMessage) ShowWindow();
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (!trayTipShown)
                {
                    tray.ShowBalloonTip(3000, L.AppName + L.T(" ยังทำงานอยู่", " is still running"), L.T("ปุ่มยังแปลงตามที่ตั้งไว้ · คลิกขวาที่ไอคอนเพื่อออก", "Buttons are still remapped · right-click the icon to exit"), ToolTipIcon.Info);
                    trayTipShown = true;
                }
                return;
            }
            MacroPlayer.StopAll();
            hook.Dispose();
            WebButton.Remove();
            toast.Dispose();
            monitor.Dispose();
            battery.Dispose();
            tray.Visible = false;
            tray.Dispose();
            base.OnFormClosing(e);
        }

        // ---------------- profiles ----------------

        Control BuildProfileBar()
        {
            var p = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = PanelBg, Padding = new Padding(14, 8, 14, 8) };
            p.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 10, BackColor = Bg });
            p.Controls.Add(new Label { Text = "Profile", ForeColor = Muted, AutoSize = true, Location = new Point(14, 13) });
            for (int i = 0; i < AppConfig.ProfileCount; i++)
            {
                int idx = i;
                var rb = new RadioButton
                {
                    Text = (i + 1).ToString(), Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat,
                    TextAlign = ContentAlignment.MiddleCenter, Size = new Size(52, 30), Location = new Point(90 + i * 58, 6),
                    Font = BoldFont, ForeColor = Text1, BackColor = Color.FromArgb(44, 48, 58), Cursor = Cursors.Hand
                };
                rb.FlatAppearance.BorderColor = Color.FromArgb(70, 76, 90);
                rb.FlatAppearance.CheckedBackColor = Accent;
                rb.CheckedChanged += (s, e) =>
                {
                    rb.ForeColor = rb.Checked ? Color.Black : Text1;
                    if (rb.Checked && !fillingProfiles) SelectProfile(idx, false);
                };
                profileButtons[i] = rb;
                p.Controls.Add(rb);
            }
            p.Controls.Add(new Label { Text = L.T("เลือกเลขไหน = ใช้อันนั้นกับทุกโปรแกรม", "Used in every program"), ForeColor = Muted, AutoSize = true, Location = new Point(384, 13) });

            Style(btnCopyTo, L.T("คัดลอกไปยัง…", "Copy to…")); btnCopyTo.Size = new Size(120, 28); btnCopyTo.Location = new Point(90, 44);
            Style(btnExport, "Export…"); btnExport.Size = new Size(90, 28); btnExport.Location = new Point(216, 44);
            Style(btnImport, "Import…"); btnImport.Size = new Size(90, 28); btnImport.Location = new Point(312, 44);
            btnCopyTo.Click += (s, e) => CopyProfile();
            btnExport.Click += (s, e) => ExportProfiles();
            btnImport.Click += (s, e) => ImportProfiles();
            p.Controls.AddRange(new Control[] { btnCopyTo, btnExport, btnImport });

            // profile 5 only: per-program row
            chkPerApp.Text = L.T("ใช้งานตามโปรแกรม", "Per program");
            chkPerApp.AutoSize = true;
            chkPerApp.ForeColor = Text1;
            chkPerApp.Location = new Point(14, 86);
            chkPerApp.CheckedChanged += (s, e) =>
            {
                if (fillingProfiles) return;
                config.Profiles[AppConfig.AppProfile].PerApp = chkPerApp.Checked;
                if (!chkPerApp.Checked) editingApp = null;
                Persist();
                UpdateAppRow();
                UpdateProfileChip();
                SelectButton(current);
            };
            cboApp.DropDownStyle = ComboBoxStyle.DropDownList;
            cboApp.FlatStyle = FlatStyle.Flat;
            cboApp.BackColor = Bg;
            cboApp.ForeColor = Text1;
            cboApp.Location = new Point(170, 84);
            cboApp.Width = 232;
            cboApp.SelectedIndexChanged += (s, e) =>
            {
                if (fillingProfiles) return;
                editingApp = cboApp.SelectedIndex <= 0 ? null : (string)cboApp.SelectedItem;
                RefreshRows();
                SelectButton(current);
            };
            Style(btnAddApp, L.T("เพิ่มโปรแกรม…", "Add program…")); btnAddApp.Size = new Size(120, 28); btnAddApp.Location = new Point(410, 83);
            Style(btnRemoveApp, L.T("ลบ", "Del")); btnRemoveApp.Size = new Size(56, 28); btnRemoveApp.Location = new Point(536, 83);
            btnAddApp.Click += (s, e) => AddApp();
            btnRemoveApp.Click += (s, e) => RemoveApp();
            lblAppHint.AutoSize = true;
            lblAppHint.ForeColor = Muted;
            lblAppHint.Location = new Point(170, 88);
            p.Controls.AddRange(new Control[] { chkPerApp, cboApp, btnAddApp, btnRemoveApp, lblAppHint });
            profileBar = p;
            FillProfiles();
            return p;
        }

        // show/hide and refill the profile 5 per-program row
        void UpdateAppRow()
        {
            bool p5 = config.ActiveProfile == AppConfig.AppProfile;
            var prof = config.Profiles[AppConfig.AppProfile];
            if (!p5) editingApp = null;
            if (editingApp != null && EditingRule == null) editingApp = null;
            profileBar.Height = p5 ? 136 : 92; // 124 clipped the row on the user's screen (bigger font metrics)
            chkPerApp.Visible = p5;
            lblAppHint.Visible = p5 && !prof.PerApp;
            cboApp.Visible = btnAddApp.Visible = btnRemoveApp.Visible = p5 && prof.PerApp;

            fillingProfiles = true;
            chkPerApp.Checked = prof.PerApp;
            cboApp.Items.Clear();
            cboApp.Items.Add(L.T("ค่าเริ่มต้นของ Profile 5 (ทุกโปรแกรม)", "Profile 5 default (all programs)"));
            if (prof.Apps != null) foreach (var r in prof.Apps) cboApp.Items.Add(r.Exe);
            cboApp.SelectedIndex = editingApp == null ? 0 : Math.Max(0, cboApp.Items.IndexOf(editingApp));
            fillingProfiles = false;

            btnRemoveApp.Enabled = editingApp != null;
            lblAppHint.Text = L.T("ติ๊กเพื่อตั้งปุ่มต่างกันในแต่ละโปรแกรม", "Tick to set buttons differently per program");
        }

        void AddApp()
        {
            string exe = ProgramPicker.Pick(this);
            if (string.IsNullOrEmpty(exe)) return;
            var prof = config.Profiles[AppConfig.AppProfile];
            var apps = prof.Apps == null ? new List<AppRule>() : prof.Apps.ToList();
            if (!apps.Any(r => string.Equals(r.Exe, exe, StringComparison.OrdinalIgnoreCase))) apps.Add(new AppRule(exe));
            prof.Apps = apps; // replace, the hook thread may be reading the old list
            editingApp = apps.First(r => string.Equals(r.Exe, exe, StringComparison.OrdinalIgnoreCase)).Exe;
            Persist();
            UpdateAppRow();
            SelectButton(current);
        }

        void RemoveApp()
        {
            if (editingApp == null) return;
            if (MessageBox.Show(this, L.T("ลบการตั้งปุ่มของ ", "Delete the button settings of ") + editingApp + " ?", L.AppName, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            var prof = config.Profiles[AppConfig.AppProfile];
            prof.Apps = prof.Apps.Where(r => !string.Equals(r.Exe, editingApp, StringComparison.OrdinalIgnoreCase)).ToList();
            editingApp = null;
            Persist();
            UpdateAppRow();
            SelectButton(current);
        }

        void FillProfiles()
        {
            fillingProfiles = true;
            for (int i = 0; i < profileButtons.Length; i++) profileButtons[i].Checked = i == config.ActiveProfile;
            fillingProfiles = false;
        }

        // switch the profile in use (and shown for editing)
        void SelectProfile(int index, bool notify)
        {
            config.ActiveProfile = index;
            FillProfiles();
            UpdateAppRow();
            WebButton.Apply(config);
            UpdateProfileChip();
            RefreshRows();
            SelectButton(current);
            if (notify) toast.Flash("Profile " + (index + 1));
            Persist();
        }

        void UpdateProfileChip()
        {
            lblProfile.Text = "Profile " + (config.ActiveProfile + 1) + (config.ActiveProfile == AppConfig.AppProfile && config.Active.PerApp ? L.T(" · ตามโปรแกรม", " · per program") : "");
            if (miProfiles != null) miProfiles.Text = lblProfile.Text;
        }

        // "next profile" button action: 1 → 2 → … → 5 → 1
        void CycleProfile()
        {
            SelectProfile((config.ActiveProfile + 1) % AppConfig.ProfileCount, true);
        }

        void CopyProfile()
        {
            var targets = CopyDialog.Pick(this, config.ActiveProfile);
            if (targets == null || targets.Count == 0) return;
            foreach (int t in targets) config.Profiles[t].CopyFrom(config.Active);
            Persist();
            lblHint.Text = L.T("คัดลอก Profile ", "Copied profile ") + (config.ActiveProfile + 1) + L.T(" ไปยัง Profile ", " to profile ") + string.Join(", ", targets.Select(t => t + 1)) + L.T(" แล้ว ✓", " ✓");
        }

        void ExportProfiles()
        {
            using (var d = new SaveFileDialog { Title = L.T("Export ค่าตั้งทั้ง 5 profile", "Export all 5 profiles"), Filter = "G6 profiles (*.json)|*.json", FileName = "G6-profiles.json" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { config.Save(d.FileName); lblHint.Text = L.T("Export แล้ว: ", "Exported: ") + d.FileName; }
                catch (Exception ex) { MessageBox.Show(this, L.T("Export ไม่ได้: ", "Export failed: ") + ex.Message, L.AppName); }
            }
        }

        void ImportProfiles()
        {
            using (var d = new OpenFileDialog { Title = L.T("Import ค่าตั้ง profile", "Import profiles"), Filter = "G6 profiles (*.json)|*.json" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (MessageBox.Show(this, L.T("แทนที่ค่าตั้งทั้ง 5 profile ด้วยค่าจากไฟล์นี้?", "Replace all 5 profiles with the ones in this file?"), L.AppName,
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                if (!config.ImportFrom(d.FileName)) { MessageBox.Show(this, L.T("อ่านไฟล์นี้ไม่ได้", "Cannot read this file"), L.AppName); return; }
                SelectProfile(config.ActiveProfile, false);
                lblHint.Text = L.T("Import แล้ว ✓", "Imported ✓");
            }
        }

        void FillTrayProfiles()
        {
            miProfiles.DropDownItems.Clear();
            miProfiles.Text = "Profile " + (config.ActiveProfile + 1);
            for (int i = 0; i < AppConfig.ProfileCount; i++)
            {
                int idx = i;
                miProfiles.DropDownItems.Add(new ToolStripMenuItem("Profile " + (i + 1), null, (s, e) => SelectProfile(idx, true))
                {
                    Checked = i == config.ActiveProfile
                });
            }
        }

        sealed class KindItem
        {
            public readonly ActionKind Kind;
            readonly string label;
            public KindItem(ActionKind k, string label = null) { Kind = k; this.label = label; }
            public override string ToString() { return label ?? ActionRunner.DisplayName(Kind); }
        }

        // one row of the button list
        sealed class RowItem : Control
        {
            public int Number { get; private set; }
            public readonly string Title;
            public G6Button? Button { get; private set; }
            string detail = "";
            bool selected;

            public RowItem(int number, string title, G6Button? button)
            {
                Number = number; Title = title; Button = button;
                Height = 38;
                Margin = new Padding(0, 0, 0, 4);
                DoubleBuffered = true;
                Cursor = button.HasValue ? Cursors.Hand : Cursors.Default;
            }

            public string Detail { get { return detail; } set { detail = value; Invalidate(); } }
            public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                bool locked = !Button.HasValue;
                using (var br = new SolidBrush(selected ? Color.FromArgb(36, 58, 76) : PanelBg)) g.FillRectangle(br, ClientRectangle);
                if (selected) using (var br = new SolidBrush(Accent)) g.FillRectangle(br, 0, 0, 4, Height);
                var c = new RectangleF(14, (Height - 22) / 2f, 22, 22);
                using (var br = new SolidBrush(locked ? Color.FromArgb(70, 74, 84) : Color.FromArgb(24, 28, 36))) g.FillEllipse(br, c);
                using (var pen = new Pen(locked ? Muted : Accent, 1.3f)) g.DrawEllipse(pen, c);
                var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                using (var f = new Font("Segoe UI", 8.5f, FontStyle.Bold)) g.DrawString(Number.ToString(), f, Brushes.White, c, center);
                var mid = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                using (var br = new SolidBrush(locked ? Muted : Text1))
                    g.DrawString(Title, BoldFont, br, new RectangleF(46, 0, Width * 0.42f, Height), mid);
                using (var br = new SolidBrush(locked ? Muted : Color.FromArgb(150, 220, 255)))
                    g.DrawString(detail, UiFont, br, new RectangleF(46 + Width * 0.42f, 0, Width * 0.58f - 56, Height), mid);
            }
        }
    }

    // program icon and the GAYRAY picture, embedded by build.ps1 (assets\gayray.jpg)
    internal static class AppIcon
    {
        public static Icon Make()
        {
            using (var s = typeof(AppIcon).Assembly.GetManifestResourceStream("G6Tool.g6.ico"))
                return new Icon(s);
        }

        public static Image Avatar()
        {
            using (var s = typeof(AppIcon).Assembly.GetManifestResourceStream("G6Tool.gayray.jpg"))
            using (var img = Image.FromStream(s))
                return new Bitmap(img);
        }

        // the picture cut to a circle, size x size, transparent outside
        public static Image Round(int size)
        {
            var bmp = new Bitmap(size, size);
            using (var src = Avatar())
            using (var g = Graphics.FromImage(bmp))
            using (var br = new TextureBrush(src))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                br.ScaleTransform((float)size / src.Width, (float)size / src.Height);
                g.FillEllipse(br, 0, 0, size - 1, size - 1);
            }
            return bmp;
        }
    }
}
