using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

#if !EMBEDDED_SNAP
[assembly: AssemblyTitle("Artimis-Snap")]
[assembly: AssemblyProduct("Artimis-Snap")]
[assembly: AssemblyVersion("1.6.0.0")]
[assembly: AssemblyFileVersion("1.6.0.0")]
[assembly: AssemblyInformationalVersion("1.6")]
#endif

namespace ArtimisSnap
{
    public static class SnapInfo
    {
        public const string AppVersion = "1.6";

        private static string GetSettingsFilePath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(Path.Combine(appData, "Artimis-Snap"), "last_save_dir.txt");
        }

        public static string GetLastSaveDir()
        {
            try
            {
                string settingsPath = GetSettingsFilePath();
                if (File.Exists(settingsPath))
                {
                    string saved = File.ReadAllText(settingsPath, System.Text.Encoding.UTF8).Trim();
                    if (!string.IsNullOrEmpty(saved) && Directory.Exists(saved))
                    {
                        return saved;
                    }
                }
            }
            catch { }

            string fallback = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Captures");
            try
            {
                if (!Directory.Exists(fallback)) Directory.CreateDirectory(fallback);
            }
            catch { }
            return fallback;
        }

        public static void SaveLastSaveDir(string filePath)
        {
            try
            {
                if (string.IsNullOrEmpty(filePath)) return;
                string dir = Path.GetDirectoryName(filePath);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;

                string settingsPath = GetSettingsFilePath();
                string settingsDir = Path.GetDirectoryName(settingsPath);
                if (!Directory.Exists(settingsDir)) Directory.CreateDirectory(settingsDir);
                File.WriteAllText(settingsPath, dir, System.Text.Encoding.UTF8);
            }
            catch { }
        }
    }

#if !EMBEDDED_SNAP
    public static class Program
    {
        public const string AppVersion = SnapInfo.AppVersion;
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        public static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool trayMode = false;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--tray", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(args[i], "-tray", StringComparison.OrdinalIgnoreCase))
                    {
                        trayMode = true;
                    }
                }
            }

            if (trayMode)
            {
                Application.Run(new TrayAppContext());
            }
            else
            {
                // Small delay so right-click context menu disappears before capturing
                System.Threading.Thread.Sleep(220);
                using (CaptureOverlayForm form = new CaptureOverlayForm())
                {
                    Application.Run(form);
                }
            }
        }
    }

    public class TrayAppContext : ApplicationContext
    {
        private NotifyIcon trayIcon;
        private HotkeyWindow hotkeyWindow;
        private bool isCapturing = false;
        private const int HOTKEY_ID = 9001;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public TrayAppContext()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem snapItem = new ToolStripMenuItem("Artimis-Snap v" + Program.AppVersion + " (Ctrl+Alt+S)");
            snapItem.Click += delegate { StartCapture(); };
            ToolStripMenuItem openFolderItem = new ToolStripMenuItem("Open Captures Folder");
            openFolderItem.Click += delegate { OpenCapturesFolder(); };
            ToolStripMenuItem exitItem = new ToolStripMenuItem("Exit");
            exitItem.Click += delegate { ExitApp(); };

            menu.Items.Add(snapItem);
            menu.Items.Add(openFolderItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            trayIcon = new NotifyIcon();
            trayIcon.Icon = CreateTrayIcon();
            trayIcon.Text = "Artimis-Snap v" + Program.AppVersion + " (Ctrl+Alt+S)";
            trayIcon.ContextMenuStrip = menu;
            trayIcon.Visible = true;
            trayIcon.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) StartCapture();
            };

            hotkeyWindow = new HotkeyWindow();
            hotkeyWindow.HotkeyPressed += delegate { StartCapture(); };
            RegisterHotKey(hotkeyWindow.Handle, HOTKEY_ID, MOD_CONTROL | MOD_ALT, (uint)Keys.S);
        }

        private Icon CreateTrayIcon()
        {
            Bitmap bmp = new Bitmap(32, 32);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(0, 120, 212)))
                {
                    g.FillEllipse(bg, 2, 2, 28, 28);
                }
                using (Pen p = new Pen(Color.White, 2.2f))
                {
                    g.DrawRectangle(p, 9, 9, 14, 14);
                }
            }
            IntPtr hIcon = bmp.GetHicon();
            Icon icon = Icon.FromHandle(hIcon);
            return icon;
        }

        private void StartCapture()
        {
            if (isCapturing) return;
            isCapturing = true;
            try
            {
                System.Threading.Thread.Sleep(150);
                using (CaptureOverlayForm form = new CaptureOverlayForm())
                {
                    form.ShowDialog();
                }
            }
            finally
            {
                isCapturing = false;
            }
        }

        private void OpenCapturesFolder()
        {
            string dir = SnapInfo.GetLastSaveDir();
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            System.Diagnostics.Process.Start("explorer.exe", dir);
        }

        private void ExitApp()
        {
            UnregisterHotKey(hotkeyWindow.Handle, HOTKEY_ID);
            trayIcon.Visible = false;
            trayIcon.Dispose();
            hotkeyWindow.DestroyHandle();
            Application.Exit();
        }

        private class HotkeyWindow : NativeWindow
        {
            public event EventHandler HotkeyPressed;
            private const int WM_HOTKEY = 0x0312;

            public HotkeyWindow()
            {
                CreateHandle(new CreateParams());
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_HOTKEY && HotkeyPressed != null)
                {
                    HotkeyPressed(this, EventArgs.Empty);
                }
                base.WndProc(ref m);
            }
        }
    }
