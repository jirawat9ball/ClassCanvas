using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TeachTool
{
    internal sealed class ToolbarForm : Form
    {
        private const int HOTKEY_TOGGLE_DRAW = 1;
        private const int HOTKEY_UNDO_DRAW = 2;
        private const int HOTKEY_TOGGLE_KEYS = 3;
        private const int HOTKEY_REDO_DRAW = 4;

        private IntPtr _hotkeyHookId = IntPtr.Zero;
        private NativeMethods.LowLevelKeyboardProc _hotkeyHookProc;
        private bool _isCapturingScreenshot;

        private string _outputDir;
        private readonly DrawingOverlayForm _drawOverlay;
        private readonly KeyOverlayForm _keyOverlay;
        private readonly NotifyIcon _trayIcon;
        private readonly Timer _gifTimer;
        private readonly Timer _statusTimer;
        private readonly ToolTip _toolTip;
        private Image _gifIdleIcon;

        private GifRecorder _gifRecorder;
        private RecordingBorderForm _recBorder;
        private DateTime _recStartTime;

        private Button _btnShotRegion;
        private Button _btnShotFull;
        private Button _btnDrawToggle;
        private Button _btnFreehand;
        private Button _btnRect;
        private Button _btnTriangle;
        private Button _btnCircle;
        private Button _btnArrow;
        private Button _btnText;
        private Button _btnEraser;
        private Button _btnColorSwatch;
        private Button _btnWidth;
        private Button _btnUndo;
        private Button _btnRedo;
        private Button _btnClear;
        private Button _btnGifRegion;
        private Button _btnGifFull;
        private Button _btnKeyToggle;
        private Button _btnFolder;
        private Button _btnHelp;
        private Button _btnLang;
        private Button _btnMinimize;
        private Button _btnClose;
        private ToolStripMenuItem _trayShowItem;
        private ToolStripMenuItem _trayStartupItem;
        private ToolStripMenuItem _trayFolderItem;
        private ToolStripMenuItem _trayExitItem;
        private Label _lblStatus;
        private bool _allowVisible = true;

        private bool _draggingForm;
        private Point _dragOffset;
        private int _widthIndex = 1; // 0=2px, 1=4px, 2=8px
        private readonly float[] _widths = { 2f, 4f, 8f };
        private readonly string[] _widthLabels = { "บาง", "กลาง", "หนา" };

        private static readonly Color BgDark = Color.FromArgb(30, 32, 40);
        private static readonly Color BtnNormal = Color.FromArgb(48, 52, 64);
        private static readonly Color BtnActive = Color.FromArgb(0, 122, 204);
        private static readonly Color BtnDanger = Color.FromArgb(200, 48, 48);

        public ToolbarForm(bool startMinimized = false)
        {
            _allowVisible = !startMinimized;
            StartupManager.EnsureDefaultEnabledOnce();
            _outputDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                "ClassCanvas");
            Directory.CreateDirectory(_outputDir);

            _drawOverlay = new DrawingOverlayForm();
            _drawOverlay.Show();
            _drawOverlay.SetInteractive(false);

            _keyOverlay = new KeyOverlayForm();

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Owner = _drawOverlay;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = BgDark;
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            Height = 76;
            Width = 980;

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + 12);

            Icon appIcon = IconFactory.CreateTrayIcon(32);
            Icon = appIcon;

            _toolTip = new ToolTip
            {
                InitialDelay = 250,
                ReshowDelay = 100,
                AutoPopDelay = 4000
            };

            BuildUI();

            _trayIcon = new NotifyIcon
            {
                Icon = appIcon,
                Text = L10n.T("ClassCanvas - เครื่องมือช่วยสอน", "ClassCanvas - Teaching Tool"),
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => RestoreFromTray();
            var trayMenu = new ContextMenuStrip();
            _trayShowItem = new ToolStripMenuItem(L10n.T("แสดงแถบเครื่องมือ", "Show Toolbar"), null, (s, e) => RestoreFromTray());
            _trayStartupItem = new ToolStripMenuItem(L10n.T("เปิดอัตโนมัติพร้อม Windows", "Run at Windows Startup"), null, (s, e) => ToggleStartup())
            {
                Checked = StartupManager.IsEnabled()
            };
            _trayFolderItem = new ToolStripMenuItem(L10n.T("เปิดโฟลเดอร์ไฟล์", "Open Output Folder"), null, (s, e) => OpenOutputFolder());
            _trayExitItem = new ToolStripMenuItem(L10n.T("ออก", "Exit"), null, (s, e) => Close());
            trayMenu.Items.Add(_trayShowItem);
            trayMenu.Items.Add(_trayStartupItem);
            trayMenu.Items.Add(_trayFolderItem);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(_trayExitItem);
            _trayIcon.ContextMenuStrip = trayMenu;

            _gifTimer = new Timer { Interval = 250 };
            _gifTimer.Tick += GifTimer_Tick;

            _statusTimer = new Timer { Interval = 3500 };
            _statusTimer.Tick += (s, e) =>
            {
                _statusTimer.Stop();
                _lblStatus.Text = GetReadyStatusText();
            };

            ApplyLanguage();
            UpdateShapeButtons();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeMethods.RegisterHotKey(Handle, HOTKEY_TOGGLE_DRAW, NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT, (uint)Keys.D);
            NativeMethods.RegisterHotKey(Handle, HOTKEY_UNDO_DRAW, NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT, (uint)Keys.Z);
            NativeMethods.RegisterHotKey(Handle, HOTKEY_REDO_DRAW, NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT, (uint)Keys.Y);
            NativeMethods.RegisterHotKey(Handle, HOTKEY_TOGGLE_KEYS, NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT, (uint)Keys.K);

            if (_hotkeyHookId == IntPtr.Zero)
            {
                _hotkeyHookProc = HotkeyHookCallback;
                _hotkeyHookId = NativeMethods.SetWindowsHookEx(
                    NativeMethods.WH_KEYBOARD_LL,
                    _hotkeyHookProc,
                    NativeMethods.GetModuleHandle(null),
                    0);
            }
        }

        private IntPtr HotkeyHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && (wParam == (IntPtr)NativeMethods.WM_KEYDOWN || wParam == (IntPtr)NativeMethods.WM_SYSKEYDOWN))
            {
                var hookStruct = System.Runtime.InteropServices.Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
                if (hookStruct.vkCode == (uint)Keys.PrintScreen)
                {
                    bool ctrl = (NativeMethods.GetAsyncKeyState(0x11) & 0x8000) != 0;
                    bool shift = (NativeMethods.GetAsyncKeyState(0x10) & 0x8000) != 0;
                    bool alt = (NativeMethods.GetAsyncKeyState(0x12) & 0x8000) != 0;
                    bool win = (NativeMethods.GetAsyncKeyState(0x5B) & 0x8000) != 0 || (NativeMethods.GetAsyncKeyState(0x5C) & 0x8000) != 0;

                    if (!ctrl && !shift && !alt && !win)
                    {
                        if (!_isCapturingScreenshot && IsHandleCreated && !IsDisposed)
                        {
                            BeginInvoke((Action)(() => CaptureScreenshot(false)));
                        }
                        return new IntPtr(1);
                    }
                }
            }
            return NativeMethods.CallNextHookEx(_hotkeyHookId, nCode, wParam, lParam);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HOTKEY_TOGGLE_DRAW) ToggleDrawMode();
                else if (id == HOTKEY_UNDO_DRAW) _drawOverlay.Undo();
                else if (id == HOTKEY_REDO_DRAW) _drawOverlay.Redo();
                else if (id == HOTKEY_TOGGLE_KEYS) ToggleKeyOverlay();
            }
            base.WndProc(ref m);
        }

        private void BuildUI()
        {
            var mainPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 6, 8, 4) };
            mainPanel.MouseDown += DragStart;
            mainPanel.MouseMove += DragMove;
            mainPanel.MouseUp += DragEnd;
            Controls.Add(mainPanel);

            int x = 8;
            int y = 6;
            int h = 34;
            int s = 34;

            // Drag handle
            var lblGrip = new Label
            {
                Text = "⋮⋮",
                ForeColor = Color.Gray,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                Location = new Point(x, y + 4),
                Size = new Size(18, 26),
                Cursor = Cursors.SizeAll
            };
            lblGrip.MouseDown += DragStart;
            lblGrip.MouseMove += DragMove;
            lblGrip.MouseUp += DragEnd;
            mainPanel.Controls.Add(lblGrip);
            x += 20;

            // 1. Screenshot
            _btnShotRegion = MakeIconButton(AppIconType.RegionShot, "", x, y, s, (sd, e) => CaptureScreenshot(false));
            x += 37;
            _btnShotFull = MakeIconButton(AppIconType.FullShot, "", x, y, s, (sd, e) => CaptureScreenshot(true));
            x += 41;
            AddSep(mainPanel, x, y, h);
            x += 7;

            // 2. Drawing
            _btnDrawToggle = MakeIconButton(AppIconType.DrawToggle, "", x, y, s, (sd, e) => ToggleDrawMode());
            x += 37;
            _btnFreehand = MakeIconButton(AppIconType.Freehand, "", x, y, s, (sd, e) => SelectShape(DrawShapeType.Freehand));
            x += 37;
            _btnRect = MakeIconButton(AppIconType.Rectangle, "", x, y, s, (sd, e) => SelectShape(DrawShapeType.Rectangle));
            x += 37;
            _btnTriangle = MakeIconButton(AppIconType.Triangle, "", x, y, s, (sd, e) => SelectShape(DrawShapeType.Triangle));
            x += 37;
            _btnCircle = MakeIconButton(AppIconType.Circle, "", x, y, s, (sd, e) => SelectShape(DrawShapeType.Circle));
            x += 37;
            _btnArrow = MakeIconButton(AppIconType.Arrow, "", x, y, s, (sd, e) => SelectShape(DrawShapeType.Arrow));
            x += 37;
            _btnText = MakeIconButton(AppIconType.Text, "", x, y, s, (sd, e) => SelectShape(DrawShapeType.Text));
            x += 37;
            _btnEraser = MakeIconButton(AppIconType.Eraser, "", x, y, s, (sd, e) => SelectShape(DrawShapeType.Eraser));
            x += 39;

            // Compact Color Swatch (expands popup palette on click)
            _btnColorSwatch = new Button
            {
                Location = new Point(x, y),
                Size = new Size(s, h),
                BackColor = _drawOverlay.CurrentColor,
                ForeColor = GetContrastColor(_drawOverlay.CurrentColor),
                Text = "▾",
                TextAlign = ContentAlignment.BottomRight,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold)
            };
            _btnColorSwatch.FlatAppearance.BorderSize = 2;
            _btnColorSwatch.FlatAppearance.BorderColor = Color.FromArgb(200, 210, 230);
            _btnColorSwatch.Click += (sd, e) => ShowColorPopup();
            mainPanel.Controls.Add(_btnColorSwatch);
            x += 38;

            _btnWidth = new Button
            {
                Location = new Point(x, y),
                Size = new Size(s, h),
                BackColor = BtnNormal,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Image = IconFactory.CreateBrushSizeIcon(_widthIndex, Color.White, 20),
                ImageAlign = ContentAlignment.MiddleCenter
            };
            _btnWidth.FlatAppearance.BorderSize = 1;
            _btnWidth.FlatAppearance.BorderColor = Color.FromArgb(72, 78, 94);
            _btnWidth.Click += (sd, e) => CycleWidth();
            mainPanel.Controls.Add(_btnWidth);
            x += 37;
            _btnUndo = MakeIconButton(AppIconType.Undo, "", x, y, s, (sd, e) => _drawOverlay.Undo());
            x += 37;
            _btnRedo = MakeIconButton(AppIconType.Redo, "", x, y, s, (sd, e) => _drawOverlay.Redo());
            x += 37;
            _btnClear = MakeIconButton(AppIconType.Clear, "", x, y, s, (sd, e) => _drawOverlay.ClearAll());
            x += 41;
            AddSep(mainPanel, x, y, h);
            x += 7;

            // 3. GIF Recorder
            _btnGifRegion = MakeIconButton(AppIconType.GifRegion, "", x, y, 42, (sd, e) => ToggleGifRecording(false));
            _gifIdleIcon = _btnGifRegion.Image;
            x += 45;
            _btnGifFull = MakeIconButton(AppIconType.GifFull, "", x, y, s, (sd, e) => ToggleGifRecording(true));
            x += 41;
            AddSep(mainPanel, x, y, h);
            x += 7;

            // 4. Key OSD
            _btnKeyToggle = MakeIconButton(AppIconType.KeyOsd, "", x, y, s, (sd, e) => ToggleKeyOverlay());
            x += 41;

            // Utility: Folder, Help, Language, Minimize, Close
            _btnFolder = MakeIconButton(AppIconType.Folder, "", x, y, s, (sd, e) => OpenOutputFolder());
            x += 37;
            _btnHelp = MakeIconButton(AppIconType.Help, "", x, y, s, (sd, e) => ShowHelpDialog());
            x += 37;
            _btnLang = MakeButton("TH", x, y, s, h, (sd, e) => ToggleLanguage());
            x += 37;
            _btnMinimize = MakeIconButton(AppIconType.Minimize, "", x, y, s, (sd, e) => HideToTray());
            x += 37;
            _btnClose = MakeIconButton(AppIconType.Close, "", x, y, s, (sd, e) => Close());
            _btnClose.BackColor = Color.FromArgb(140, 40, 40);
            x += 42;

            Width = Math.Max(x + 6, 740);

            _lblStatus = new Label
            {
                Location = new Point(10, 46),
                Size = new Size(Width - 20, 22),
                ForeColor = Color.FromArgb(180, 200, 225),
                Font = new Font("Segoe UI", 8.5f),
                Text = "พร้อมใช้งาน (Ctrl+Shift+D วาด | Ctrl+Shift+K โชว์ปุ่ม)"
            };
            _lblStatus.MouseDown += DragStart;
            _lblStatus.MouseMove += DragMove;
            _lblStatus.MouseUp += DragEnd;
            mainPanel.Controls.Add(_lblStatus);
        }

        private Button MakeIconButton(AppIconType iconType, string tooltip, int x, int y, int w, EventHandler onClick)
        {
            var btn = new Button
            {
                Location = new Point(x, y),
                Size = new Size(w, 34),
                BackColor = BtnNormal,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Image = IconFactory.Create(iconType, Color.White, 20),
                ImageAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Margin = Padding.Empty
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = Color.FromArgb(72, 78, 94);
            btn.Click += onClick;
            _toolTip.SetToolTip(btn, tooltip);
            Controls[0].Controls.Add(btn);
            return btn;
        }

        private Button MakeButton(string text, int x, int y, int w, int h, EventHandler onClick)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = BtnNormal,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Margin = Padding.Empty
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = Color.FromArgb(72, 78, 94);
            btn.Click += onClick;
            Controls[0].Controls.Add(btn);
            return btn;
        }

        private static void AddSep(Control parent, int x, int y, int h)
        {
            parent.Controls.Add(new Panel
            {
                Location = new Point(x, y + 4),
                Size = new Size(1, h - 8),
                BackColor = Color.FromArgb(70, 74, 88)
            });
        }

        private void DragStart(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _draggingForm = true;
                _dragOffset = e.Location;
            }
        }

        private void DragMove(object sender, MouseEventArgs e)
        {
            if (_draggingForm)
            {
                Point screenPos = ((Control)sender).PointToScreen(e.Location);
                Location = new Point(screenPos.X - _dragOffset.X, screenPos.Y - _dragOffset.Y);
            }
        }

        private void DragEnd(object sender, MouseEventArgs e)
        {
            _draggingForm = false;
        }

        private string GetReadyStatusText()
        {
            return L10n.T(
                "พร้อมใช้งาน (PrintScreen จับภาพ | Ctrl+Shift+D วาด | Ctrl+Shift+K โชว์ปุ่ม)",
                "Ready (PrintScreen Snap | Ctrl+Shift+D Draw | Ctrl+Shift+K Show Keys)");
        }

        private string GetWidthLabel(int idx)
        {
            string[] th = { "บาง", "กลาง", "หนา" };
            string[] en = { "Thin", "Medium", "Thick" };
            return L10n.Current == AppLanguage.Thai ? th[idx] : en[idx];
        }

        private void ToggleLanguage()
        {
            L10n.Toggle();
            ApplyLanguage();
            ShowStatus(L10n.T("เปลี่ยนภาษาเป็น: ภาษาไทย", "Language switched to: English"));
        }

        private void ApplyLanguage()
        {
            _btnLang.Text = L10n.Current == AppLanguage.Thai ? "TH" : "EN";

            _toolTip.SetToolTip(_btnShotRegion, L10n.T("จับภาพพื้นที่ (PrintScreen)", "Region Screenshot (PrintScreen)"));
            _toolTip.SetToolTip(_btnShotFull, L10n.T("จับภาพทั้งหน้าจอ", "Fullscreen Screenshot"));
            _toolTip.SetToolTip(_btnDrawToggle, L10n.T("เปิด/ปิด โหมดวาดหน้าจอ (Ctrl+Shift+D)", "Toggle Draw Mode (Ctrl+Shift+D)"));
            _toolTip.SetToolTip(_btnFreehand, L10n.T("ปากกาอิสระ", "Freehand Pen"));
            _toolTip.SetToolTip(_btnRect, L10n.T("สี่เหลี่ยม", "Rectangle"));
            _toolTip.SetToolTip(_btnTriangle, L10n.T("สามเหลี่ยม", "Triangle"));
            _toolTip.SetToolTip(_btnCircle, L10n.T("วงกลม", "Circle"));
            _toolTip.SetToolTip(_btnArrow, L10n.T("ลูกศร", "Arrow"));
            _toolTip.SetToolTip(_btnText, L10n.T("พิมพ์ข้อความ (ลากย้าย / ดับเบิลคลิกแก้ไข)", "Text Tool (drag to move / double-click to edit)"));
            _toolTip.SetToolTip(_btnEraser, L10n.T("ยางลบ (ลบทั้งวัตถุ)", "Eraser (Delete object)"));
            _toolTip.SetToolTip(_btnColorSwatch, L10n.T("เลือกสีปากกา (กดเพื่อเปิดจานสี)", "Brush Color (click to expand)"));
            _toolTip.SetToolTip(_btnWidth, L10n.T("ความหนาเส้น: ", "Brush Size: ") + GetWidthLabel(_widthIndex));
            _toolTip.SetToolTip(_btnUndo, L10n.T("ย้อนกลับ (Ctrl+Shift+Z)", "Undo (Ctrl+Shift+Z)"));
            _toolTip.SetToolTip(_btnRedo, L10n.T("ทำซ้ำ (Ctrl+Shift+Y)", "Redo (Ctrl+Shift+Y)"));
            _toolTip.SetToolTip(_btnClear, L10n.T("ล้างเส้นทั้งหมด", "Clear All"));
            _toolTip.SetToolTip(_btnGifRegion, L10n.T("อัด GIF เฉพาะพื้นที่", "Record Region GIF"));
            _toolTip.SetToolTip(_btnGifFull, L10n.T("อัด GIF ทั้งหน้าจอ", "Record Fullscreen GIF"));
            _toolTip.SetToolTip(_btnKeyToggle, L10n.T("เปิด/ปิด แสดงปุ่มที่กดบนหน้าจอ (Ctrl+Shift+K)", "Toggle Keystroke Display (Ctrl+Shift+K)"));
            _toolTip.SetToolTip(_btnFolder, L10n.T("เปิดโฟลเดอร์ที่บันทึก", "Open Output Folder"));
            _toolTip.SetToolTip(_btnHelp, L10n.T("คู่มือการใช้งานและคำอธิบายปุ่ม", "User Guide & Shortcuts"));
            _toolTip.SetToolTip(_btnLang, L10n.T("สลับภาษา (ไทย / English)", "Switch Language (Thai / English)"));
            _toolTip.SetToolTip(_btnMinimize, L10n.T("ย่อลงถาดระบบ", "Minimize to Tray"));
            _toolTip.SetToolTip(_btnClose, L10n.T("ปิดโปรแกรม", "Exit"));

            _trayIcon.Text = L10n.T("ClassCanvas - เครื่องมือช่วยสอน", "ClassCanvas - Teaching Tool");
            _trayShowItem.Text = L10n.T("แสดงแถบเครื่องมือ", "Show Toolbar");
            _trayStartupItem.Text = L10n.T("เปิดอัตโนมัติพร้อม Windows", "Run at Windows Startup");
            _trayFolderItem.Text = L10n.T("เปิดโฟลเดอร์ไฟล์", "Open Output Folder");
            _trayExitItem.Text = L10n.T("ออก", "Exit");
            _lblStatus.Text = GetReadyStatusText();
        }

        private void ShowStatus(string message)
        {
            _lblStatus.Text = message;
            _statusTimer.Stop();
            _statusTimer.Start();
        }

        private void CaptureScreenshot(bool fullScreen)
        {
            if (_isCapturingScreenshot) return;
            _isCapturingScreenshot = true;
            Bitmap capturedBmp = null;
            bool wasVisible = Visible;
            bool copyOnly = false;

            try
            {
                if (fullScreen)
                {
                    Hide();
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(120);

                    Rectangle region = SystemInformation.VirtualScreen;
                    capturedBmp = new Bitmap(region.Width, region.Height);
                    using (var g = Graphics.FromImage(capturedBmp))
                    {
                        g.CopyFromScreen(region.Location, Point.Empty, region.Size);
                    }
                    if (wasVisible) Show();
                }
                else
                {
                    Hide();
                    _drawOverlay.Hide();
                    Application.DoEvents();
                    var existingItems = _drawOverlay.CloneItems();
                    using (var sel = new RegionSelectorForm(L10n.T("บันทึกภาพ", "Save"), true, existingItems))
                    {
                        if (sel.ShowDialog() != DialogResult.OK || sel.CapturedImage == null)
                        {
                            _drawOverlay.Show();
                            Show();
                            EnsureToolbarOnTop();
                            return;
                        }
                        copyOnly = sel.CopyOnly;
                        capturedBmp = new Bitmap(sel.CapturedImage);
                        _drawOverlay.ReplaceItems(sel.GetDrawItems());
                    }
                    _drawOverlay.Show();
                    Show();
                    EnsureToolbarOnTop();
                    Application.DoEvents();
                }

                Clipboard.SetDataObject(new Bitmap(capturedBmp), true, 10, 50);

                if (copyOnly)
                {
                    string msg = L10n.T("คัดลอกภาพลง Clipboard แล้ว!", "Copied to Clipboard!");
                    ShowStatus(msg);
                    if (!_allowVisible)
                    {
                        _trayIcon.ShowBalloonTip(1500, "ClassCanvas", msg, ToolTipIcon.Info);
                    }
                    return;
                }

                using (var dlg = new SaveFileDialog())
                {
                    dlg.Title = L10n.T("บันทึกภาพหน้าจอ", "Save Screenshot");
                    dlg.Filter = "PNG Image (*.png)|*.png|JPEG Image (*.jpg)|*.jpg";
                    dlg.InitialDirectory = _outputDir;
                    dlg.FileName = string.Format("Screenshot_{0:yyyyMMdd_HHmmss}.png", DateTime.Now);
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        _outputDir = Path.GetDirectoryName(dlg.FileName);
                        string ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
                        var fmt = (ext == ".jpg" || ext == ".jpeg")
                            ? System.Drawing.Imaging.ImageFormat.Jpeg
                            : System.Drawing.Imaging.ImageFormat.Png;
                        capturedBmp.Save(dlg.FileName, fmt);
                        ShowStatus(L10n.T("บันทึกภาพแล้ว + คัดลอกลง Clipboard: ", "Saved + Copied to Clipboard: ") + Path.GetFileName(dlg.FileName));
                    }
                    else
                    {
                        ShowStatus(L10n.T("คัดลอกภาพลง Clipboard แล้ว (ไม่ได้บันทึกไฟล์)", "Copied to Clipboard (file not saved)"));
                    }
                }
            }
            catch (Exception ex)
            {
                ShowStatus(L10n.T("เกิดข้อผิดพลาดในการจับภาพ: ", "Screenshot error: ") + ex.Message);
            }
            finally
            {
                _isCapturingScreenshot = false;
                if (capturedBmp != null) capturedBmp.Dispose();
                if (fullScreen && wasVisible && !Visible) Show();
            }
        }

        private void ToggleDrawMode()
        {
            bool next = !_drawOverlay.IsInteractive;
            _drawOverlay.SetInteractive(next);
            _btnDrawToggle.BackColor = next ? BtnActive : BtnNormal;
            EnsureToolbarOnTop();
            ShowStatus(next
                ? L10n.T("โหมดวาดหน้าจอ: เปิด (วาดได้ทันที)", "Draw Mode: ON")
                : L10n.T("โหมดวาดหน้าจอ: ปิด (คลิกทะลุได้)", "Draw Mode: OFF (Click-through)"));
        }

        private void EnsureToolbarOnTop()
        {
            if (IsHandleCreated)
            {
                NativeMethods.SetWindowPos(
                    Handle,
                    new IntPtr(NativeMethods.HWND_TOPMOST),
                    0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            }
            BringToFront();
        }

        private void SelectShape(DrawShapeType shape)
        {
            _drawOverlay.CurrentShape = shape;
            if (!_drawOverlay.IsInteractive)
            {
                ToggleDrawMode();
            }
            UpdateShapeButtons();
        }

        private void UpdateShapeButtons()
        {
            DrawShapeType s = _drawOverlay.CurrentShape;
            _btnFreehand.BackColor = s == DrawShapeType.Freehand ? BtnActive : BtnNormal;
            _btnRect.BackColor = s == DrawShapeType.Rectangle ? BtnActive : BtnNormal;
            _btnTriangle.BackColor = s == DrawShapeType.Triangle ? BtnActive : BtnNormal;
            _btnCircle.BackColor = s == DrawShapeType.Circle ? BtnActive : BtnNormal;
            _btnArrow.BackColor = s == DrawShapeType.Arrow ? BtnActive : BtnNormal;
            _btnText.BackColor = s == DrawShapeType.Text ? BtnActive : BtnNormal;
            _btnEraser.BackColor = s == DrawShapeType.Eraser ? BtnActive : BtnNormal;
        }

        private void SelectColor(Color color)
        {
            _drawOverlay.CurrentColor = color;
            _btnColorSwatch.BackColor = color;
            _btnColorSwatch.ForeColor = GetContrastColor(color);
        }

        private void ShowColorPopup()
        {
            var dropDown = new ToolStripDropDown
            {
                Padding = Padding.Empty,
                Margin = Padding.Empty,
                BackColor = BgDark
            };

            var panel = new Panel
            {
                Size = new Size(162, 98),
                BackColor = Color.FromArgb(36, 39, 48),
                Padding = new Padding(6)
            };

            Color[] palette =
            {
                Color.Red, Color.Orange, Color.Yellow, Color.LimeGreen, Color.Cyan,
                Color.DeepSkyBlue, Color.BlueViolet, Color.HotPink, Color.White, Color.Black
            };

            for (int i = 0; i < palette.Length; i++)
            {
                Color col = palette[i];
                int row = i / 5;
                int colIdx = i % 5;
                var sw = new Button
                {
                    Location = new Point(8 + colIdx * 30, 8 + row * 28),
                    Size = new Size(26, 24),
                    BackColor = col,
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand
                };
                sw.FlatAppearance.BorderColor = Color.FromArgb(140, 150, 170);
                sw.Click += (s, e) =>
                {
                    SelectColor(col);
                    dropDown.Close();
                };
                panel.Controls.Add(sw);
            }

            var btnMore = new Button
            {
                Text = L10n.T("สีอื่นๆ...", "More colors..."),
                Location = new Point(8, 66),
                Size = new Size(146, 25),
                BackColor = BtnNormal,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnMore.FlatAppearance.BorderColor = Color.FromArgb(80, 86, 104);
            btnMore.Click += (s, e) =>
            {
                dropDown.Close();
                PickCustomColor();
            };
            panel.Controls.Add(btnMore);

            var host = new ToolStripControlHost(panel)
            {
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            dropDown.Items.Add(host);
            dropDown.Show(_btnColorSwatch, new Point(0, _btnColorSwatch.Height + 2));
        }

        private void PickCustomColor()
        {
            using (var dlg = new ColorDialog { Color = _drawOverlay.CurrentColor, FullOpen = true })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    SelectColor(dlg.Color);
                }
            }
        }

        private void CycleWidth()
        {
            _widthIndex = (_widthIndex + 1) % _widths.Length;
            _drawOverlay.CurrentWidth = _widths[_widthIndex];
            if (_btnWidth.Image != null) _btnWidth.Image.Dispose();
            _btnWidth.Image = IconFactory.CreateBrushSizeIcon(_widthIndex, Color.White, 20);
            _toolTip.SetToolTip(_btnWidth, L10n.T("ความหนาเส้น: ", "Brush Size: ") + GetWidthLabel(_widthIndex));
            ShowStatus(L10n.T("ความหนาเส้น: ", "Brush Size: ") + GetWidthLabel(_widthIndex));
        }

        private static Color GetContrastColor(Color c)
        {
            double luma = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
            return luma > 0.6 ? Color.Black : Color.White;
        }

        private void ToggleGifRecording(bool fullScreen)
        {
            if (_gifRecorder != null && _gifRecorder.IsRecording)
            {
                StopGifRecording();
                return;
            }

            Rectangle region;
            if (fullScreen)
            {
                region = Screen.PrimaryScreen.Bounds;
            }
            else
            {
                Hide();
                Application.DoEvents();
                using (var sel = new RegionSelectorForm(L10n.T("เริ่มอัด GIF", "Start GIF")))
                {
                    if (sel.ShowDialog() != DialogResult.OK)
                    {
                        Show();
                        return;
                    }
                    region = sel.SelectedRegion;
                }
                Show();
            }

            _recBorder = new RecordingBorderForm(region);
            _recBorder.Show();
            BringToFront();

            _gifRecorder = new GifRecorder(region, 10);
            _gifRecorder.Start();
            _recStartTime = DateTime.UtcNow;
            _gifTimer.Start();

            _btnGifRegion.BackColor = BtnDanger;
            _btnGifRegion.Image = null;
            _btnGifRegion.Text = "00:00";
            _btnGifFull.Enabled = false;
            ShowStatus(L10n.T("กำลังอัด GIF... กดปุ่มแดงเพื่อหยุด", "Recording GIF... Click red button to stop"));
        }

        private void GifTimer_Tick(object sender, EventArgs e)
        {
            if (_gifRecorder != null && _gifRecorder.IsRecording)
            {
                TimeSpan elapsed = DateTime.UtcNow - _recStartTime;
                _btnGifRegion.Text = string.Format("{0:00}:{1:00}", (int)elapsed.TotalMinutes, elapsed.Seconds);
            }
        }

        private async void StopGifRecording()
        {
            _gifTimer.Stop();
            _btnGifRegion.Enabled = false;
            _btnGifRegion.Text = "...";
            ShowStatus(L10n.T("กำลังแปลงและบันทึกไฟล์ GIF กรุณารอสักครู่...", "Encoding & saving GIF..."));

            if (_recBorder != null)
            {
                _recBorder.Close();
                _recBorder.Dispose();
                _recBorder = null;
            }

            GifRecorder rec = _gifRecorder;
            _gifRecorder = null;
            rec.StopCapture();

            string savePath = null;
            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = L10n.T("บันทึกไฟล์ GIF", "Save GIF");
                dlg.Filter = "GIF Animation (*.gif)|*.gif";
                dlg.InitialDirectory = _outputDir;
                dlg.FileName = string.Format("Recording_{0:yyyyMMdd_HHmmss}.gif", DateTime.Now);
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    savePath = dlg.FileName;
                    _outputDir = Path.GetDirectoryName(savePath);
                }
            }

            if (string.IsNullOrEmpty(savePath))
            {
                rec.Dispose();
                _btnGifRegion.BackColor = BtnNormal;
                _btnGifRegion.Text = "";
                _btnGifRegion.Image = _gifIdleIcon;
                _btnGifRegion.Enabled = true;
                _btnGifFull.Enabled = true;
                ShowStatus(L10n.T("ยกเลิกการบันทึก GIF", "GIF recording cancelled"));
                return;
            }

            try
            {
                await Task.Run(() => rec.Save(savePath));
                ShowStatus(L10n.T("บันทึก GIF สำเร็จ: ", "GIF saved: ") + Path.GetFileName(savePath));
            }
            catch (Exception ex)
            {
                ShowStatus(L10n.T("บันทึก GIF ไม่สำเร็จ: ", "GIF save failed: ") + ex.Message);
            }
            finally
            {
                if (rec != null) rec.Dispose();
                _btnGifRegion.BackColor = BtnNormal;
                _btnGifRegion.Text = "";
                _btnGifRegion.Image = _gifIdleIcon;
                _btnGifRegion.Enabled = true;
                _btnGifFull.Enabled = true;
            }
        }

        private void ToggleKeyOverlay()
        {
            bool next = !_keyOverlay.IsKeyDisplayEnabled;
            _keyOverlay.SetEnabled(next);
            _btnKeyToggle.BackColor = next ? BtnActive : BtnNormal;
            ShowStatus(next
                ? L10n.T("แสดงปุ่มกดบนหน้าจอ: เปิด", "Keystroke Display: ON")
                : L10n.T("แสดงปุ่มกดบนหน้าจอ: ปิด", "Keystroke Display: OFF"));
        }

        private void OpenOutputFolder()
        {
            Process.Start("explorer.exe", _outputDir);
        }

        private void ShowHelpDialog()
        {
            using (var dlg = new Form())
            {
                dlg.Text = L10n.T("ClassCanvas - คู่มือการใช้งาน", "ClassCanvas - User Guide");
                dlg.Icon = Icon;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.TopMost = true;
                dlg.BackColor = BgDark;
                dlg.ForeColor = Color.White;
                dlg.ClientSize = new Size(520, 470);

                var panel = new Panel
                {
                    Dock = DockStyle.Fill,
                    AutoScroll = true,
                    Padding = new Padding(14)
                };
                dlg.Controls.Add(panel);

                var entries = new[]
                {
                    new Tuple<AppIconType?, string, string>(AppIconType.RegionShot, L10n.T("จับภาพพื้นที่", "Region Screenshot"), L10n.T("ลากวงพื้นที่ (ปรับขนาด/ย้ายได้) และวาดเพิ่มเติมก่อนกดบันทึก", "Drag to select area (resize/move) and annotate before saving")),
                    new Tuple<AppIconType?, string, string>(AppIconType.FullShot, L10n.T("จับภาพทั้งหน้าจอ", "Fullscreen Screenshot"), L10n.T("จับภาพทั้งหน้าจอ คัดลอกลง Clipboard และเลือกที่บันทึกไฟล์", "Capture full screen, copy to Clipboard, and save file")),
                    new Tuple<AppIconType?, string, string>(AppIconType.DrawToggle, L10n.T("เปิด/ปิด โหมดวาดหน้าจอ", "Toggle Draw Mode"), L10n.T("สลับระหว่างโหมดวาดบนหน้าจอกับโหมดคลิกทะลุ (Ctrl+Shift+D)", "Switch between drawing on screen and click-through (Ctrl+Shift+D)")),
                    new Tuple<AppIconType?, string, string>(AppIconType.Freehand, L10n.T("ปากกาอิสระ & รูปทรง", "Freehand & Shapes"), L10n.T("วาดเส้นอิสระ สี่เหลี่ยม สามเหลี่ยม วงกลม และลูกศร", "Draw freehand, rectangle, triangle, circle, and arrow")),
                    new Tuple<AppIconType?, string, string>(AppIconType.Text, L10n.T("พิมพ์ข้อความ (T)", "Text Tool (T)"), L10n.T("คลิกเพื่อพิมพ์และปรับขนาด ลากเพื่อย้าย หรือดับเบิลคลิกเพื่อแก้ไข", "Click to type & resize, drag to move, double-click to edit")),
                    new Tuple<AppIconType?, string, string>(AppIconType.Eraser, L10n.T("ยางลบ", "Eraser"), L10n.T("คลิกหรือลากโดนเส้นใดๆ เพื่อลบวัตถุนั้นทั้งชิ้น", "Click or drag across any stroke/shape to delete the whole object")),
                    new Tuple<AppIconType?, string, string>(null, L10n.T("ช่องสี & ความหนาเส้น", "Color & Brush Size"), L10n.T("กดช่องสีเพื่อเปิดจานสี และกดจุดขนาดเพื่อเปลี่ยนความหนาเส้น", "Click color swatch for palette; click dot icon to cycle brush size")),
                    new Tuple<AppIconType?, string, string>(AppIconType.Undo, L10n.T("ย้อนกลับ / ทำซ้ำ / ล้าง", "Undo / Redo / Clear"), L10n.T("Ctrl+Shift+Z ย้อนกลับ | Ctrl+Shift+Y ทำซ้ำ | ถังขยะ ล้างทั้งหมด", "Ctrl+Shift+Z Undo | Ctrl+Shift+Y Redo | Trash Clear All")),
                    new Tuple<AppIconType?, string, string>(AppIconType.GifRegion, L10n.T("อัด GIF (พื้นที่ / ทั้งจอ)", "Record GIF (Region / Full)"), L10n.T("อัดหน้าจอเป็นไฟล์ GIF วนลูป กดปุ่มแดงอีกครั้งเพื่อหยุดและบันทึก", "Record looping GIF; click red button again to stop and save")),
                    new Tuple<AppIconType?, string, string>(AppIconType.KeyOsd, L10n.T("โชว์ปุ่มที่กดบนหน้าจอ", "Keystroke Display"), L10n.T("แสดงปุ่มคีย์บอร์ดและคีย์ผสมที่กดด้านล่างหน้าจอ (Ctrl+Shift+K)", "Show pressed keys and combos at bottom of screen (Ctrl+Shift+K)")),
                    new Tuple<AppIconType?, string, string>(AppIconType.Folder, L10n.T("เปิดโฟลเดอร์ไฟล์", "Open Output Folder"), L10n.T("เปิดโฟลเดอร์ล่าสุดที่ใช้บันทึกภาพหรือไฟล์ GIF", "Open the last folder used to save screenshots or GIFs"))
                };

                int y = 12;
                foreach (var item in entries)
                {
                    if (item.Item1.HasValue)
                    {
                        var pic = new PictureBox
                        {
                            Location = new Point(14, y + 4),
                            Size = new Size(24, 24),
                            SizeMode = PictureBoxSizeMode.CenterImage,
                            BackColor = BtnNormal,
                            Image = IconFactory.Create(item.Item1.Value, Color.White, 18)
                        };
                        panel.Controls.Add(pic);
                    }
                    else
                    {
                        var sw = new Panel
                        {
                            Location = new Point(14, y + 4),
                            Size = new Size(24, 24),
                            BackColor = _drawOverlay.CurrentColor
                        };
                        panel.Controls.Add(sw);
                    }

                    var lblTitle = new Label
                    {
                        Text = item.Item2,
                        Location = new Point(48, y),
                        Size = new Size(440, 18),
                        Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                        ForeColor = Color.FromArgb(110, 200, 255)
                    };
                    var lblDesc = new Label
                    {
                        Text = item.Item3,
                        Location = new Point(48, y + 19),
                        Size = new Size(440, 20),
                        Font = new Font("Segoe UI", 8.5f),
                        ForeColor = Color.FromArgb(220, 225, 235)
                    };
                    panel.Controls.Add(lblTitle);
                    panel.Controls.Add(lblDesc);
                    y += 42;
                }

                var btnOk = new Button
                {
                    Text = L10n.T("เข้าใจแล้ว", "OK"),
                    DialogResult = DialogResult.OK,
                    Location = new Point(210, y + 4),
                    Size = new Size(100, 32),
                    BackColor = BtnActive,
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnOk.FlatAppearance.BorderSize = 0;
                panel.Controls.Add(btnOk);

                dlg.ShowDialog(this);
            }
        }

        protected override void SetVisibleCore(bool value)
        {
            if (!_allowVisible)
            {
                value = false;
                if (!IsHandleCreated) CreateHandle();
            }
            base.SetVisibleCore(value);
        }

        private void ToggleStartup()
        {
            bool next = !StartupManager.IsEnabled();
            StartupManager.SetEnabled(next);
            _trayStartupItem.Checked = StartupManager.IsEnabled();
            ShowStatus(next
                ? L10n.T("เปิดใช้งานอัตโนมัติพร้อม Windows แล้ว", "Run at Windows Startup: ON")
                : L10n.T("ปิดการเปิดอัตโนมัติพร้อม Windows แล้ว", "Run at Windows Startup: OFF"));
        }

        private void HideToTray()
        {
            _allowVisible = false;
            Hide();
            _trayIcon.ShowBalloonTip(1500, "ClassCanvas", L10n.T("ย่อไว้ที่ถาดระบบแล้ว ดับเบิลคลิกไอคอนเพื่อเปิด", "Minimized to tray. Double-click icon to restore."), ToolTipIcon.Info);
        }

        private void RestoreFromTray()
        {
            _allowVisible = true;
            Show();
            BringToFront();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            Owner = null;

            NativeMethods.UnregisterHotKey(Handle, HOTKEY_TOGGLE_DRAW);
            NativeMethods.UnregisterHotKey(Handle, HOTKEY_UNDO_DRAW);
            NativeMethods.UnregisterHotKey(Handle, HOTKEY_REDO_DRAW);
            NativeMethods.UnregisterHotKey(Handle, HOTKEY_TOGGLE_KEYS);
            if (_hotkeyHookId != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_hotkeyHookId);
                _hotkeyHookId = IntPtr.Zero;
            }

            if (_gifRecorder != null)
            {
                _gifRecorder.Dispose();
                _gifRecorder = null;
            }
            if (_recBorder != null)
            {
                _recBorder.Close();
                _recBorder.Dispose();
            }
            _gifTimer.Dispose();
            _statusTimer.Dispose();
            _toolTip.Dispose();

            if (_keyOverlay != null && !_keyOverlay.IsDisposed)
            {
                _keyOverlay.SetEnabled(false);
                _keyOverlay.Close();
                _keyOverlay.Dispose();
            }
            if (_drawOverlay != null && !_drawOverlay.IsDisposed)
            {
                _drawOverlay.SetInteractive(false);
                _drawOverlay.Hide();
                _drawOverlay.Close();
                _drawOverlay.Dispose();
            }

            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            base.OnFormClosing(e);
            Application.ExitThread();
        }
    }
}