#endif

    public enum CaptureMode
    {
        None,
        Region,
        Window
    }

    public enum EditTool
    {
        None,
        Select,
        Rect,
        Ellipse,
        Line,
        Arrow,
        Pen,
        Mosaic,
        Highlight,
        Text
    }

    public class AnnotationItem
    {
        public EditTool Tool;
        public Color Color;
        public float StrokeWidth;
        public Rectangle Rect;
        public Point Start;
        public Point End;
        public List<Point> Points;
        public string TextContent;
        public Font TextFont;
    }

    public class CaptureOverlayForm : Form
    {
        private Rectangle virtualBounds;
        private Bitmap screenBitmap;
        private List<Rectangle> windowRects;

        private bool hasSelection = false;
        private bool isSelecting = false;
        private Point selectStart;
        private Rectangle selectionRect = Rectangle.Empty;
        private Rectangle hoveredWindowRect = Rectangle.Empty;

        // Resize handles (0=TL,1=T,2=TR,3=R,4=BR,5=B,6=BL,7=L)
        private const int HandleSize = 8;
        private bool isResizing = false;
        private int resizeHandle = -1;
        private Rectangle resizeStartRect = Rectangle.Empty;
        private Point resizeStartPt = Point.Empty;

        // Custom inverted crosshair & magnifier (Region mode: before & during drag)
        private Point lastMousePos = Point.Empty;
        private bool hasMousePos = false;
        private bool isMouseOverModeBar = false;
        private Cursor blankCursor = null;
        private IntPtr blankCursorHandle = IntPtr.Zero;

        private CaptureMode captureMode = CaptureMode.Region;
        private Panel modeBarPanel;
        private List<ModeButtonInfo> modeButtons = new List<ModeButtonInfo>();
        private string hoveredModeKey = null;

        private class ModeButtonInfo
        {
            public Rectangle Bounds;
            public string Key;
            public string Label;
            public string Tooltip;
            public CaptureMode Mode;
            public bool IsClose;
        }

        private EditTool activeTool = EditTool.None;
        private Color activeColor = Color.FromArgb(232, 17, 35);
        private float activeStroke = 3f;
        private List<AnnotationItem> annotations = new List<AnnotationItem>();
        private bool isDrawing = false;
        private AnnotationItem currentItem = null;
        private AnnotationItem selectedAnnotation = null;
        private bool isMovingAnnotation = false;
        private bool isResizingAnnotation = false;
        private int annotationHandle = -1;
        private Point annotationDragStart = Point.Empty;
        private Rectangle annotationOrigRect = Rectangle.Empty;
        private Point annotationOrigStart = Point.Empty;
        private Point annotationOrigEnd = Point.Empty;
        private List<Point> annotationOrigPoints = null;
        private bool annotationDragMoved = false;
        private bool clickedAlreadySelectedText = false;

        private TextBox inlineTextBox = null;
        private Point pendingTextPoint = Point.Empty;
        private AnnotationItem editingTextItem = null;
        private Rectangle inlineTextRect = Rectangle.Empty;
        private Font inlineTextFont = null;
        private Color inlineTextColor = Color.FromArgb(232, 17, 35);
        private Timer caretTimer = null;
        private bool caretVisible = true;
        private bool isSelectingInlineText = false;
        private int inlineTextAnchor = 0;
        private bool isMovingInlineText = false;
        private Point inlineTextMoveStartMouse = Point.Empty;
        private Point inlineTextMoveOrigPoint = Point.Empty;
        private const int TextPadX = 8;
        private const int TextPadY = 6;
        private const int TextBorderHitTol = 5;

        private struct TextLineSpan
        {
            public string LineText;
            public int StartIndex;
            public int EndIndex;
        }
        private float activeFontSize = 14f;
        private ComboBox fontSizeBox;
        private bool updatingFontSizeBox = false;
        private const int ESC_HOTKEY_ID = 9002;
        private const int WM_HOTKEY = 0x0312;
        private bool escHotkeyRegistered = false;

        private Panel toolbarPanel;
        private List<ToolButtonInfo> toolButtons = new List<ToolButtonInfo>();
        private Button colorPickerBtn;
        private ContextMenuStrip colorMenu;

        private class ToolButtonInfo
        {
            public Rectangle Bounds;
            public string Key;
            public string Tooltip;
            public EditTool Tool;
            public bool IsAction;
        }

        private ToolTip toolTip = new ToolTip();
        private string hoveredToolKey = null;

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr lpdwProcessId);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        private const int DWMWA_CLOAKED = 14;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        public CaptureOverlayForm()
        {
            virtualBounds = SystemInformation.VirtualScreen;
            CaptureScreen();
            CollectVisibleWindows();

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = virtualBounds;
            TopMost = true;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            KeyPreview = true;
            InitBlankCursor();
            SyncOverlayCursor();

            BuildModeBar();
            BuildToolbar();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Bounds = virtualBounds;
            PositionModeBar();
            lastMousePos = PointToClient(Cursor.Position);
            hasMousePos = true;
            isMouseOverModeBar = modeBarPanel.Bounds.Contains(lastMousePos);
            SyncOverlayCursor();
            Activate();
            BringToFront();
            Focus();
            Invalidate();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ForceForegroundFocus();
            RegisterEscHotkey();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            UnregisterEscHotkey();
            base.OnFormClosed(e);
        }

        private void ForceForegroundFocus()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                uint curThread = GetCurrentThreadId();
                uint fgThread = (fg != IntPtr.Zero) ? GetWindowThreadProcessId(fg, IntPtr.Zero) : 0;
                bool attached = false;
                if (fgThread != 0 && fgThread != curThread)
                {
                    attached = AttachThreadInput(fgThread, curThread, true);
                }
                SetForegroundWindow(Handle);
                Activate();
                BringToFront();
                Focus();
                if (attached)
                {
                    AttachThreadInput(fgThread, curThread, false);
                }
            }
            catch { }
        }

        private void RegisterEscHotkey()
        {
            if (!escHotkeyRegistered && IsHandleCreated)
            {
                try
                {
                    escHotkeyRegistered = RegisterHotKey(Handle, ESC_HOTKEY_ID, 0, (uint)Keys.Escape);
                }
                catch
                {
                    escHotkeyRegistered = false;
                }
            }
        }

        private void UnregisterEscHotkey()
        {
            if (escHotkeyRegistered && IsHandleCreated)
            {
                try { UnregisterHotKey(Handle, ESC_HOTKEY_ID); } catch { }
                escHotkeyRegistered = false;
            }
        }

        private void HandleEscapeAction()
        {
            if (colorMenu != null && colorMenu.Visible)
            {
                colorMenu.Close();
                return;
            }
            if (fontSizeBox != null && fontSizeBox.DroppedDown)
            {
                fontSizeBox.DroppedDown = false;
                if (inlineTextBox != null) inlineTextBox.Focus();
                else Focus();
                return;
            }
            if (fontSizeBox != null && fontSizeBox.Focused)
            {
                SyncFontSizeBoxDisplay();
                if (inlineTextBox != null) inlineTextBox.Focus();
                else Focus();
                return;
            }
            if (inlineTextBox != null)
            {
                CancelInlineText();
                return;
            }
            Close();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == ESC_HOTKEY_ID)
            {
                HandleEscapeAction();
                return;
            }
            base.WndProc(ref m);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                HandleEscapeAction();
                return true;
            }
            if (keyData == Keys.Tab || keyData == (Keys.Tab | Keys.Shift))
            {
                if (inlineTextBox == null &&
                    (fontSizeBox == null || !fontSizeBox.Focused) &&
                    (colorMenu == null || !colorMenu.Visible))
                {
                    ToggleCaptureMode();
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void InitBlankCursor()
        {
            try
            {
                using (Bitmap bmp = new Bitmap(1, 1, PixelFormat.Format32bppArgb))
                {
                    bmp.SetPixel(0, 0, Color.FromArgb(0, 0, 0, 0));
                    blankCursorHandle = bmp.GetHicon();
                    blankCursor = new Cursor(blankCursorHandle);
                }
            }
            catch
            {
                blankCursor = null;
                blankCursorHandle = IntPtr.Zero;
            }
        }

        private bool ShouldShowAimAssist()
        {
            return !hasSelection && captureMode == CaptureMode.Region && !isMouseOverModeBar && hasMousePos;
        }

        private void SyncOverlayCursor()
        {
            if (!hasSelection && captureMode == CaptureMode.Region)
            {
                Cursor want = (blankCursor != null) ? blankCursor : Cursors.Cross;
                if (Cursor != want) Cursor = want;
            }
            else if (!hasSelection)
            {
                if (Cursor != Cursors.Default) Cursor = Cursors.Default;
            }
        }

        private void CaptureScreen()
        {
            screenBitmap = new Bitmap(virtualBounds.Width, virtualBounds.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(screenBitmap))
            {
                g.CopyFromScreen(virtualBounds.Left, virtualBounds.Top, 0, 0, virtualBounds.Size, CopyPixelOperation.SourceCopy);
            }
        }

        private void CollectVisibleWindows()
        {
            windowRects = new List<Rectangle>();
            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (!IsWindowVisible(hWnd) || IsIconic(hWnd)) return true;
                if (GetWindowTextLength(hWnd) == 0) return true;
                int exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
                if ((exStyle & WS_EX_TOOLWINDOW) != 0) return true;

                try
                {
                    int cloaked = 0;
                    if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out cloaked, sizeof(int)) == 0 && cloaked != 0)
                        return true;
                }
                catch { }

                RECT r = new RECT();
                bool gotRect = false;
                try
                {
                    if (DwmGetWindowAttribute(hWnd, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(RECT))) == 0)
                        gotRect = true;
                }
                catch { }

                if (!gotRect)
                {
                    if (!GetWindowRect(hWnd, out r)) return true;
                }

                Rectangle rect = new Rectangle(
                    r.Left - virtualBounds.Left,
                    r.Top - virtualBounds.Top,
                    r.Right - r.Left,
                    r.Bottom - r.Top);

                rect.Intersect(new Rectangle(0, 0, virtualBounds.Width, virtualBounds.Height));
                if (rect.Width > 20 && rect.Height > 20)
                {
                    windowRects.Add(rect);
                }
                return true;
            }, IntPtr.Zero);
        }

        private void BuildModeBar()
        {
            modeBarPanel = new DoubleBufferedPanel();
            modeBarPanel.Visible = false;
            modeBarPanel.Height = 48;
            modeBarPanel.BackColor = Color.Transparent;

            int x = 10;
            int y = 6;
            int gap = 6;
            int versionBadgeWidth = 42;
            x += versionBadgeWidth + 10;

            ModeButtonInfo regionBtn = new ModeButtonInfo();
            regionBtn.Bounds = new Rectangle(x, y, 140, 36);
            regionBtn.Key = "region";
            regionBtn.Label = "ลากครอบพื้นที่";
            regionBtn.Tooltip = "โหมดลากเมาส์ครอบพื้นที่ (Tab หรือคลิกขวาเพื่อสลับก่อนเลือกภาพ)";
            regionBtn.Mode = CaptureMode.Region;
            regionBtn.IsClose = false;
            modeButtons.Add(regionBtn);
            x += 140 + gap;

            ModeButtonInfo windowBtn = new ModeButtonInfo();
            windowBtn.Bounds = new Rectangle(x, y, 135, 36);
            windowBtn.Key = "window";
            windowBtn.Label = "แคปหน้าต่าง";
            windowBtn.Tooltip = "โหมดคลิกเลือกหน้าต่างโปรแกรม (Tab หรือคลิกขวาเพื่อสลับก่อนเลือกภาพ)";
            windowBtn.Mode = CaptureMode.Window;
            windowBtn.IsClose = false;
            modeButtons.Add(windowBtn);
            x += 135 + 12;

            ModeButtonInfo closeBtn = new ModeButtonInfo();
            closeBtn.Bounds = new Rectangle(x, y, 34, 36);
            closeBtn.Key = "close";
            closeBtn.Label = "";
            closeBtn.Tooltip = "ยกเลิก (Esc)";
            closeBtn.Mode = CaptureMode.None;
            closeBtn.IsClose = true;
            modeButtons.Add(closeBtn);
            x += 34 + 10;

            modeBarPanel.Width = x;
            modeBarPanel.Paint += ModeBarPanel_Paint;
            modeBarPanel.MouseEnter += delegate { isMouseOverModeBar = true; Invalidate(); };
            modeBarPanel.MouseMove += ModeBarPanel_MouseMove;
            modeBarPanel.MouseLeave += delegate { isMouseOverModeBar = false; hoveredModeKey = null; modeBarPanel.Invalidate(); Invalidate(); };
            modeBarPanel.MouseDown += ModeBarPanel_MouseDown;

            Controls.Add(modeBarPanel);
        }

        private void PositionModeBar()
        {
            Screen scr = Screen.FromPoint(Cursor.Position);
            int screenLeft = scr.Bounds.Left - virtualBounds.Left;
            int screenTop = scr.Bounds.Top - virtualBounds.Top;
            int mx = screenLeft + (scr.Bounds.Width - modeBarPanel.Width) / 2;
            int my = screenTop + 16;

            modeBarPanel.Location = new Point(mx, my);
            modeBarPanel.Visible = true;
            modeBarPanel.BringToFront();
        }

        private void ModeBarPanel_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle bgRect = new Rectangle(1, 1, modeBarPanel.Width - 3, modeBarPanel.Height - 3);
            using (GraphicsPath path = RoundedRect(bgRect, 10))
            {
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(248, 232, 232, 235)))
                {
                    g.FillPath(bg, path);
                }
                using (Pen border = new Pen(Color.FromArgb(165, 165, 170), 1f))
                {
                    g.DrawPath(border, path);
                }
            }

            // Version label on the left of the mode bar
            Rectangle verRect = new Rectangle(10, 6, 42, 36);
            using (Font vf = new Font("Segoe UI", 8.5f, FontStyle.Bold))
            using (SolidBrush vb = new SolidBrush(Color.FromArgb(110, 110, 118)))
            using (StringFormat vsf = new StringFormat())
            {
                vsf.Alignment = StringAlignment.Center;
                vsf.LineAlignment = StringAlignment.Center;
                g.DrawString("v" + SnapInfo.AppVersion, vf, vb, verRect, vsf);
            }
            using (Pen vDivPen = new Pen(Color.FromArgb(175, 175, 180), 1f))
            {
                g.DrawLine(vDivPen, verRect.Right + 4, 10, verRect.Right + 4, modeBarPanel.Height - 11);
            }

            foreach (ModeButtonInfo btn in modeButtons)
            {
                bool isActive = (!btn.IsClose && captureMode == btn.Mode);
                bool isHover = (hoveredModeKey == btn.Key);

                if (isActive || isHover)
                {
                    using (GraphicsPath hp = RoundedRect(btn.Bounds, 6))
                    {
                        Color fill = isActive ? Color.FromArgb(55, 0, 120, 212) : Color.FromArgb(205, 205, 210);
                        using (SolidBrush hb = new SolidBrush(fill))
                        {
                            g.FillPath(hb, hp);
                        }
                        if (isActive)
                        {
                            using (Pen ap = new Pen(Color.FromArgb(0, 120, 212), 1.4f))
                            {
                                g.DrawPath(ap, hp);
                            }
                        }
                    }
                }

                Color fg = isActive ? Color.FromArgb(0, 95, 184) : Color.FromArgb(40, 40, 45);
                if (btn.Key == "region")
                {
                    int ix = btn.Bounds.Left + 11;
                    int iy = btn.Bounds.Top + 10;
                    using (Pen p = new Pen(fg, 1.6f))
                    {
                        p.DashStyle = DashStyle.Dash;
                        g.DrawRectangle(p, ix, iy, 14, 14);
                    }
                    using (Pen pPlus = new Pen(fg, 1.8f))
                    {
                        pPlus.StartCap = LineCap.Round;
                        pPlus.EndCap = LineCap.Round;
                        g.DrawLine(pPlus, ix + 7, iy + 3, ix + 7, iy + 11);
                        g.DrawLine(pPlus, ix + 3, iy + 7, ix + 11, iy + 7);
                    }
                    using (Font f = new Font("Tahoma", 9.5f, FontStyle.Bold))
                    using (SolidBrush b = new SolidBrush(fg))
                    using (StringFormat sf = new StringFormat())
                    {
                        sf.Alignment = StringAlignment.Near;
                        sf.LineAlignment = StringAlignment.Center;
                        g.DrawString(btn.Label, f, b, new RectangleF(ix + 21, btn.Bounds.Top, btn.Bounds.Width - 34, btn.Bounds.Height), sf);
                    }
                }
                else if (btn.Key == "window")
                {
                    int ix = btn.Bounds.Left + 11;
                    int iy = btn.Bounds.Top + 10;
                    using (Pen p = new Pen(fg, 1.6f))
                    {
                        g.DrawRectangle(p, ix, iy, 16, 14);
                        g.DrawLine(p, ix, iy + 4, ix + 16, iy + 4);
                    }
                    using (SolidBrush tb = new SolidBrush(fg))
                    {
                        g.FillRectangle(tb, ix, iy, 16, 4);
                    }
                    using (Font f = new Font("Tahoma", 9.5f, FontStyle.Bold))
                    using (SolidBrush b = new SolidBrush(fg))
                    using (StringFormat sf = new StringFormat())
                    {
                        sf.Alignment = StringAlignment.Near;
                        sf.LineAlignment = StringAlignment.Center;
                        g.DrawString(btn.Label, f, b, new RectangleF(ix + 23, btn.Bounds.Top, btn.Bounds.Width - 36, btn.Bounds.Height), sf);
                    }
                }
                else if (btn.Key == "close")
                {
                    int divX = btn.Bounds.Left - 6;
                    using (Pen divPen = new Pen(Color.FromArgb(175, 175, 180), 1f))
                    {
                        g.DrawLine(divPen, divX, 10, divX, modeBarPanel.Height - 11);
                    }
                    int cx = btn.Bounds.Left + btn.Bounds.Width / 2;
                    int cy = btn.Bounds.Top + btn.Bounds.Height / 2;
                    using (Pen rp = new Pen(Color.FromArgb(210, 40, 40), 2.0f))
                    {
                        rp.StartCap = LineCap.Round;
                        rp.EndCap = LineCap.Round;
                        g.DrawLine(rp, cx - 5, cy - 5, cx + 5, cy + 5);
                        g.DrawLine(rp, cx + 5, cy - 5, cx - 5, cy + 5);
                    }
                }
            }
        }

        private void ModeBarPanel_MouseMove(object sender, MouseEventArgs e)
        {
            string found = null;
            string tip = null;
            foreach (ModeButtonInfo btn in modeButtons)
            {
                if (btn.Bounds.Contains(e.Location))
                {
                    found = btn.Key;
                    tip = btn.Tooltip;
                    break;
                }
            }
            if (found != hoveredModeKey)
            {
                hoveredModeKey = found;
                modeBarPanel.Cursor = (found != null) ? Cursors.Hand : Cursors.Default;
                toolTip.SetToolTip(modeBarPanel, tip != null ? tip : "");
                modeBarPanel.Invalidate();
            }
        }

        private void ModeBarPanel_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && !hasSelection)
            {
                ToggleCaptureMode();
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            foreach (ModeButtonInfo btn in modeButtons)
            {
                if (btn.Bounds.Contains(e.Location))
                {
                    if (btn.IsClose)
                    {
                        Close();
                    }
                    else
                    {
                        SetCaptureMode(btn.Mode);
                    }
                    break;
                }
            }
        }

        private Rectangle FindWindowRectAt(Point pt)
        {
            foreach (Rectangle wr in windowRects)
            {
                if (wr.Contains(pt))
                {
                    return wr;
                }
            }
            return Rectangle.Empty;
        }

        private void ToggleCaptureMode()
        {
            SetCaptureMode(captureMode == CaptureMode.Region ? CaptureMode.Window : CaptureMode.Region);
        }

        private void SetCaptureMode(CaptureMode mode)
        {
            captureMode = mode;
            CommitInlineText();
            isResizing = false;
            resizeHandle = -1;
            hasSelection = false;
            isSelecting = false;
            isDrawing = false;
            currentItem = null;
            isMovingAnnotation = false;
            isResizingAnnotation = false;
            annotationHandle = -1;
            selectionRect = Rectangle.Empty;
            hoveredWindowRect = Rectangle.Empty;
            annotations.Clear();
            ClearAnnotationSelection();
            activeTool = EditTool.None;
            toolbarPanel.Visible = false;
            lastMousePos = PointToClient(Cursor.Position);
            hasMousePos = true;
            isMouseOverModeBar = modeBarPanel.Bounds.Contains(lastMousePos);
            if (captureMode == CaptureMode.Window && !isMouseOverModeBar)
            {
                hoveredWindowRect = FindWindowRectAt(lastMousePos);
            }
            SyncOverlayCursor();
            modeBarPanel.Invalidate();
            Invalidate();
        }

        private void BuildToolbar()
        {
            toolbarPanel = new DoubleBufferedPanel();
            toolbarPanel.Visible = false;
            toolbarPanel.Height = 46;
            toolbarPanel.BackColor = Color.Transparent;

            int x = 10;
            int btnSize = 34;
            int gap = 4;
            int y = 6;

            AddToolBtn(ref x, y, btnSize, gap, "select", "เลือก / ย้าย / แก้ไข (Select)", EditTool.Select, false);
            AddToolBtn(ref x, y, btnSize, gap, "rect", "สี่เหลี่ยม (Rectangle)", EditTool.Rect, false);
            AddToolBtn(ref x, y, btnSize, gap, "ellipse", "วงกลม (Circle/Ellipse)", EditTool.Ellipse, false);
            AddToolBtn(ref x, y, btnSize, gap, "line", "เส้นตรง (Line) — กด Shift ค้างเพื่อล็อกแนวตรง", EditTool.Line, false);
            AddToolBtn(ref x, y, btnSize, gap, "arrow", "ลูกศร (Arrow)", EditTool.Arrow, false);
            AddToolBtn(ref x, y, btnSize, gap, "pen", "วาดอิสระ (Pen)", EditTool.Pen, false);
            AddToolBtn(ref x, y, btnSize, gap, "mosaic", "เบลอ/โมเสก (Mosaic)", EditTool.Mosaic, false);
            AddToolBtn(ref x, y, btnSize, gap, "highlight", "ไฮไลท์กรอบโปร่งแสง (Highlight)", EditTool.Highlight, false);
            AddToolBtn(ref x, y, btnSize, gap, "text", "พิมพ์ข้อความ (Text)", EditTool.Text, false);

            fontSizeBox = new ComboBox();
            fontSizeBox.DropDownStyle = ComboBoxStyle.DropDown;
            fontSizeBox.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            fontSizeBox.Items.AddRange(new object[] { "10", "12", "14", "16", "18", "20", "24", "28", "36", "48", "64", "72" });
            fontSizeBox.Text = ((int)activeFontSize).ToString();
            fontSizeBox.Size = new Size(52, 24);
            fontSizeBox.Location = new Point(x + 2, y + 5);
            fontSizeBox.IntegralHeight = false;
            fontSizeBox.MaxDropDownItems = 10;
            toolTip.SetToolTip(fontSizeBox, "ขนาดตัวอักษร (8-120)");
            fontSizeBox.SelectedIndexChanged += delegate
            {
                if (updatingFontSizeBox) return;
                ApplyFontSizeFromBox();
                if (inlineTextBox != null) inlineTextBox.Focus();
                else Focus();
            };
            fontSizeBox.KeyDown += delegate(object s, KeyEventArgs ke)
            {
                if (ke.KeyCode == Keys.Enter)
                {
                    ke.SuppressKeyPress = true;
                    ApplyFontSizeFromBox();
                    if (inlineTextBox != null) inlineTextBox.Focus();
                    else Focus();
                }
                else if (ke.KeyCode == Keys.Escape)
                {
                    ke.SuppressKeyPress = true;
                    SyncFontSizeBoxDisplay();
                    if (inlineTextBox != null) inlineTextBox.Focus();
                    else Focus();
                }
            };
            fontSizeBox.Leave += delegate
            {
                ApplyFontSizeFromBox();
            };
            toolbarPanel.Controls.Add(fontSizeBox);
            x += 58;

            colorPickerBtn = new Button();
            colorPickerBtn.FlatStyle = FlatStyle.Flat;
            colorPickerBtn.FlatAppearance.BorderSize = 1;
            colorPickerBtn.FlatAppearance.BorderColor = Color.FromArgb(180, 180, 180);
            colorPickerBtn.BackColor = activeColor;
            colorPickerBtn.Size = new Size(22, 22);
            colorPickerBtn.Location = new Point(x + 4, y + 6);
            colorPickerBtn.Cursor = Cursors.Hand;
            colorPickerBtn.Click += delegate
            {
                colorMenu.Show(colorPickerBtn, new Point(0, colorPickerBtn.Height + 4));
            };
            toolbarPanel.Controls.Add(colorPickerBtn);
            x += 32;
            x += 10;

            AddToolBtn(ref x, y, btnSize, gap, "delete", "ลบรายการที่เลือก (Delete)", EditTool.None, true);
            AddToolBtn(ref x, y, btnSize, gap, "undo", "ย้อนกลับ (Ctrl+Z)", EditTool.None, true);
            AddToolBtn(ref x, y, btnSize, gap, "save", "บันทึกรูปภาพ (Ctrl+S)", EditTool.None, true);
            AddToolBtn(ref x, y, btnSize, gap, "cancel", "ยกเลิก (Esc)", EditTool.None, true);
            AddToolBtn(ref x, y, btnSize, gap, "copy", "คัดลอกลงคลิปบอร์ด (Enter / Ctrl+C)", EditTool.None, true);

            toolbarPanel.Width = x + 8;

            toolbarPanel.Paint += ToolbarPanel_Paint;
            toolbarPanel.MouseMove += ToolbarPanel_MouseMove;
            toolbarPanel.MouseLeave += delegate { hoveredToolKey = null; toolbarPanel.Invalidate(); };
            toolbarPanel.MouseDown += ToolbarPanel_MouseDown;

            BuildColorMenu();
            Controls.Add(toolbarPanel);
        }

        private void AddToolBtn(ref int x, int y, int size, int gap, string key, string tip, EditTool tool, bool isAction)
        {
            ToolButtonInfo info = new ToolButtonInfo();
            info.Bounds = new Rectangle(x, y, size, size);
            info.Key = key;
            info.Tooltip = tip;
            info.Tool = tool;
            info.IsAction = isAction;
            toolButtons.Add(info);
            x += size + gap;
        }

        private void BuildColorMenu()
        {
            colorMenu = new ContextMenuStrip();
            AddColorMenuItem("สีแดง (Red)", Color.FromArgb(232, 17, 35));
            AddColorMenuItem("สีน้ำเงิน (Blue)", Color.FromArgb(0, 120, 212));
            AddColorMenuItem("สีเขียว (Green)", Color.FromArgb(16, 124, 16));
            AddColorMenuItem("สีเหลือง (Yellow)", Color.FromArgb(255, 185, 0));
            AddColorMenuItem("สีดำ (Black)", Color.Black);
            AddColorMenuItem("สีขาว (White)", Color.White);
            colorMenu.Items.Add(new ToolStripSeparator());
            AddStrokeMenuItem("เส้นบาง (2px)", 2f);
            AddStrokeMenuItem("เส้นกลาง (3px)", 3f);
            AddStrokeMenuItem("เส้นหนา (6px)", 6f);
        }

        private void AddColorMenuItem(string label, Color c)
        {
            Bitmap swatch = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(swatch))
            {
                g.Clear(c);
                g.DrawRectangle(Pens.Gray, 0, 0, 15, 15);
            }
            ToolStripMenuItem item = new ToolStripMenuItem(label, swatch);
            item.Click += delegate
            {
                activeColor = c;
                colorPickerBtn.BackColor = c;
                if (toolbarPanel != null) toolbarPanel.Invalidate();
                if (inlineTextBox != null)
                {
                    inlineTextColor = c;
                    inlineTextBox.Focus();
                    Invalidate();
                }
                else if (selectedAnnotation != null && selectedAnnotation.Tool != EditTool.Mosaic)
                {
                    selectedAnnotation.Color = c;
                    Invalidate();
                }
            };
            colorMenu.Items.Add(item);
        }

        private void AddStrokeMenuItem(string label, float width)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(label);
            item.Click += delegate
            {
                activeStroke = width;
                if (selectedAnnotation != null && selectedAnnotation.Tool != EditTool.Mosaic && selectedAnnotation.Tool != EditTool.Highlight && selectedAnnotation.Tool != EditTool.Text)
                {
                    selectedAnnotation.StrokeWidth = width;
                    Invalidate();
                }
            };
            colorMenu.Items.Add(item);
        }

        private void SyncFontSizeBoxDisplay()
        {
            if (fontSizeBox == null) return;
            updatingFontSizeBox = true;
            try
            {
                fontSizeBox.Text = ((int)Math.Round(activeFontSize)).ToString();
            }
            finally
            {
                updatingFontSizeBox = false;
            }
        }

        private void ApplyFontSizeFromBox()
        {
            if (fontSizeBox == null) return;
            float val;
            if (float.TryParse(fontSizeBox.Text.Trim(), out val))
            {
                ApplyFontSize(val);
            }
            else
            {
                SyncFontSizeBoxDisplay();
            }
        }

        private void ApplyFontSize(float size)
        {
            if (size < 8f) size = 8f;
            if (size > 120f) size = 120f;
            activeFontSize = size;
            SyncFontSizeBoxDisplay();

            if (inlineTextBox != null)
            {
                Font oldFont = inlineTextFont;
                inlineTextFont = new Font("Tahoma", activeFontSize, FontStyle.Bold);
                if (oldFont != null) oldFont.Dispose();
                Invalidate();
            }
            else if (selectedAnnotation != null && selectedAnnotation.Tool == EditTool.Text)
            {
                Font oldFont = selectedAnnotation.TextFont;
                selectedAnnotation.TextFont = new Font("Tahoma", activeFontSize, FontStyle.Bold);
                if (oldFont != null) oldFont.Dispose();
                selectedAnnotation.Rect = GetTextAnnotationBounds(selectedAnnotation);
                Invalidate();
            }
        }

        private void PositionToolbar()
        {
            int margin = 10;
            int tx = selectionRect.Right - toolbarPanel.Width;
            if (tx < selectionRect.Left) tx = selectionRect.Left;
            if (tx + toolbarPanel.Width > Width - margin) tx = Width - toolbarPanel.Width - margin;
            if (tx < margin) tx = margin;

            int ty = selectionRect.Bottom + 10;
            if (ty + toolbarPanel.Height > Height - margin)
            {
                ty = selectionRect.Top - toolbarPanel.Height - 10;
                if (ty < margin)
                {
                    ty = selectionRect.Bottom - toolbarPanel.Height - 10;
                }
            }

            toolbarPanel.Location = new Point(tx, ty);
            toolbarPanel.Visible = true;
            toolbarPanel.BringToFront();
        }

        private void ToolbarPanel_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle bgRect = new Rectangle(1, 1, toolbarPanel.Width - 3, toolbarPanel.Height - 3);
            using (GraphicsPath path = RoundedRect(bgRect, 10))
            {
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(245, 224, 224, 224)))
                {
                    g.FillPath(bg, path);
                }
                using (Pen border = new Pen(Color.FromArgb(180, 180, 180), 1f))
                {
                    g.DrawPath(border, path);
                }
            }

            ToolButtonInfo delBtn = toolButtons.Find(delegate(ToolButtonInfo b) { return b.Key == "delete"; });
            if (delBtn != null)
            {
                int divX = delBtn.Bounds.Left - 6;
                using (Pen divPen = new Pen(Color.FromArgb(175, 175, 175), 1f))
                {
                    g.DrawLine(divPen, divX, 10, divX, toolbarPanel.Height - 11);
                }
            }

            foreach (ToolButtonInfo btn in toolButtons)
            {
                bool isActive = (!btn.IsAction && activeTool == btn.Tool);
                bool isHover = (hoveredToolKey == btn.Key);
                if (btn.Key == "delete" && selectedAnnotation == null)
                {
                    isHover = false;
                }

                if (isActive || isHover)
                {
                    using (GraphicsPath hp = RoundedRect(btn.Bounds, 6))
                    {
                        Color fill = isActive ? Color.FromArgb(40, 0, 120, 212) : Color.FromArgb(200, 200, 200);
                        using (SolidBrush hb = new SolidBrush(fill))
                        {
                            g.FillPath(hb, hp);
                        }
                        if (isActive)
                        {
                            using (Pen ap = new Pen(Color.FromArgb(0, 120, 212), 1.4f))
                            {
                                g.DrawPath(ap, hp);
                            }
                        }
                    }
                }

                DrawToolIcon(g, btn.Key, btn.Bounds, isActive);
            }
        }

        private void DrawToolIcon(Graphics g, string key, Rectangle r, bool isActive)
        {
            Color iconColor = isActive ? Color.FromArgb(0, 100, 190) : Color.FromArgb(45, 45, 45);
            int cx = r.Left + r.Width / 2;
            int cy = r.Top + r.Height / 2;

            using (Pen p = new Pen(iconColor, 1.7f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;

                if (key == "select")
                {
                    Point[] ptr = new Point[] {
                        new Point(cx - 5, cy - 8),
                        new Point(cx - 5, cy + 7),
                        new Point(cx - 1, cy + 3),
                        new Point(cx + 2, cy + 9),
                        new Point(cx + 5, cy + 8),
                        new Point(cx + 2, cy + 2),
                        new Point(cx + 7, cy + 2)
                    };
                    g.DrawPolygon(p, ptr);
                }
                else if (key == "rect")
                {
                    g.DrawRectangle(p, cx - 8, cy - 7, 16, 14);
                }
                else if (key == "ellipse")
                {
                    g.DrawEllipse(p, cx - 8, cy - 8, 16, 16);
                }
                else if (key == "line")
                {
                    g.DrawLine(p, cx - 7, cy + 7, cx + 7, cy - 7);
                }
                else if (key == "arrow")
                {
                    g.DrawLine(p, cx - 7, cy + 7, cx + 7, cy - 7);
                    g.DrawLine(p, cx + 1, cy - 7, cx + 7, cy - 7);
                    g.DrawLine(p, cx + 7, cy - 1, cx + 7, cy - 7);
                }
                else if (key == "pen")
                {
                    Point[] pts = new Point[] {
                        new Point(cx - 7, cy + 7),
                        new Point(cx - 5, cy + 2),
                        new Point(cx + 4, cy - 7),
                        new Point(cx + 8, cy - 3),
                        new Point(cx - 1, cy + 6)
                    };
                    g.DrawPolygon(p, pts);
                }
                else if (key == "mosaic")
                {
                    Rectangle mr = new Rectangle(cx - 7, cy - 7, 14, 14);
                    g.DrawRectangle(p, mr);
                    g.DrawLine(p, mr.Left, mr.Top + 7, mr.Left + 7, mr.Top);
                    g.DrawLine(p, mr.Left, mr.Bottom, mr.Right, mr.Top);
                    g.DrawLine(p, mr.Left + 7, mr.Bottom, mr.Right, mr.Top + 7);
                }
                else if (key == "highlight")
                {
                    Rectangle hr = new Rectangle(cx - 7, cy - 6, 14, 12);
                    using (SolidBrush hfill = new SolidBrush(Color.FromArgb(120, activeColor.R, activeColor.G, activeColor.B)))
                    {
                        g.FillRectangle(hfill, hr);
                    }
                    g.DrawRectangle(p, hr);
                }
                else if (key == "text")
                {
                    using (Font f = new Font("Segoe UI", 13f, FontStyle.Bold))
                    using (SolidBrush b = new SolidBrush(iconColor))
                    {
                        StringFormat sf = new StringFormat();
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        g.DrawString("T", f, b, new RectangleF(r.Left, r.Top + 1, r.Width, r.Height), sf);
                    }
                }
                else if (key == "delete")
                {
                    Color delColor = (selectedAnnotation != null) ? Color.FromArgb(45, 45, 45) : Color.FromArgb(165, 165, 165);
                    using (Pen dp = new Pen(delColor, 1.6f))
                    {
                        dp.StartCap = LineCap.Round;
                        dp.EndCap = LineCap.Round;
                        dp.LineJoin = LineJoin.Round;
                        g.DrawLine(dp, cx - 3, cy - 8, cx + 3, cy - 8);
                        g.DrawLine(dp, cx - 3, cy - 8, cx - 3, cy - 5);
                        g.DrawLine(dp, cx + 3, cy - 8, cx + 3, cy - 5);
                        g.DrawLine(dp, cx - 7, cy - 5, cx + 7, cy - 5);
                        Point[] can = new Point[] {
                            new Point(cx - 5, cy - 5),
                            new Point(cx - 4, cy + 7),
                            new Point(cx + 4, cy + 7),
                            new Point(cx + 5, cy - 5)
                        };
                        g.DrawLines(dp, can);
                        g.DrawLine(dp, cx - 2, cy - 2, cx - 2, cy + 4);
                        g.DrawLine(dp, cx + 2, cy - 2, cx + 2, cy + 4);
                    }
                }
                else if (key == "undo")
                {
                    g.DrawArc(p, cx - 6, cy - 4, 12, 11, -90, 210);
                    g.DrawLine(p, cx - 2, cy - 7, cx - 6, cy - 4);
                    g.DrawLine(p, cx - 2, cy - 1, cx - 6, cy - 4);
                }
                else if (key == "save")
                {
                    g.DrawLine(p, cx, cy - 7, cx, cy + 4);
                    g.DrawLine(p, cx - 5, cy - 1, cx, cy + 4);
                    g.DrawLine(p, cx + 5, cy - 1, cx, cy + 4);
                    g.DrawLine(p, cx - 7, cy + 7, cx + 7, cy + 7);
                }
                else if (key == "cancel")
                {
                    using (Pen rp = new Pen(Color.FromArgb(210, 40, 40), 2.0f))
                    {
                        rp.StartCap = LineCap.Round;
                        rp.EndCap = LineCap.Round;
                        g.DrawLine(rp, cx - 6, cy - 6, cx + 6, cy + 6);
                        g.DrawLine(rp, cx + 6, cy - 6, cx - 6, cy + 6);
                    }
                }
                else if (key == "copy")
                {
                    using (Pen bp = new Pen(Color.FromArgb(0, 120, 212), 2.2f))
                    {
                        bp.StartCap = LineCap.Round;
                        bp.EndCap = LineCap.Round;
                        bp.LineJoin = LineJoin.Round;
                        g.DrawLine(bp, cx - 7, cy + 1, cx - 2, cy + 6);
                        g.DrawLine(bp, cx - 2, cy + 6, cx + 7, cy - 5);
                    }
                }
            }
        }

        private void ToolbarPanel_MouseMove(object sender, MouseEventArgs e)
        {
            string found = null;
            string tip = null;
            foreach (ToolButtonInfo btn in toolButtons)
            {
                if (btn.Bounds.Contains(e.Location))
                {
                    found = btn.Key;
                    tip = btn.Tooltip;
                    break;
                }
            }
            bool canHoverHand = (found != null && !(found == "delete" && selectedAnnotation == null));
            Cursor wantCursor = canHoverHand ? Cursors.Hand : Cursors.Default;
            if (toolbarPanel.Cursor != wantCursor) toolbarPanel.Cursor = wantCursor;
            if (found != hoveredToolKey)
            {
                hoveredToolKey = found;
                if (tip != null) toolTip.SetToolTip(toolbarPanel, tip);
                else toolTip.SetToolTip(toolbarPanel, "");
                toolbarPanel.Invalidate();
            }
        }

        private void ToolbarPanel_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            foreach (ToolButtonInfo btn in toolButtons)
            {
                if (btn.Bounds.Contains(e.Location))
                {
                    CommitInlineText();
                    if (!btn.IsAction)
                    {
                        activeTool = (activeTool == btn.Tool) ? EditTool.None : btn.Tool;
                        if (activeTool != EditTool.Select && activeTool != EditTool.None)
                        {
                            ClearAnnotationSelection();
                        }
                        Cursor = (activeTool == EditTool.Text) ? Cursors.IBeam :
                                 (activeTool == EditTool.Select || activeTool == EditTool.None) ? Cursors.Default : Cursors.Cross;
                        toolbarPanel.Invalidate();
                        Invalidate();
                    }
                    else
                    {
                        if (btn.Key == "delete") DeleteSelectedAnnotation();
                        else if (btn.Key == "undo") UndoLast();
                        else if (btn.Key == "save") SaveToFile();
                        else if (btn.Key == "cancel") Close();
                        else if (btn.Key == "copy") CopyToClipboardAndClose();
                    }
                    break;
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (inlineTextBox != null)
            {
                if (e.Button == MouseButtons.Left)
                {
                    if (IsOnTextBorder(inlineTextRect, e.Location))
                    {
                        isMovingInlineText = true;
                        inlineTextMoveStartMouse = e.Location;
                        inlineTextMoveOrigPoint = pendingTextPoint;
                        inlineTextBox.Focus();
                        UpdateHoverCursor(e.Location);
                        return;
                    }
                    if (inlineTextRect.Contains(e.Location))
                    {
                        int idx = HitTestTextCharIndex(inlineTextBox.Text, inlineTextFont, pendingTextPoint, e.Location);
                        if ((ModifierKeys & Keys.Shift) == Keys.Shift)
                        {
                            inlineTextBox.SelectionStart = Math.Min(inlineTextAnchor, idx);
                            inlineTextBox.SelectionLength = Math.Abs(idx - inlineTextAnchor);
                        }
                        else
                        {
                            inlineTextAnchor = idx;
                            inlineTextBox.SelectionStart = idx;
                            inlineTextBox.SelectionLength = 0;
                        }
                        isSelectingInlineText = true;
                        inlineTextBox.Focus();
                        caretVisible = true;
                        Invalidate();
                        return;
                    }
                }
                CommitInlineText();
                if (e.Button == MouseButtons.Left) return;
            }

            if (e.Button == MouseButtons.Right)
            {
                if (hasSelection)
                {
                    CommitInlineText();
                    isResizing = false;
                    resizeHandle = -1;
                    hasSelection = false;
                    selectionRect = Rectangle.Empty;
                    annotations.Clear();
                    ClearAnnotationSelection();
                    activeTool = EditTool.None;
                    toolbarPanel.Visible = false;
                    lastMousePos = e.Location;
                    hasMousePos = true;
                    SyncOverlayCursor();
                    Invalidate();
                }
                else
                {
                    ToggleCaptureMode();
                }
                return;
            }

            if (e.Button == MouseButtons.Middle)
            {
                if (hasSelection)
                {
                    CommitInlineText();
                    CopyToClipboardAndClose();
                }
                else if (captureMode == CaptureMode.Window)
                {
                    if (hoveredWindowRect.IsEmpty)
                        hoveredWindowRect = FindWindowRectAt(e.Location);
                    if (!hoveredWindowRect.IsEmpty)
                    {
                        selectionRect = hoveredWindowRect;
                        hasSelection = true;
                        CopyToClipboardAndClose();
                    }
                }
                return;
            }

            if (e.Button != MouseButtons.Left) return;

            if (!hasSelection)
            {
                if (captureMode == CaptureMode.None) return;
                if (captureMode == CaptureMode.Region)
                {
                    isSelecting = true;
                    selectStart = e.Location;
                    selectionRect = new Rectangle(e.X, e.Y, 0, 0);
                    Invalidate();
                }
                else if (captureMode == CaptureMode.Window)
                {
                    if (!hoveredWindowRect.IsEmpty)
                    {
                        selectionRect = hoveredWindowRect;
                        hasSelection = true;
                        Cursor = Cursors.Default;
                        PositionToolbar();
                        Invalidate();
                    }
                }
            }
            else if (CanResizeSelection() && HitTestHandle(e.Location) >= 0)
            {
                isResizing = true;
                resizeHandle = HitTestHandle(e.Location);
                resizeStartRect = selectionRect;
                resizeStartPt = e.Location;
                toolbarPanel.Visible = false;
            }
            else if (activeTool == EditTool.Select || activeTool == EditTool.None)
            {
                if (selectedAnnotation != null)
                {
                    int ah = HitTestAnnotationHandle(selectedAnnotation, e.Location);
                    if (ah >= 0)
                    {
                        isResizingAnnotation = true;
                        annotationHandle = ah;
                        annotationDragStart = e.Location;
                        annotationOrigRect = selectedAnnotation.Rect;
                        annotationOrigStart = selectedAnnotation.Start;
                        annotationOrigEnd = selectedAnnotation.End;
                        return;
                    }
                }

                AnnotationItem hit = HitTestAnnotation(e.Location);
                if (hit != null)
                {
                    if (activeTool == EditTool.None) activeTool = EditTool.Select;
                    if (hit.Tool == EditTool.Text)
                    {
                        Rectangle tb = GetTextAnnotationBounds(hit);
                        if (hit == selectedAnnotation && !IsOnTextBorder(tb, e.Location))
                        {
                            ClearAnnotationSelection();
                            StartInlineText(hit.Start, hit, e.Location);
                            isSelectingInlineText = true;
                            return;
                        }
                        selectedAnnotation = hit;
                        if (hit.TextFont != null)
                        {
                            activeFontSize = hit.TextFont.Size;
                            SyncFontSizeBoxDisplay();
                        }
                        if (IsOnTextBorder(tb, e.Location))
                        {
                            isMovingAnnotation = true;
                            annotationDragMoved = false;
                            annotationDragStart = e.Location;
                            annotationOrigRect = tb;
                            annotationOrigStart = hit.Start;
                            annotationOrigEnd = hit.End;
                            annotationOrigPoints = null;
                        }
                        UpdateHoverCursor(e.Location);
                        toolbarPanel.Invalidate();
                        Invalidate();
                        return;
                    }

                    clickedAlreadySelectedText = false;
                    selectedAnnotation = hit;
                    isMovingAnnotation = true;
                    annotationDragMoved = false;
                    annotationDragStart = e.Location;
                    annotationOrigRect = hit.Rect;
                    annotationOrigStart = hit.Start;
                    annotationOrigEnd = hit.End;
                    annotationOrigPoints = (hit.Tool == EditTool.Pen && hit.Points != null)
                        ? new List<Point>(hit.Points)
                        : null;
                    UpdateHoverCursor(e.Location);
                    toolbarPanel.Invalidate();
                    Invalidate();
                }
                else
                {
                    if (selectedAnnotation != null)
                    {
                        ClearAnnotationSelection();
                        Invalidate();
                    }
                }
            }
            else if (activeTool != EditTool.None && selectionRect.Contains(e.Location))
            {
                if (activeTool == EditTool.Text)
                {
                    CommitInlineText();
                    AnnotationItem hitItem = null;
                    for (int i = annotations.Count - 1; i >= 0; i--)
                    {
                        AnnotationItem item = annotations[i];
                        if (item.Tool == EditTool.Text && GetTextAnnotationBounds(item).Contains(e.Location))
                        {
                            hitItem = item;
                            break;
                        }
                    }
                    if (hitItem != null)
                    {
                        StartInlineText(hitItem.Start, hitItem, e.Location);
                        isSelectingInlineText = true;
                    }
                    else
                    {
                        StartInlineText(e.Location, null, null);
                    }
                    return;
                }

                isDrawing = true;
                currentItem = new AnnotationItem();
                currentItem.Tool = activeTool;
                currentItem.Color = activeColor;
                currentItem.StrokeWidth = activeStroke;
                currentItem.Start = e.Location;
                currentItem.End = e.Location;
                currentItem.Rect = new Rectangle(e.X, e.Y, 0, 0);
                if (activeTool == EditTool.Pen)
                {
                    currentItem.Points = new List<Point>();
                    currentItem.Points.Add(e.Location);
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            lastMousePos = e.Location;
            hasMousePos = true;
            if (isMouseOverModeBar) isMouseOverModeBar = false;

            if (!hasSelection)
            {
                if (captureMode == CaptureMode.Region)
                {
                    SyncOverlayCursor();
                    if (isSelecting)
                    {
                        selectionRect = NormalizeRect(selectStart, e.Location);
                    }
                    Invalidate();
                }
                else if (captureMode == CaptureMode.Window)
                {
                    Rectangle foundWin = FindWindowRectAt(e.Location);
                    if (foundWin != hoveredWindowRect)
                    {
                        hoveredWindowRect = foundWin;
                        Invalidate();
                    }
                }
            }
            else if (isMovingInlineText && inlineTextBox != null)
            {
                int dx = e.X - inlineTextMoveStartMouse.X;
                int dy = e.Y - inlineTextMoveStartMouse.Y;
                int newX = inlineTextMoveOrigPoint.X + dx;
                int newY = inlineTextMoveOrigPoint.Y + dy;
                int boxW = Math.Min(selectionRect.Width, inlineTextRect.Width);
                int boxH = Math.Min(selectionRect.Height, inlineTextRect.Height);
                int minX = selectionRect.Left + TextPadX;
                int maxX = Math.Max(minX, selectionRect.Right - boxW + TextPadX);
                int minY = selectionRect.Top + TextPadY;
                int maxY = Math.Max(minY, selectionRect.Bottom - boxH + TextPadY);
                newX = Math.Max(minX, Math.Min(maxX, newX));
                newY = Math.Max(minY, Math.Min(maxY, newY));
                pendingTextPoint = new Point(newX, newY);
                inlineTextBox.Location = pendingTextPoint;
                Invalidate();
            }
            else if (isSelectingInlineText && inlineTextBox != null)
            {
                int curIdx = HitTestTextCharIndex(inlineTextBox.Text, inlineTextFont, pendingTextPoint, e.Location);
                inlineTextBox.SelectionStart = Math.Min(inlineTextAnchor, curIdx);
                inlineTextBox.SelectionLength = Math.Abs(curIdx - inlineTextAnchor);
                caretVisible = true;
                Invalidate();
            }
            else if (isResizing)
            {
                ApplyResize(e.Location);
                Invalidate();
            }
            else if (isResizingAnnotation && selectedAnnotation != null)
            {
                ApplyAnnotationResize(e.Location);
                Invalidate();
            }
            else if (isMovingAnnotation && selectedAnnotation != null)
            {
                ApplyAnnotationMove(e.Location);
                Invalidate();
            }
            else if (!isDrawing)
            {
                UpdateHoverCursor(e.Location);
            }
            else if (isDrawing && currentItem != null)
            {
                Point clamped = ClampPoint(e.Location, selectionRect);
                if ((currentItem.Tool == EditTool.Line || currentItem.Tool == EditTool.Arrow) && (ModifierKeys & Keys.Shift) == Keys.Shift)
                {
                    clamped = ClampPoint(SnapLineEndpoint(currentItem.Start, clamped), selectionRect);
                }
                currentItem.End = clamped;
                currentItem.Rect = NormalizeRect(currentItem.Start, clamped);
                if (currentItem.Tool == EditTool.Pen && currentItem.Points != null)
                {
                    currentItem.Points.Add(clamped);
                }
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;

            if (isMovingInlineText)
            {
                isMovingInlineText = false;
                if (inlineTextBox != null) inlineTextBox.Focus();
                UpdateHoverCursor(e.Location);
                Invalidate();
                return;
            }

            if (isSelectingInlineText)
            {
                isSelectingInlineText = false;
                if (inlineTextBox != null) inlineTextBox.Focus();
                return;
            }

            if (isResizingAnnotation)
            {
                isResizingAnnotation = false;
                annotationHandle = -1;
                UpdateHoverCursor(e.Location);
                Invalidate();
                return;
            }

            if (isMovingAnnotation)
            {
                isMovingAnnotation = false;
                annotationOrigPoints = null;
                if (clickedAlreadySelectedText && !annotationDragMoved && selectedAnnotation != null && selectedAnnotation.Tool == EditTool.Text)
                {
                    AnnotationItem target = selectedAnnotation;
                    ClearAnnotationSelection();
                    StartInlineText(target.Start, target);
                    return;
                }
                clickedAlreadySelectedText = false;
                UpdateHoverCursor(e.Location);
                Invalidate();
                return;
            }

            if (isResizing)
            {
                isResizing = false;
                resizeHandle = -1;
                if (selectionRect.Width < 8 || selectionRect.Height < 8)
                {
                    selectionRect = resizeStartRect;
                }
                PositionToolbar();
                UpdateHoverCursor(e.Location);
                Invalidate();
                return;
            }

            if (!hasSelection && captureMode == CaptureMode.Region && isSelecting)
            {
                isSelecting = false;
                if (selectionRect.Width < 8 || selectionRect.Height < 8)
                {
                    selectionRect = Rectangle.Empty;
                    Invalidate();
                    return;
                }
                hasSelection = true;
                UpdateHoverCursor(e.Location);
                PositionToolbar();
                Invalidate();
            }
            else if (isDrawing && currentItem != null)
            {
                isDrawing = false;
                bool valid = (currentItem.Tool == EditTool.Pen && currentItem.Points.Count > 1) ||
                             ((currentItem.Tool == EditTool.Arrow || currentItem.Tool == EditTool.Line) && currentItem.Start != currentItem.End) ||
                             (currentItem.Rect.Width > 3 || currentItem.Rect.Height > 3);
                if (valid)
                {
                    annotations.Add(currentItem);
                }
                currentItem = null;
                Invalidate();
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left || !hasSelection) return;

            if (inlineTextBox != null)
            {
                if (inlineTextRect.Contains(e.Location) && !IsOnTextBorder(inlineTextRect, e.Location))
                {
                    int idx = HitTestTextCharIndex(inlineTextBox.Text, inlineTextFont, pendingTextPoint, e.Location);
                    int s, len;
                    SelectWordAt(inlineTextBox.Text, idx, out s, out len);
                    inlineTextBox.SelectionStart = s;
                    inlineTextBox.SelectionLength = len;
                    inlineTextAnchor = s;
                    caretVisible = true;
                    inlineTextBox.Focus();
                    Invalidate();
                }
                return;
            }

            if (activeTool != EditTool.Select && activeTool != EditTool.None && activeTool != EditTool.Text) return;

            for (int i = annotations.Count - 1; i >= 0; i--)
            {
                AnnotationItem item = annotations[i];
                if (item.Tool == EditTool.Text && GetTextAnnotationBounds(item).Contains(e.Location))
                {
                    isMovingAnnotation = false;
                    annotationOrigPoints = null;
                    ClearAnnotationSelection();
                    StartInlineText(item.Start, item, e.Location);
                    return;
                }
            }
        }

        private static StringFormat CreateTextStringFormat()
        {
            StringFormat sf = new StringFormat(StringFormat.GenericTypographic);
            sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
            return sf;
        }

        private static List<TextLineSpan> GetTextLinesWithOffsets(string text)
        {
            List<TextLineSpan> lines = new List<TextLineSpan>();
            if (text == null) text = "";
            int lineStart = 0;
            int i = 0;
            while (i < text.Length)
            {
                char ch = text[i];
                if (ch == '\r' || ch == '\n')
                {
                    TextLineSpan span = new TextLineSpan();
                    span.LineText = text.Substring(lineStart, i - lineStart);
                    span.StartIndex = lineStart;
                    span.EndIndex = i;
                    lines.Add(span);

                    if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i += 2;
                    }
                    else
                    {
                        i += 1;
                    }
                    lineStart = i;
                }
                else
                {
                    i++;
                }
            }
            TextLineSpan last = new TextLineSpan();
            last.LineText = text.Substring(lineStart, text.Length - lineStart);
            last.StartIndex = lineStart;
            last.EndIndex = text.Length;
            lines.Add(last);
            return lines;
        }

        private static float GetTextLineHeight(Graphics g, Font font, StringFormat sf)
        {
            return Math.Max(font.GetHeight(g), g.MeasureString("Ag", font, new PointF(0, 0), sf).Height);
        }

        private static float MeasureSubstringWidth(Graphics g, string lineText, int length, Font font, StringFormat sf)
        {
            if (string.IsNullOrEmpty(lineText) || length <= 0) return 0f;
            int len = Math.Min(length, lineText.Length);
            return g.MeasureString(lineText.Substring(0, len), font, new PointF(0, 0), sf).Width;
        }

        private static bool IsOnTextBorder(Rectangle box, Point pt)
        {
            if (box.IsEmpty) return false;
            return IsNearRectBorder(box, pt, TextBorderHitTol);
        }

        private int HitTestTextCharIndex(string text, Font font, Point origin, Point clickPt)
        {
            if (string.IsNullOrEmpty(text) || font == null) return 0;
            List<TextLineSpan> lines = GetTextLinesWithOffsets(text);
            using (Graphics g = CreateGraphics())
            using (StringFormat sf = CreateTextStringFormat())
            {
                float lineH = GetTextLineHeight(g, font, sf);
                int lineIdx = (int)Math.Floor((clickPt.Y - origin.Y) / lineH);
                if (lineIdx < 0) lineIdx = 0;
                if (lineIdx >= lines.Count) lineIdx = lines.Count - 1;

                TextLineSpan span = lines[lineIdx];
                string lineStr = span.LineText;
                if (lineStr.Length == 0) return span.StartIndex;

                float relX = clickPt.X - origin.X;
                if (relX <= 0f) return span.StartIndex;

                int[] clusters = System.Globalization.StringInfo.ParseCombiningCharacters(lineStr);
                List<int> stops = new List<int>(clusters.Length + 1);
                for (int k = 0; k < clusters.Length; k++) stops.Add(clusters[k]);
                stops.Add(lineStr.Length);

                for (int k = 0; k < stops.Count - 1; k++)
                {
                    float w0 = MeasureSubstringWidth(g, lineStr, stops[k], font, sf);
                    float w1 = MeasureSubstringWidth(g, lineStr, stops[k + 1], font, sf);
                    if (relX < (w0 + w1) * 0.5f)
                    {
                        return span.StartIndex + stops[k];
                    }
                }
                return span.StartIndex + lineStr.Length;
            }
        }

        private static bool IsWordChar(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_' ||
                   System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark;
        }

        private static void SelectWordAt(string text, int index, out int start, out int length)
        {
            start = 0;
            length = 0;
            if (string.IsNullOrEmpty(text)) return;

            int pos = Math.Max(0, Math.Min(text.Length - 1, index));
            if (index >= text.Length) pos = text.Length - 1;
            if (text[pos] == '\r' || text[pos] == '\n')
            {
                if (pos > 0 && text[pos - 1] != '\r' && text[pos - 1] != '\n') pos--;
                else { start = index; length = 0; return; }
            }

            if (char.IsWhiteSpace(text[pos]))
            {
                int l = pos;
                int r = pos + 1;
                while (l > 0 && char.IsWhiteSpace(text[l - 1]) && text[l - 1] != '\r' && text[l - 1] != '\n') l--;
                while (r < text.Length && char.IsWhiteSpace(text[r]) && text[r] != '\r' && text[r] != '\n') r++;
                start = l;
                length = r - l;
            }
            else if (IsWordChar(text[pos]))
            {
                int l = pos;
                int r = pos + 1;
                while (l > 0 && IsWordChar(text[l - 1])) l--;
                while (r < text.Length && IsWordChar(text[r])) r++;
                start = l;
                length = r - l;
            }
            else
            {
                start = pos;
                length = 1;
            }
        }

        private Rectangle GetTextAnnotationBounds(AnnotationItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.TextContent) || item.TextFont == null)
                return Rectangle.Empty;
            List<TextLineSpan> lines = GetTextLinesWithOffsets(item.TextContent);
            using (Graphics g = CreateGraphics())
            using (StringFormat sf = CreateTextStringFormat())
            {
                float lineH = GetTextLineHeight(g, item.TextFont, sf);
                float maxW = 0f;
                foreach (TextLineSpan span in lines)
                {
                    float lw = MeasureSubstringWidth(g, span.LineText, span.LineText.Length, item.TextFont, sf);
                    if (lw > maxW) maxW = lw;
                }
                float totalH = lines.Count * lineH;
                int w = Math.Max(28, (int)Math.Ceiling(maxW) + TextPadX * 2);
                int h = Math.Max(20, (int)Math.Ceiling(totalH) + TextPadY * 2);
                Rectangle bounds = new Rectangle(item.Start.X - TextPadX, item.Start.Y - TextPadY, w, h);
                item.Rect = bounds;
                return bounds;
            }
        }

        private void StartInlineText(Point loc)
        {
            StartInlineText(loc, null, null);
        }

        private void StartInlineText(Point loc, AnnotationItem existingItem)
        {
            StartInlineText(loc, existingItem, null);
        }

        private void StartInlineText(Point loc, AnnotationItem existingItem, Point? clickPoint)
        {
            CleanupInlineText();

            editingTextItem = existingItem;
            pendingTextPoint = (existingItem != null) ? existingItem.Start : loc;
            inlineTextColor = (existingItem != null) ? existingItem.Color : activeColor;
            if (existingItem != null && existingItem.TextFont != null)
            {
                activeFontSize = existingItem.TextFont.Size;
                SyncFontSizeBoxDisplay();
                inlineTextFont = (Font)existingItem.TextFont.Clone();
            }
            else
            {
                inlineTextFont = new Font("Tahoma", activeFontSize, FontStyle.Bold);
            }

            inlineTextBox = new TextBox();
            inlineTextBox.Multiline = true;
            inlineTextBox.AcceptsReturn = true;
            inlineTextBox.WordWrap = false;
            inlineTextBox.ShortcutsEnabled = true;
            inlineTextBox.BorderStyle = BorderStyle.None;
            inlineTextBox.Location = pendingTextPoint;
            inlineTextBox.Size = new Size(300, 120);
            inlineTextBox.Region = new Region(Rectangle.Empty);

            if (existingItem != null)
            {
                string loaded = existingItem.TextContent != null ? existingItem.TextContent : "";
                loaded = loaded.Replace("\r\n", "\n").Replace("\n", "\r\n");
                inlineTextBox.Text = loaded;
                if (clickPoint.HasValue)
                {
                    int idx = HitTestTextCharIndex(inlineTextBox.Text, inlineTextFont, pendingTextPoint, clickPoint.Value);
                    inlineTextBox.SelectionStart = idx;
                    inlineTextBox.SelectionLength = 0;
                    inlineTextAnchor = idx;
                }
                else
                {
                    inlineTextBox.SelectionStart = inlineTextBox.Text.Length;
                    inlineTextBox.SelectionLength = 0;
                    inlineTextAnchor = inlineTextBox.Text.Length;
                }
            }
            else
            {
                inlineTextAnchor = 0;
            }

            inlineTextBox.TextChanged += delegate
            {
                caretVisible = true;
                Invalidate();
            };
            inlineTextBox.KeyDown += delegate(object s, KeyEventArgs ke)
            {
                if (ke.Control && ke.KeyCode == Keys.Enter)
                {
                    ke.SuppressKeyPress = true;
                    ke.Handled = true;
                    CommitInlineText();
                    return;
                }
                if (ke.KeyCode == Keys.Escape)
                {
                    ke.SuppressKeyPress = true;
                    ke.Handled = true;
                    CancelInlineText();
                    return;
                }
                if (ke.Control && ke.KeyCode == Keys.A)
                {
                    ke.SuppressKeyPress = true;
                    ke.Handled = true;
                    inlineTextBox.SelectAll();
                    caretVisible = true;
                    Invalidate();
                    return;
                }
                caretVisible = true;
                if (IsHandleCreated)
                {
                    BeginInvoke(new MethodInvoker(delegate
                    {
                        if (inlineTextBox != null)
                        {
                            caretVisible = true;
                            Invalidate();
                        }
                    }));
                }
            };
            inlineTextBox.KeyUp += delegate
            {
                caretVisible = true;
                Invalidate();
            };

            caretVisible = true;
            caretTimer = new Timer();
            caretTimer.Interval = 500;
            caretTimer.Tick += delegate
            {
                caretVisible = !caretVisible;
                Invalidate();
            };
            caretTimer.Start();

            Controls.Add(inlineTextBox);
            inlineTextBox.Focus();
            Invalidate();
        }

        private void CommitInlineText()
        {
            if (inlineTextBox == null) return;
            string raw = inlineTextBox.Text != null ? inlineTextBox.Text.TrimEnd('\r', '\n') : "";
            if (raw.Trim().Length > 0)
            {
                if (editingTextItem != null)
                {
                    editingTextItem.TextContent = raw;
                    editingTextItem.Color = inlineTextColor;
                    editingTextItem.Start = pendingTextPoint;
                    Font oldFont = editingTextItem.TextFont;
                    editingTextItem.TextFont = (Font)inlineTextFont.Clone();
                    if (oldFont != null) oldFont.Dispose();
                    editingTextItem.Rect = GetTextAnnotationBounds(editingTextItem);
                }
                else
                {
                    AnnotationItem item = new AnnotationItem();
                    item.Tool = EditTool.Text;
                    item.Color = inlineTextColor;
                    item.Start = pendingTextPoint;
                    item.TextContent = raw;
                    item.TextFont = (Font)inlineTextFont.Clone();
                    item.Rect = GetTextAnnotationBounds(item);
                    annotations.Add(item);
                }
            }
            else if (editingTextItem != null)
            {
                annotations.Remove(editingTextItem);
                if (editingTextItem.TextFont != null) editingTextItem.TextFont.Dispose();
            }
            CleanupInlineText();
            Invalidate();
        }

        private void CancelInlineText()
        {
            if (inlineTextBox == null) return;
            CleanupInlineText();
            Invalidate();
        }

        private void CleanupInlineText()
        {
            isSelectingInlineText = false;
            isMovingInlineText = false;
            inlineTextAnchor = 0;
            if (caretTimer != null)
            {
                caretTimer.Stop();
                caretTimer.Dispose();
                caretTimer = null;
            }
            if (inlineTextBox != null)
            {
                Controls.Remove(inlineTextBox);
                inlineTextBox.Dispose();
                inlineTextBox = null;
            }
            if (inlineTextFont != null)
            {
                inlineTextFont.Dispose();
                inlineTextFont = null;
            }
            editingTextItem = null;
            inlineTextRect = Rectangle.Empty;
        }

        private void DrawInlineTextEditor(Graphics g)
        {
            if (inlineTextBox == null || inlineTextFont == null) return;

            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            string text = inlineTextBox.Text != null ? inlineTextBox.Text : "";
            List<TextLineSpan> lines = GetTextLinesWithOffsets(text);

            using (StringFormat sf = CreateTextStringFormat())
            {
                float lineH = GetTextLineHeight(g, inlineTextFont, sf);
                float maxW = 0f;
                foreach (TextLineSpan span in lines)
                {
                    float lw = MeasureSubstringWidth(g, span.LineText, span.LineText.Length, inlineTextFont, sf);
                    if (lw > maxW) maxW = lw;
                }
                float totalH = lines.Count * lineH;

                inlineTextRect = new Rectangle(
                    pendingTextPoint.X - TextPadX,
                    pendingTextPoint.Y - TextPadY,
                    Math.Max(90, (int)Math.Ceiling(maxW) + TextPadX * 2 + 6),
                    (int)Math.Ceiling(totalH) + TextPadY * 2);

                using (Pen boxPen = new Pen(Color.FromArgb(0, 120, 212), 1.4f))
                {
                    boxPen.DashStyle = DashStyle.Dash;
                    g.DrawRectangle(boxPen, inlineTextRect);
                }

                int selStart = Math.Max(0, Math.Min(text.Length, inlineTextBox.SelectionStart));
                int selLen = Math.Max(0, Math.Min(text.Length - selStart, inlineTextBox.SelectionLength));
                int selEnd = selStart + selLen;

                int caretLine = lines.Count - 1;
                int caretCol = lines[caretLine].LineText.Length;

                for (int i = 0; i < lines.Count; i++)
                {
                    TextLineSpan span = lines[i];
                    float ly = pendingTextPoint.Y + i * lineH;

                    if (selStart >= span.StartIndex && selStart <= span.EndIndex)
                    {
                        caretLine = i;
                        caretCol = selStart - span.StartIndex;
                    }

                    if (selLen > 0)
                    {
                        int a = Math.Max(selStart, span.StartIndex);
                        int b = Math.Min(selEnd, span.EndIndex);
                        bool crossesLineEnd = (selEnd > span.EndIndex && selStart <= span.EndIndex);
                        if (b > a || crossesLineEnd)
                        {
                            float x1 = pendingTextPoint.X + MeasureSubstringWidth(g, span.LineText, Math.Max(0, a - span.StartIndex), inlineTextFont, sf);
                            float x2 = pendingTextPoint.X + MeasureSubstringWidth(g, span.LineText, Math.Max(0, b - span.StartIndex), inlineTextFont, sf);
                            if (crossesLineEnd) x2 += 6f;
                            if (x2 > x1)
                            {
                                using (SolidBrush selBrush = new SolidBrush(Color.FromArgb(95, 0, 120, 212)))
                                {
                                    g.FillRectangle(selBrush, x1, ly, x2 - x1, lineH);
                                }
                            }
                        }
                    }

                    if (span.LineText.Length > 0)
                    {
                        using (SolidBrush tb = new SolidBrush(inlineTextColor))
                        {
                            g.DrawString(span.LineText, inlineTextFont, tb, pendingTextPoint.X, ly, sf);
                        }
                    }
                }

                if (caretVisible && selLen == 0)
                {
                    float cx = pendingTextPoint.X + MeasureSubstringWidth(g, lines[caretLine].LineText, caretCol, inlineTextFont, sf);
                    float cy = pendingTextPoint.Y + caretLine * lineH;
                    using (Pen caretPen = new Pen(inlineTextColor, 1.8f))
                    {
                        g.DrawLine(caretPen, cx, cy + 1f, cx, cy + lineH - 1f);
                    }
                }
            }
        }

        private void UndoLast()
        {
            if (annotations.Count > 0)
            {
                AnnotationItem removed = annotations[annotations.Count - 1];
                annotations.RemoveAt(annotations.Count - 1);
                if (removed == selectedAnnotation)
                {
                    ClearAnnotationSelection();
                }
                if (removed.TextFont != null) removed.TextFont.Dispose();
                Invalidate();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (inlineTextBox != null) return;
            if (fontSizeBox != null && fontSizeBox.Focused) return;

            if (e.KeyCode == Keys.Escape)
            {
                Close();
            }
            else if (hasSelection && selectedAnnotation != null && (e.KeyCode == Keys.Delete || e.KeyCode == Keys.Back))
            {
                DeleteSelectedAnnotation();
            }
            else if (e.Control && e.KeyCode == Keys.Z)
            {
                UndoLast();
            }
            else if (hasSelection && e.Control && e.KeyCode == Keys.S)
            {
                SaveToFile();
            }
            else if (hasSelection && (e.KeyCode == Keys.Enter || (e.Control && e.KeyCode == Keys.C)))
            {
                CopyToClipboardAndClose();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImageUnscaled(screenBitmap, 0, 0);

            Rectangle activeRect = hasSelection || isSelecting ? selectionRect : (captureMode == CaptureMode.Window ? hoveredWindowRect : Rectangle.Empty);

            using (Region darkRegion = new Region(new Rectangle(0, 0, Width, Height)))
            {
                if (!activeRect.IsEmpty && activeRect.Width > 0 && activeRect.Height > 0)
                {
                    darkRegion.Exclude(activeRect);
                }
                using (SolidBrush dimBrush = new SolidBrush(Color.FromArgb(125, 0, 0, 0)))
                {
                    g.FillRegion(dimBrush, darkRegion);
                }
            }

            if (!activeRect.IsEmpty && activeRect.Width > 0 && activeRect.Height > 0)
            {
                g.SetClip(activeRect);
                foreach (AnnotationItem item in annotations)
                {
                    if (item == editingTextItem) continue;
                    DrawAnnotation(g, item, 0, 0);
                }
                if (isDrawing && currentItem != null)
                {
                    DrawAnnotation(g, currentItem, 0, 0);
                }
                if (inlineTextBox != null)
                {
                    DrawInlineTextEditor(g);
                }
                g.ResetClip();

                Color borderColor = hasSelection ? Color.FromArgb(0, 120, 212) : Color.FromArgb(0, 180, 255);
                using (Pen borderPen = new Pen(borderColor, 2f))
                {
                    g.DrawRectangle(borderPen, activeRect);
                }

                if (selectedAnnotation != null && selectedAnnotation != editingTextItem)
                {
                    DrawAnnotationSelection(g, selectedAnnotation);
                }

                if (CanResizeSelection())
                {
                    DrawResizeHandles(g);
                }

                string dimText = string.Format("{0} x {1}", activeRect.Width, activeRect.Height);
                using (Font f = new Font("Segoe UI", 9f, FontStyle.Bold))
                {
                    SizeF sz = g.MeasureString(dimText, f);
                    int bx = activeRect.Left;
                    int by = activeRect.Top - (int)sz.Height - 8;
                    if (by < 4) by = activeRect.Top + 4;
                    Rectangle badge = new Rectangle(bx, by, (int)sz.Width + 10, (int)sz.Height + 4);
                    using (SolidBrush bb = new SolidBrush(Color.FromArgb(200, 20, 20, 20)))
                    {
                        g.FillRectangle(bb, badge);
                    }
                    g.DrawString(dimText, f, Brushes.White, bx + 5, by + 2);
                }
            }
            else
            {
                string hint = "เลือกโหมดลากครอบพื้นที่หรือแคปหน้าต่าง";
                if (captureMode == CaptureMode.Region)
                    hint = "คลิกซ้ายค้างแล้วลากครอบพื้นที่";
                else if (captureMode == CaptureMode.Window)
                    hint = "ชี้หน้าต่างแล้วคลิกซ้ายเพื่อเลือก หรือคลิกกลางเพื่อคัดลอกทันที";
                hint += "  |  Tab หรือคลิกขวาเพื่อสลับโหมด  |  Esc เพื่อยกเลิก";

                using (Font f = new Font("Tahoma", 10f, FontStyle.Regular))
                {
                    SizeF sz = g.MeasureString(hint, f);
                    int hintCenterX = modeBarPanel.Left + modeBarPanel.Width / 2;
                    int hintY = modeBarPanel.Bottom + 8;
                    Rectangle box = new Rectangle(hintCenterX - (int)sz.Width / 2 - 14, hintY, (int)sz.Width + 28, (int)sz.Height + 12);
                    using (SolidBrush bb = new SolidBrush(Color.FromArgb(210, 25, 25, 25)))
                    {
                        g.FillRectangle(bb, box);
                    }
                    g.DrawString(hint, f, Brushes.White, box.Left + 14, box.Top + 6);
                }
            }

            if (ShouldShowAimAssist())
            {
                DrawInvertedCrosshair(g, lastMousePos);
                DrawMagnifier(g, lastMousePos);
            }
        }

        private void DrawAnnotation(Graphics g, AnnotationItem item, int offsetX, int offsetY)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle r = new Rectangle(item.Rect.X - offsetX, item.Rect.Y - offsetY, item.Rect.Width, item.Rect.Height);
            Point p1 = new Point(item.Start.X - offsetX, item.Start.Y - offsetY);
            Point p2 = new Point(item.End.X - offsetX, item.End.Y - offsetY);

            if (item.Tool == EditTool.Mosaic)
            {
                if (item.Rect.Width < 4 || item.Rect.Height < 4) return;
                Rectangle srcRect = item.Rect;
                srcRect.Intersect(new Rectangle(0, 0, screenBitmap.Width, screenBitmap.Height));
                if (srcRect.Width < 2 || srcRect.Height < 2) return;

                int pixelBlock = 10;
                int smallW = Math.Max(1, srcRect.Width / pixelBlock);
                int smallH = Math.Max(1, srcRect.Height / pixelBlock);
                using (Bitmap small = new Bitmap(smallW, smallH))
                {
                    using (Graphics sg = Graphics.FromImage(small))
                    {
                        sg.InterpolationMode = InterpolationMode.Bilinear;
                        sg.DrawImage(screenBitmap, new Rectangle(0, 0, smallW, smallH), srcRect, GraphicsUnit.Pixel);
                    }
                    InterpolationMode prevMode = g.InterpolationMode;
                    PixelOffsetMode prevOffset = g.PixelOffsetMode;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(small, r);
                    g.InterpolationMode = prevMode;
                    g.PixelOffsetMode = prevOffset;
                }
                return;
            }

            if (item.Tool == EditTool.Highlight)
            {
                if (r.Width < 2 || r.Height < 2) return;
                using (SolidBrush hb = new SolidBrush(Color.FromArgb(95, item.Color.R, item.Color.G, item.Color.B)))
                {
                    g.FillRectangle(hb, r);
                }
                return;
            }

            if (item.Tool == EditTool.Text)
            {
                List<TextLineSpan> lines = GetTextLinesWithOffsets(item.TextContent);
                using (SolidBrush tb = new SolidBrush(item.Color))
                using (StringFormat sf = CreateTextStringFormat())
                {
                    float lineH = GetTextLineHeight(g, item.TextFont, sf);
                    for (int i = 0; i < lines.Count; i++)
                    {
                        if (lines[i].LineText.Length > 0)
                        {
                            g.DrawString(lines[i].LineText, item.TextFont, tb, p1.X, p1.Y + i * lineH, sf);
                        }
                    }
                }
                return;
            }

            using (Pen pen = new Pen(item.Color, item.StrokeWidth))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                if (item.Tool == EditTool.Rect)
                {
                    g.DrawRectangle(pen, r);
                }
                else if (item.Tool == EditTool.Ellipse)
                {
                    g.DrawEllipse(pen, r);
                }
                else if (item.Tool == EditTool.Line)
                {
                    g.DrawLine(pen, p1, p2);
                }
                else if (item.Tool == EditTool.Arrow)
                {
                    using (AdjustableArrowCap cap = new AdjustableArrowCap(4.5f, 4.5f, true))
                    {
                        pen.CustomEndCap = cap;
                        g.DrawLine(pen, p1, p2);
                    }
                }
                else if (item.Tool == EditTool.Pen && item.Points != null && item.Points.Count > 1)
                {
                    Point[] pts = new Point[item.Points.Count];
                    for (int i = 0; i < item.Points.Count; i++)
                    {
                        pts[i] = new Point(item.Points[i].X - offsetX, item.Points[i].Y - offsetY);
                    }
                    g.DrawLines(pen, pts);
                }
            }
        }

        private Bitmap RenderFinalBitmap()
        {
            CommitInlineText();
            Bitmap result = new Bitmap(selectionRect.Width, selectionRect.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(result))
            {
                g.DrawImage(screenBitmap, new Rectangle(0, 0, result.Width, result.Height), selectionRect, GraphicsUnit.Pixel);
                foreach (AnnotationItem item in annotations)
                {
                    DrawAnnotation(g, item, selectionRect.X, selectionRect.Y);
                }
            }
            return result;
        }

        private void CopyToClipboardAndClose()
        {
            using (Bitmap bmp = RenderFinalBitmap())
            {
                Clipboard.SetImage(bmp);
            }
            Close();
        }

        private void SaveToFile()
        {
            using (Bitmap bmp = RenderFinalBitmap())
            {
                string saveDir = SnapInfo.GetLastSaveDir();

                using (SaveFileDialog dlg = new SaveFileDialog())
                {
                    dlg.InitialDirectory = saveDir;
                    dlg.FileName = "ArtimisSnap_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
                    dlg.Filter = "PNG Image (*.png)|*.png|JPEG Image (*.jpg)|*.jpg";
                    UnregisterEscHotkey();
                    try
                    {
                        if (dlg.ShowDialog(this) == DialogResult.OK)
                        {
                            ImageFormat fmt = dlg.FileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                                ? ImageFormat.Jpeg
                                : ImageFormat.Png;
                            bmp.Save(dlg.FileName, fmt);
                            SnapInfo.SaveLastSaveDir(dlg.FileName);
                            Close();
                        }
                    }
                    finally
                    {
                        if (!IsDisposed && Visible) RegisterEscHotkey();
                    }
                }
            }
        }

        private static Rectangle NormalizeRect(Point a, Point b)
        {
            return new Rectangle(
                Math.Min(a.X, b.X),
                Math.Min(a.Y, b.Y),
                Math.Abs(a.X - b.X),
                Math.Abs(a.Y - b.Y));
        }

        private bool CanResizeSelection()
        {
            return hasSelection && annotations.Count == 0 && !isDrawing;
        }

        private Point[] GetHandlePoints(Rectangle r)
        {
            int cx = r.Left + r.Width / 2;
            int cy = r.Top + r.Height / 2;
            return new Point[] {
                new Point(r.Left, r.Top),
                new Point(cx, r.Top),
                new Point(r.Right, r.Top),
                new Point(r.Right, cy),
                new Point(r.Right, r.Bottom),
                new Point(cx, r.Bottom),
                new Point(r.Left, r.Bottom),
                new Point(r.Left, cy)
            };
        }

        private int HitTestHandle(Point p)
        {
            Point[] pts = GetHandlePoints(selectionRect);
            int hit = HandleSize / 2 + 4;
            for (int i = 0; i < pts.Length; i++)
            {
                if (Math.Abs(p.X - pts[i].X) <= hit && Math.Abs(p.Y - pts[i].Y) <= hit)
                    return i;
            }
            return -1;
        }

        private static Cursor CursorForHandle(int h)
        {
            switch (h)
            {
                case 0: case 4: return Cursors.SizeNWSE;
                case 2: case 6: return Cursors.SizeNESW;
                case 1: case 5: return Cursors.SizeNS;
                case 3: case 7: return Cursors.SizeWE;
            }
            return Cursors.Default;
        }

        private void UpdateHoverCursor(Point p)
        {
            Cursor want;
            if (inlineTextBox != null)
            {
                if (IsOnTextBorder(inlineTextRect, p)) want = Cursors.SizeAll;
                else if (inlineTextRect.Contains(p)) want = Cursors.IBeam;
                else want = Cursors.Default;
                if (Cursor != want) Cursor = want;
                return;
            }

            int h = CanResizeSelection() ? HitTestHandle(p) : -1;
            if (h >= 0)
            {
                want = CursorForHandle(h);
            }
            else if (activeTool == EditTool.Select || activeTool == EditTool.None)
            {
                int ah = (selectedAnnotation != null) ? HitTestAnnotationHandle(selectedAnnotation, p) : -1;
                if (ah >= 0)
                {
                    want = (selectedAnnotation.Tool == EditTool.Arrow || selectedAnnotation.Tool == EditTool.Line) ? Cursors.SizeAll : CursorForHandle(ah);
                }
                else if (selectedAnnotation != null && selectedAnnotation.Tool == EditTool.Text)
                {
                    Rectangle tb = GetTextAnnotationBounds(selectedAnnotation);
                    if (IsOnTextBorder(tb, p))
                    {
                        want = Cursors.SizeAll;
                    }
                    else if (tb.Contains(p))
                    {
                        want = Cursors.IBeam;
                    }
                    else
                    {
                        AnnotationItem hoverOther = HitTestAnnotation(p);
                        if (hoverOther != null)
                        {
                            if (hoverOther.Tool == EditTool.Text)
                            {
                                Rectangle htb = GetTextAnnotationBounds(hoverOther);
                                want = IsOnTextBorder(htb, p) ? Cursors.SizeAll : Cursors.Default;
                            }
                            else
                            {
                                want = Cursors.SizeAll;
                            }
                        }
                        else
                        {
                            want = Cursors.Default;
                        }
                    }
                }
                else
                {
                    AnnotationItem hit = HitTestAnnotation(p);
                    if (hit != null)
                    {
                        if (hit.Tool == EditTool.Text)
                        {
                            Rectangle tb = GetTextAnnotationBounds(hit);
                            want = IsOnTextBorder(tb, p) ? Cursors.SizeAll : Cursors.Default;
                        }
                        else
                        {
                            want = Cursors.SizeAll;
                        }
                    }
                    else
                    {
                        want = Cursors.Default;
                    }
                }
            }
            else if (activeTool == EditTool.Text)
            {
                want = Cursors.IBeam;
            }
            else
            {
                want = Cursors.Cross;
            }
            if (Cursor != want) Cursor = want;
        }

        private void ClearAnnotationSelection()
        {
            selectedAnnotation = null;
            isMovingAnnotation = false;
            isResizingAnnotation = false;
            annotationHandle = -1;
            annotationOrigPoints = null;
            clickedAlreadySelectedText = false;
            if (toolbarPanel != null) toolbarPanel.Invalidate();
        }

        private void DeleteSelectedAnnotation()
        {
            if (selectedAnnotation == null) return;
            AnnotationItem target = selectedAnnotation;
            annotations.Remove(target);
            if (target.TextFont != null) target.TextFont.Dispose();
            ClearAnnotationSelection();
            Invalidate();
        }

        private static Rectangle GetPenBounds(AnnotationItem item)
        {
            if (item == null || item.Points == null || item.Points.Count == 0)
                return Rectangle.Empty;
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (Point pt in item.Points)
            {
                if (pt.X < minX) minX = pt.X;
                if (pt.Y < minY) minY = pt.Y;
                if (pt.X > maxX) maxX = pt.X;
                if (pt.Y > maxY) maxY = pt.Y;
            }
            int pad = Math.Max(4, (int)Math.Ceiling(item.StrokeWidth / 2f) + 3);
            return new Rectangle(minX - pad, minY - pad, (maxX - minX) + pad * 2, (maxY - minY) + pad * 2);
        }

        private static float DistanceToSegment(Point p, Point a, Point b)
        {
            float dx = b.X - a.X;
            float dy = b.Y - a.Y;
            float lenSq = dx * dx + dy * dy;
            if (lenSq <= 0.0001f)
            {
                float ex = p.X - a.X;
                float ey = p.Y - a.Y;
                return (float)Math.Sqrt(ex * ex + ey * ey);
            }
            float t = ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lenSq;
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;
            float projX = a.X + t * dx;
            float projY = a.Y + t * dy;
            float distX = p.X - projX;
            float distY = p.Y - projY;
            return (float)Math.Sqrt(distX * distX + distY * distY);
        }

        private static bool IsNearRectBorder(Rectangle r, Point p, int tol)
        {
            Rectangle outer = Rectangle.Inflate(r, tol, tol);
            if (!outer.Contains(p)) return false;
            Rectangle inner = Rectangle.Inflate(r, -tol, -tol);
            if (inner.Width > 0 && inner.Height > 0 && inner.Contains(p)) return false;
            return true;
        }

        private static bool IsInsideEllipse(Rectangle r, Point p)
        {
            if (r.Width <= 0 || r.Height <= 0) return false;
            double rx = r.Width / 2.0;
            double ry = r.Height / 2.0;
            double cx = r.Left + rx;
            double cy = r.Top + ry;
            double nx = (p.X - cx) / rx;
            double ny = (p.Y - cy) / ry;
            return (nx * nx + ny * ny) <= 1.0;
        }

        private static bool IsNearEllipseBorder(Rectangle r, Point p, double tol)
        {
            if (r.Width <= 0 || r.Height <= 0) return false;
            double rx = r.Width / 2.0;
            double ry = r.Height / 2.0;
            double cx = r.Left + rx;
            double cy = r.Top + ry;
            double dx = p.X - cx;
            double dy = p.Y - cy;
            double rxOut = rx + tol;
            double ryOut = ry + tol;
            if ((dx * dx) / (rxOut * rxOut) + (dy * dy) / (ryOut * ryOut) > 1.0) return false;
            double rxIn = rx - tol;
            double ryIn = ry - tol;
            if (rxIn > 0 && ryIn > 0)
            {
                if ((dx * dx) / (rxIn * rxIn) + (dy * dy) / (ryIn * ryIn) < 1.0) return false;
            }
            return true;
        }

        private int HitTestAnnotationHandle(AnnotationItem item, Point p)
        {
            if (item == null) return -1;
            if (item.Tool == EditTool.Rect || item.Tool == EditTool.Ellipse || item.Tool == EditTool.Mosaic || item.Tool == EditTool.Highlight)
            {
                Point[] pts = GetHandlePoints(item.Rect);
                for (int i = 0; i < pts.Length; i++)
                {
                    if (Math.Abs(p.X - pts[i].X) <= 8 && Math.Abs(p.Y - pts[i].Y) <= 8)
                        return i;
                }
            }
            else if (item.Tool == EditTool.Arrow || item.Tool == EditTool.Line)
            {
                if (Math.Abs(p.X - item.Start.X) <= 9 && Math.Abs(p.Y - item.Start.Y) <= 9) return 0;
                if (Math.Abs(p.X - item.End.X) <= 9 && Math.Abs(p.Y - item.End.Y) <= 9) return 1;
            }
            return -1;
        }

        private AnnotationItem HitTestAnnotation(Point p)
        {
            for (int i = annotations.Count - 1; i >= 0; i--)
            {
                AnnotationItem item = annotations[i];
                if (item.Tool == EditTool.Text)
                {
                    if (Rectangle.Inflate(GetTextAnnotationBounds(item), TextBorderHitTol, TextBorderHitTol).Contains(p))
                        return item;
                }
                else if (item.Tool == EditTool.Mosaic || item.Tool == EditTool.Highlight)
                {
                    if (item.Rect.Contains(p)) return item;
                }
                else if (item.Tool == EditTool.Arrow || item.Tool == EditTool.Line)
                {
                    if (DistanceToSegment(p, item.Start, item.End) <= Math.Max(8f, item.StrokeWidth + 5f)) return item;
                }
                else if (item.Tool == EditTool.Pen && item.Points != null)
                {
                    float tol = Math.Max(8f, item.StrokeWidth + 5f);
                    if (item.Points.Count == 1 && DistanceToSegment(p, item.Points[0], item.Points[0]) <= tol)
                        return item;
                    for (int j = 0; j < item.Points.Count - 1; j++)
                    {
                        if (DistanceToSegment(p, item.Points[j], item.Points[j + 1]) <= tol) return item;
                    }
                }
                else if (item.Tool == EditTool.Rect)
                {
                    if (IsNearRectBorder(item.Rect, p, Math.Max(7, (int)Math.Ceiling(item.StrokeWidth) + 4)))
                        return item;
                }
                else if (item.Tool == EditTool.Ellipse)
                {
                    if (IsNearEllipseBorder(item.Rect, p, Math.Max(7.0, item.StrokeWidth + 4.0)))
                        return item;
                }
            }

            for (int i = annotations.Count - 1; i >= 0; i--)
            {
                AnnotationItem item = annotations[i];
                if (item.Tool == EditTool.Rect && item.Rect.Contains(p)) return item;
                if (item.Tool == EditTool.Ellipse && IsInsideEllipse(item.Rect, p)) return item;
            }

            return null;
        }

        private void DrawAnnotationSelection(Graphics g, AnnotationItem item)
        {
            if (item == null) return;
            SmoothingMode prev = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color blue = Color.FromArgb(0, 120, 212);
            if (item.Tool == EditTool.Ellipse || item.Tool == EditTool.Mosaic || item.Tool == EditTool.Highlight)
            {
                using (Pen boxPen = new Pen(blue, 1.2f))
                {
                    g.DrawRectangle(boxPen, item.Rect);
                }
            }
            else if (item.Tool == EditTool.Pen || item.Tool == EditTool.Text)
            {
                Rectangle box = (item.Tool == EditTool.Pen) ? GetPenBounds(item) : GetTextAnnotationBounds(item);
                if (!box.IsEmpty)
                {
                    using (Pen dashPen = new Pen(blue, 1.2f))
                    {
                        dashPen.DashStyle = DashStyle.Dash;
                        g.DrawRectangle(dashPen, box);
                    }
                }
                g.SmoothingMode = prev;
                return;
            }

            Point[] nodes;
            if (item.Tool == EditTool.Arrow || item.Tool == EditTool.Line)
            {
                nodes = new Point[] { item.Start, item.End };
            }
            else
            {
                nodes = GetHandlePoints(item.Rect);
            }

            const int diameter = 10;
            using (SolidBrush fill = new SolidBrush(Color.White))
            using (Pen border = new Pen(blue, 2f))
            {
                foreach (Point pt in nodes)
                {
                    int r = diameter / 2;
                    g.FillEllipse(fill, pt.X - r, pt.Y - r, diameter, diameter);
                    g.DrawEllipse(border, pt.X - r, pt.Y - r, diameter, diameter);
                }
            }
            g.SmoothingMode = prev;
        }

        private void ApplyAnnotationMove(Point cur)
        {
            if (selectedAnnotation == null) return;
            int dx = cur.X - annotationDragStart.X;
            int dy = cur.Y - annotationDragStart.Y;
            if (!annotationDragMoved && Math.Abs(dx) <= 2 && Math.Abs(dy) <= 2) return;
            annotationDragMoved = true;

            if (selectedAnnotation.Tool == EditTool.Rect ||
                selectedAnnotation.Tool == EditTool.Ellipse ||
                selectedAnnotation.Tool == EditTool.Mosaic ||
                selectedAnnotation.Tool == EditTool.Highlight)
            {
                int minDx = selectionRect.Left - annotationOrigRect.Left;
                int maxDx = selectionRect.Right - annotationOrigRect.Right;
                if (minDx <= maxDx) dx = Math.Max(minDx, Math.Min(maxDx, dx));

                int minDy = selectionRect.Top - annotationOrigRect.Top;
                int maxDy = selectionRect.Bottom - annotationOrigRect.Bottom;
                if (minDy <= maxDy) dy = Math.Max(minDy, Math.Min(maxDy, dy));

                selectedAnnotation.Rect = new Rectangle(
                    annotationOrigRect.X + dx,
                    annotationOrigRect.Y + dy,
                    annotationOrigRect.Width,
                    annotationOrigRect.Height);
            }
            else if (selectedAnnotation.Tool == EditTool.Arrow || selectedAnnotation.Tool == EditTool.Line)
            {
                int minX = Math.Min(annotationOrigStart.X, annotationOrigEnd.X);
                int maxX = Math.Max(annotationOrigStart.X, annotationOrigEnd.X);
                int minY = Math.Min(annotationOrigStart.Y, annotationOrigEnd.Y);
                int maxY = Math.Max(annotationOrigStart.Y, annotationOrigEnd.Y);

                int minDx = selectionRect.Left - minX;
                int maxDx = selectionRect.Right - maxX;
                if (minDx <= maxDx) dx = Math.Max(minDx, Math.Min(maxDx, dx));

                int minDy = selectionRect.Top - minY;
                int maxDy = selectionRect.Bottom - maxY;
                if (minDy <= maxDy) dy = Math.Max(minDy, Math.Min(maxDy, dy));

                selectedAnnotation.Start = new Point(annotationOrigStart.X + dx, annotationOrigStart.Y + dy);
                selectedAnnotation.End = new Point(annotationOrigEnd.X + dx, annotationOrigEnd.Y + dy);
                selectedAnnotation.Rect = NormalizeRect(selectedAnnotation.Start, selectedAnnotation.End);
            }
            else if (selectedAnnotation.Tool == EditTool.Pen && annotationOrigPoints != null && selectedAnnotation.Points != null)
            {
                int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
                foreach (Point pt in annotationOrigPoints)
                {
                    if (pt.X < minX) minX = pt.X;
                    if (pt.Y < minY) minY = pt.Y;
                    if (pt.X > maxX) maxX = pt.X;
                    if (pt.Y > maxY) maxY = pt.Y;
                }
                int minDx = selectionRect.Left - minX;
                int maxDx = selectionRect.Right - maxX;
                if (minDx <= maxDx) dx = Math.Max(minDx, Math.Min(maxDx, dx));

                int minDy = selectionRect.Top - minY;
                int maxDy = selectionRect.Bottom - maxY;
                if (minDy <= maxDy) dy = Math.Max(minDy, Math.Min(maxDy, dy));

                for (int i = 0; i < annotationOrigPoints.Count && i < selectedAnnotation.Points.Count; i++)
                {
                    selectedAnnotation.Points[i] = new Point(annotationOrigPoints[i].X + dx, annotationOrigPoints[i].Y + dy);
                }
            }
            else if (selectedAnnotation.Tool == EditTool.Text)
            {
                int minDx = selectionRect.Left - annotationOrigRect.Left;
                int maxDx = selectionRect.Right - annotationOrigRect.Right;
                if (minDx <= maxDx) dx = Math.Max(minDx, Math.Min(maxDx, dx));

                int minDy = selectionRect.Top - annotationOrigRect.Top;
                int maxDy = selectionRect.Bottom - annotationOrigRect.Bottom;
                if (minDy <= maxDy) dy = Math.Max(minDy, Math.Min(maxDy, dy));

                selectedAnnotation.Start = new Point(annotationOrigStart.X + dx, annotationOrigStart.Y + dy);
                selectedAnnotation.Rect = new Rectangle(
                    annotationOrigRect.X + dx,
                    annotationOrigRect.Y + dy,
                    annotationOrigRect.Width,
                    annotationOrigRect.Height);
            }
        }

        private void ApplyAnnotationResize(Point cur)
        {
            if (selectedAnnotation == null) return;
            Point clamped = ClampPoint(cur, selectionRect);

            if (selectedAnnotation.Tool == EditTool.Arrow || selectedAnnotation.Tool == EditTool.Line)
            {
                if (annotationHandle == 0)
                {
                    if ((ModifierKeys & Keys.Shift) == Keys.Shift)
                        clamped = ClampPoint(SnapLineEndpoint(selectedAnnotation.End, clamped), selectionRect);
                    selectedAnnotation.Start = clamped;
                }
                else if (annotationHandle == 1)
                {
                    if ((ModifierKeys & Keys.Shift) == Keys.Shift)
                        clamped = ClampPoint(SnapLineEndpoint(selectedAnnotation.Start, clamped), selectionRect);
                    selectedAnnotation.End = clamped;
                }
                selectedAnnotation.Rect = NormalizeRect(selectedAnnotation.Start, selectedAnnotation.End);
                return;
            }

            int dx = cur.X - annotationDragStart.X;
            int dy = cur.Y - annotationDragStart.Y;
            int left = annotationOrigRect.Left;
            int top = annotationOrigRect.Top;
            int right = annotationOrigRect.Right;
            int bottom = annotationOrigRect.Bottom;

            if (annotationHandle == 0 || annotationHandle == 6 || annotationHandle == 7) left += dx;
            if (annotationHandle == 2 || annotationHandle == 3 || annotationHandle == 4) right += dx;
            if (annotationHandle == 0 || annotationHandle == 1 || annotationHandle == 2) top += dy;
            if (annotationHandle == 4 || annotationHandle == 5 || annotationHandle == 6) bottom += dy;

            int minW = Math.Min(4, selectionRect.Width);
            int minH = Math.Min(4, selectionRect.Height);
            int l = Math.Max(selectionRect.Left, Math.Min(selectionRect.Right - minW, Math.Min(left, right)));
            int r = Math.Min(selectionRect.Right, Math.Max(l + minW, Math.Max(left, right)));
            int t = Math.Max(selectionRect.Top, Math.Min(selectionRect.Bottom - minH, Math.Min(top, bottom)));
            int b = Math.Min(selectionRect.Bottom, Math.Max(t + minH, Math.Max(top, bottom)));
            selectedAnnotation.Rect = new Rectangle(l, t, r - l, b - t);
        }

        private void ApplyResize(Point p)
        {
            int dx = p.X - resizeStartPt.X;
            int dy = p.Y - resizeStartPt.Y;
            int left = resizeStartRect.Left;
            int top = resizeStartRect.Top;
            int right = resizeStartRect.Right;
            int bottom = resizeStartRect.Bottom;

            if (resizeHandle == 0 || resizeHandle == 6 || resizeHandle == 7) left += dx;
            if (resizeHandle == 2 || resizeHandle == 3 || resizeHandle == 4) right += dx;
            if (resizeHandle == 0 || resizeHandle == 1 || resizeHandle == 2) top += dy;
            if (resizeHandle == 4 || resizeHandle == 5 || resizeHandle == 6) bottom += dy;

            int l = Math.Max(0, Math.Min(left, right));
            int r = Math.Min(ClientSize.Width, Math.Max(left, right));
            int t = Math.Max(0, Math.Min(top, bottom));
            int b = Math.Min(ClientSize.Height, Math.Max(top, bottom));
            selectionRect = new Rectangle(l, t, Math.Max(1, r - l), Math.Max(1, b - t));
        }

        private void DrawResizeHandles(Graphics g)
        {
            SmoothingMode prev = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            using (SolidBrush fill = new SolidBrush(Color.White))
            using (Pen border = new Pen(Color.FromArgb(0, 120, 212), 1.5f))
            {
                foreach (Point pt in GetHandlePoints(selectionRect))
                {
                    Rectangle hr = new Rectangle(pt.X - HandleSize / 2, pt.Y - HandleSize / 2, HandleSize, HandleSize);
                    g.FillRectangle(fill, hr);
                    g.DrawRectangle(border, hr);
                }
            }
            g.SmoothingMode = prev;
        }

        private Color GetInvertedVisibleColor(int x, int y)
        {
            int cx = Math.Max(0, Math.Min(screenBitmap.Width - 1, x));
            int cy = Math.Max(0, Math.Min(screenBitmap.Height - 1, y));
            Color c = screenBitmap.GetPixel(cx, cy);
            int r = c.R;
            int g = c.G;
            int b = c.B;
            if (!(isSelecting && selectionRect.Contains(x, y)))
            {
                r = (r * 130) / 255;
                g = (g * 130) / 255;
                b = (b * 130) / 255;
            }
            int ir = 255 - r;
            int ig = 255 - g;
            int ib = 255 - b;
            if (Math.Abs(ir - r) < 60 && Math.Abs(ig - g) < 60 && Math.Abs(ib - b) < 60)
            {
                int lum = (r * 299 + g * 587 + b * 114) / 1000;
                return (lum >= 128) ? Color.Black : Color.White;
            }
            return Color.FromArgb(ir, ig, ib);
        }

        private void DrawInvertedCrosshair(Graphics g, Point pt)
        {
            SmoothingMode prev = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            using (SolidBrush brush = new SolidBrush(Color.White))
            {
                for (int dx = -10; dx <= 10; dx++)
                {
                    if (dx == 0) continue;
                    int halfThick = (Math.Abs(dx) >= 5) ? 1 : 0;
                    for (int oy = -halfThick; oy <= halfThick; oy++)
                    {
                        int px = pt.X + dx;
                        int py = pt.Y + oy;
                        if (px >= 0 && px < Width && py >= 0 && py < Height)
                        {
                            brush.Color = GetInvertedVisibleColor(px, py);
                            g.FillRectangle(brush, px, py, 1, 1);
                        }
                    }
                }
                for (int dy = -10; dy <= 10; dy++)
                {
                    if (dy == 0) continue;
                    int halfThick = (Math.Abs(dy) >= 5) ? 1 : 0;
                    for (int ox = -halfThick; ox <= halfThick; ox++)
                    {
                        int px = pt.X + ox;
                        int py = pt.Y + dy;
                        if (px >= 0 && px < Width && py >= 0 && py < Height)
                        {
                            brush.Color = GetInvertedVisibleColor(px, py);
                            g.FillRectangle(brush, px, py, 1, 1);
                        }
                    }
                }
            }
            g.SmoothingMode = prev;
        }

        private void DrawMagnifier(Graphics g, Point pt)
        {
            const int radius = 10;
            const int zoom = 6;
            const int previewSize = (radius * 2 + 1) * zoom;
            const int infoHeight = 24;
            const int boxW = previewSize;
            const int boxH = previewSize + infoHeight;

            Screen scr = Screen.FromPoint(Cursor.Position);
            int scrLeft = scr.Bounds.Left - virtualBounds.Left;
            int scrTop = scr.Bounds.Top - virtualBounds.Top;
            int scrRight = scrLeft + scr.Bounds.Width;
            int scrBottom = scrTop + scr.Bounds.Height;

            int bx = pt.X + 20;
            int by = pt.Y + 20;
            if (bx + boxW > scrRight - 6) bx = pt.X - 20 - boxW;
            if (by + boxH > scrBottom - 6) by = pt.Y - 20 - boxH;
            if (bx < scrLeft + 4) bx = scrLeft + 4;
            if (by < scrTop + 4) by = scrTop + 4;
            if (bx + boxW > scrRight - 4) bx = scrRight - boxW - 4;
            if (by + boxH > scrBottom - 4) by = scrBottom - boxH - 4;

            SmoothingMode prevSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;

            using (SolidBrush blackBg = new SolidBrush(Color.Black))
            {
                g.FillRectangle(blackBg, bx, by, previewSize, previewSize);
            }

            int idealLeft = pt.X - radius;
            int idealTop = pt.Y - radius;
            int srcL = Math.Max(0, idealLeft);
            int srcT = Math.Max(0, idealTop);
            int srcR = Math.Min(screenBitmap.Width, pt.X + radius + 1);
            int srcB = Math.Min(screenBitmap.Height, pt.Y + radius + 1);
            if (srcR > srcL && srcB > srcT)
            {
                Rectangle srcRect = new Rectangle(srcL, srcT, srcR - srcL, srcB - srcT);
                Rectangle dstRect = new Rectangle(
                    bx + (srcL - idealLeft) * zoom,
                    by + (srcT - idealTop) * zoom,
                    srcRect.Width * zoom,
                    srcRect.Height * zoom);
                InterpolationMode prevInterp = g.InterpolationMode;
                PixelOffsetMode prevOffset = g.PixelOffsetMode;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(screenBitmap, dstRect, srcRect, GraphicsUnit.Pixel);
                g.InterpolationMode = prevInterp;
                g.PixelOffsetMode = prevOffset;
            }

            int centerX = bx + radius * zoom;
            int centerY = by + radius * zoom;
            using (SolidBrush blueCross = new SolidBrush(Color.FromArgb(220, 0, 120, 225)))
            {
                g.FillRectangle(blueCross, centerX, by, zoom, radius * zoom);
                g.FillRectangle(blueCross, centerX, centerY + zoom, zoom, previewSize - (radius + 1) * zoom);
                g.FillRectangle(blueCross, bx, centerY, radius * zoom, zoom);
                g.FillRectangle(blueCross, centerX + zoom, centerY, previewSize - (radius + 1) * zoom, zoom);
            }

            using (SolidBrush infoBg = new SolidBrush(Color.FromArgb(230, 24, 24, 28)))
            {
                g.FillRectangle(infoBg, bx, by + previewSize, boxW, infoHeight);
            }

            string infoText;
            if (!isSelecting)
            {
                int sx = Math.Max(0, Math.Min(screenBitmap.Width - 1, pt.X));
                int sy = Math.Max(0, Math.Min(screenBitmap.Height - 1, pt.Y));
                Color pc = screenBitmap.GetPixel(sx, sy);
                infoText = string.Format("X:{0} Y:{1}  #{2:X2}{3:X2}{4:X2}", pt.X, pt.Y, pc.R, pc.G, pc.B);
            }
            else
            {
                infoText = string.Format("{0} x {1}  ({2},{3})", selectionRect.Width, selectionRect.Height, pt.X, pt.Y);
            }

            g.SmoothingMode = prevSmooth;

            using (Font f = new Font("Segoe UI", 7.5f, FontStyle.Bold))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(infoText, f, Brushes.White, new RectangleF(bx + 2, by + previewSize, boxW - 4, infoHeight), sf);
            }

            g.SmoothingMode = SmoothingMode.None;
            using (Pen borderPen = new Pen(Color.Black, 1f))
            {
                g.DrawRectangle(borderPen, bx, by, boxW - 1, boxH - 1);
                g.DrawLine(borderPen, bx, by + previewSize, bx + boxW - 1, by + previewSize);
            }
            g.SmoothingMode = prevSmooth;
        }

        private static Point SnapLineEndpoint(Point anchor, Point target)
        {
            double dx = target.X - anchor.X;
            double dy = target.Y - anchor.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1.0) return target;
            double angle = Math.Atan2(dy, dx);
            double snapped = Math.Round(angle / (Math.PI / 4.0)) * (Math.PI / 4.0);
            int nx = anchor.X + (int)Math.Round(Math.Cos(snapped) * len);
            int ny = anchor.Y + (int)Math.Round(Math.Sin(snapped) * len);
            return new Point(nx, ny);
        }

        private static Point ClampPoint(Point p, Rectangle bounds)
        {
            int x = Math.Max(bounds.Left, Math.Min(bounds.Right, p.X));
            int y = Math.Max(bounds.Top, Math.Min(bounds.Bottom, p.Y));
            return new Point(x, y);
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                UnregisterEscHotkey();
                CleanupInlineText();
                if (screenBitmap != null) screenBitmap.Dispose();
                if (toolTip != null) toolTip.Dispose();
                if (blankCursor != null) { blankCursor.Dispose(); blankCursor = null; }
                if (blankCursorHandle != IntPtr.Zero) { DestroyIcon(blankCursorHandle); blankCursorHandle = IntPtr.Zero; }
            }
            base.Dispose(disposing);
        }
    }

    public class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
    }
}
