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

        private Button _btnDrawToggle;
        private Button _btnFreehand;
        private Button _btnRect;
        private Button _btnTriangle;
        private Button _btnCircle;
        private Button _btnArrow;
        private Button _btnEraser;
        private Button _btnColorSwatch;
        private Button _btnWidth;
        private Button _btnGifRegion;
        private Button _btnGifFull;
        private Button _btnKeyToggle;
        private Label _lblStatus;

        private bool _draggingForm;
        private Point _dragOffset;
        private int _widthIndex = 1; // 0=2px, 1=4px, 2=8px
        private readonly float[] _widths = { 2f, 4f, 8f };
        private readonly string[] _widthLabels = { "บาง", "กลาง", "หนา" };

        private static readonly Color BgDark = Color.FromArgb(30, 32, 40);
        private static readonly Color BtnNormal = Color.FromArgb(48, 52, 64);
        private static readonly Color BtnActive = Color.FromArgb(0, 122, 204);
        private static readonly Color BtnDanger = Color.FromArgb(200, 48, 48);

        public ToolbarForm()
        {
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

            Icon appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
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
                Text = "ClassCanvas - เครื่องมือช่วยสอน",
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => RestoreFromTray();
            var trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("แสดงแถบเครื่องมือ", null, (s, e) => RestoreFromTray());
            trayMenu.Items.Add("เปิดโฟลเดอร์ไฟล์", null, (s, e) => OpenOutputFolder());
            trayMenu.Items.Add("ออก", null, (s, e) => Close());
            _trayIcon.ContextMenuStrip = trayMenu;

            _gifTimer = new Timer { Interval = 250 };
            _gifTimer.Tick += GifTimer_Tick;

            _statusTimer = new Timer { Interval = 3500 };
            _statusTimer.Tick += (s, e) =>
            {
                _statusTimer.Stop();
                _lblStatus.Text = "พร้อมใช้งาน (Ctrl+Shift+D วาด | Ctrl+Shift+K โชว์ปุ่ม)";
            };

            UpdateShapeButtons();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeMethods.RegisterHotKey(Handle, HOTKEY_TOGGLE_DRAW, NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT, (uint)Keys.D);
            NativeMethods.RegisterHotKey(Handle, HOTKEY_UNDO_DRAW, NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT, (uint)Keys.Z);
            NativeMethods.RegisterHotKey(Handle, HOTKEY_REDO_DRAW, NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT, (uint)Keys.Y);
            NativeMethods.RegisterHotKey(Handle, HOTKEY_TOGGLE_KEYS, NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT, (uint)Keys.K);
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
            MakeIconButton(AppIconType.RegionShot, "จับภาพพื้นที่ (ปรับกรอบและวาดเพิ่มเติมได้)", x, y, s, (sd, e) => CaptureScreenshot(false));
            x += 37;
            MakeIconButton(AppIconType.FullShot, "จับภาพทั้งหน้าจอ", x, y, s, (sd, e) => CaptureScreenshot(true));
            x += 41;
            AddSep(mainPanel, x, y, h);
            x += 7;

            // 2. Drawing
            _btnDrawToggle = MakeIconButton(AppIconType.DrawToggle, "เปิด/ปิด โหมดวาดหน้าจอ (Ctrl+Shift+D)", x, y, s, (sd, e) => ToggleDrawMode());
            x += 37;
            _btnFreehand = MakeIconButton(AppIconType.Freehand, "ปากกาอิสระ", x, y, s, (sd, e) => SelectShape(DrawShapeType.Freehand));
            x += 37;
            _btnRect = MakeIconButton(AppIconType.Rectangle, "สี่เหลี่ยม", x, y, s, (sd, e) => SelectShape(DrawShapeType.Rectangle));
            x += 37;
            _btnTriangle = MakeIconButton(AppIconType.Triangle, "สามเหลี่ยม", x, y, s, (sd, e) => SelectShape(DrawShapeType.Triangle));
            x += 37;
            _btnCircle = MakeIconButton(AppIconType.Circle, "วงกลม", x, y, s, (sd, e) => SelectShape(DrawShapeType.Circle));
            x += 37;
            _btnArrow = MakeIconButton(AppIconType.Arrow, "ลูกศร", x, y, s, (sd, e) => SelectShape(DrawShapeType.Arrow));
            x += 37;
            _btnEraser = MakeIconButton(AppIconType.Eraser, "ยางลบ (ลบทั้งวัตถุ)", x, y, s, (sd, e) => SelectShape(DrawShapeType.Eraser));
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
            _toolTip.SetToolTip(_btnColorSwatch, "เลือกสีปากกา (กดเพื่อเปิดจานสี)");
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
            _toolTip.SetToolTip(_btnWidth, "ความหนาเส้น: " + _widthLabels[_widthIndex] + " (กดเพื่อเปลี่ยน)");
            x += 37;
            var btnUndo = MakeIconButton(AppIconType.Undo, "ย้อนกลับ (Ctrl+Shift+Z)", x, y, s, (sd, e) => _drawOverlay.Undo());
            x += 37;
            var btnRedo = MakeIconButton(AppIconType.Redo, "ทำซ้ำ (Ctrl+Shift+Y)", x, y, s, (sd, e) => _drawOverlay.Redo());
            x += 37;
            MakeIconButton(AppIconType.Clear, "ล้างเส้นทั้งหมด", x, y, s, (sd, e) => _drawOverlay.ClearAll());
            x += 41;
            AddSep(mainPanel, x, y, h);
            x += 7;

            // 3. GIF Recorder
            _btnGifRegion = MakeIconButton(AppIconType.GifRegion, "อัด GIF เฉพาะพื้นที่", x, y, 42, (sd, e) => ToggleGifRecording(false));
            _gifIdleIcon = _btnGifRegion.Image;
            x += 45;
            _btnGifFull = MakeIconButton(AppIconType.GifFull, "อัด GIF ทั้งหน้าจอ", x, y, s, (sd, e) => ToggleGifRecording(true));
            x += 41;
            AddSep(mainPanel, x, y, h);
            x += 7;

            // 4. Key OSD
            _btnKeyToggle = MakeIconButton(AppIconType.KeyOsd, "เปิด/ปิด แสดงปุ่มที่กดบนหน้าจอ (Ctrl+Shift+K)", x, y, s, (sd, e) => ToggleKeyOverlay());
            x += 41;

            // Utility: Folder, Help, Minimize, Close
            MakeIconButton(AppIconType.Folder, "เปิดโฟลเดอร์ที่บันทึก", x, y, s, (sd, e) => OpenOutputFolder());
            x += 37;
            MakeIconButton(AppIconType.Help, "คู่มือการใช้งานและคำอธิบายปุ่ม", x, y, s, (sd, e) => ShowHelpDialog());
            x += 37;
            MakeIconButton(AppIconType.Minimize, "ย่อลงถาดระบบ", x, y, s, (sd, e) => HideToTray());
            x += 37;
            var btnClose = MakeIconButton(AppIconType.Close, "ปิดโปรแกรม", x, y, s, (sd, e) => Close());
            btnClose.BackColor = Color.FromArgb(140, 40, 40);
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

        private void ShowStatus(string message)
        {
            _lblStatus.Text = message;
            _statusTimer.Stop();
            _statusTimer.Start();
        }

        private void CaptureScreenshot(bool fullScreen)
        {
            Bitmap capturedBmp = null;
            bool wasVisible = Visible;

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
                    using (var sel = new RegionSelectorForm("บันทึกภาพ", true, existingItems))
                    {
                        if (sel.ShowDialog() != DialogResult.OK || sel.CapturedImage == null)
                        {
                            _drawOverlay.Show();
                            Show();
                            EnsureToolbarOnTop();
                            return;
                        }
                        capturedBmp = new Bitmap(sel.CapturedImage);
                        _drawOverlay.ReplaceItems(sel.GetDrawItems());
                    }
                    _drawOverlay.Show();
                    Show();
                    EnsureToolbarOnTop();
                    Application.DoEvents();
                }

                Clipboard.SetImage(capturedBmp);

                using (var dlg = new SaveFileDialog())
                {
                    dlg.Title = "บันทึกภาพหน้าจอ";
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
                        ShowStatus("บันทึกภาพแล้ว + คัดลอกลง Clipboard: " + Path.GetFileName(dlg.FileName));
                    }
                    else
                    {
                        ShowStatus("คัดลอกภาพลง Clipboard แล้ว (ไม่ได้บันทึกไฟล์)");
                    }
                }
            }
            catch (Exception ex)
            {
                ShowStatus("เกิดข้อผิดพลาดในการจับภาพ: " + ex.Message);
            }
            finally
            {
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
            ShowStatus(next ? "โหมดวาดหน้าจอ: เปิด (วาดได้ทันที)" : "โหมดวาดหน้าจอ: ปิด (คลิกทะลุได้)");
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
                Text = "สีอื่นๆ...",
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
            _toolTip.SetToolTip(_btnWidth, "ความหนาเส้น: " + _widthLabels[_widthIndex] + " (กดเพื่อเปลี่ยน)");
            ShowStatus("ความหนาเส้น: " + _widthLabels[_widthIndex]);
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
                using (var sel = new RegionSelectorForm("เริ่มอัด GIF"))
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
            ShowStatus("กำลังอัด GIF... กดปุ่ม 'หยุด' เมื่อเสร็จสิ้น");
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
            ShowStatus("กำลังแปลงและบันทึกไฟล์ GIF กรุณารอสักครู่...");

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
                dlg.Title = "บันทึกไฟล์ GIF";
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
                ShowStatus("ยกเลิกการบันทึก GIF");
                return;
            }

            try
            {
                await Task.Run(() => rec.Save(savePath));
                ShowStatus("บันทึก GIF สำเร็จ: " + Path.GetFileName(savePath));
            }
            catch (Exception ex)
            {
                ShowStatus("บันทึก GIF ไม่สำเร็จ: " + ex.Message);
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
            ShowStatus(next ? "แสดงปุ่มกดบนหน้าจอ: เปิด" : "แสดงปุ่มกดบนหน้าจอ: ปิด");
        }

        private void OpenOutputFolder()
        {
            Process.Start("explorer.exe", _outputDir);
        }

        private void ShowHelpDialog()
        {
            using (var dlg = new Form())
            {
                dlg.Text = "ClassCanvas - คู่มือการใช้งาน";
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
                    new Tuple<AppIconType?, string, string>(AppIconType.RegionShot, "จับภาพพื้นที่", "ลากวงพื้นที่ (ปรับขนาด/ย้ายได้) และวาดเพิ่มเติมก่อนกด 'บันทึกภาพ'"),
                    new Tuple<AppIconType?, string, string>(AppIconType.FullShot, "จับภาพทั้งหน้าจอ", "จับภาพทั้งหน้าจอ คัดลอกลง Clipboard และเลือกที่บันทึกไฟล์"),
                    new Tuple<AppIconType?, string, string>(AppIconType.DrawToggle, "เปิด/ปิด โหมดวาดหน้าจอ", "สลับระหว่างโหมดวาดบนหน้าจอกับโหมดคลิกทะลุ (Ctrl+Shift+D)"),
                    new Tuple<AppIconType?, string, string>(AppIconType.Freehand, "ปากกาอิสระ & รูปทรง", "วาดเส้นอิสระ สี่เหลี่ยม สามเหลี่ยม วงกลม และลูกศร"),
                    new Tuple<AppIconType?, string, string>(AppIconType.Eraser, "ยางลบ", "คลิกหรือลากโดนเส้นใดๆ เพื่อลบวัตถุนั้นทั้งชิ้น"),
                    new Tuple<AppIconType?, string, string>(null, "ช่องสี & ความหนาเส้น", "กดช่องสีเพื่อเปิดจานสี และกด 'บาง/กลาง/หนา' เพื่อเปลี่ยนขนาดเส้น"),
                    new Tuple<AppIconType?, string, string>(AppIconType.Undo, "ย้อนกลับ / ทำซ้ำ / ล้าง", "Ctrl+Shift+Z ย้อนกลับ | Ctrl+Shift+Y ทำซ้ำ | ถังขยะ ล้างทั้งหมด"),
                    new Tuple<AppIconType?, string, string>(AppIconType.GifRegion, "อัด GIF (พื้นที่ / ทั้งจอ)", "อัดหน้าจอเป็นไฟล์ GIF วนลูป กดปุ่มแดงอีกครั้งเพื่อหยุดและเลือกที่บันทึก"),
                    new Tuple<AppIconType?, string, string>(AppIconType.KeyOsd, "โชว์ปุ่มที่กดบนหน้าจอ", "แสดงปุ่มคีย์บอร์ดและคีย์ผสมที่กดด้านล่างหน้าจอ (Ctrl+Shift+K)"),
                    new Tuple<AppIconType?, string, string>(AppIconType.Folder, "เปิดโฟลเดอร์ไฟล์", "เปิดโฟลเดอร์ล่าสุดที่ใช้บันทึกภาพหรือไฟล์ GIF")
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
                    Text = "เข้าใจแล้ว",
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

        private void HideToTray()
        {
            Hide();
            _trayIcon.ShowBalloonTip(1500, "ClassCanvas", "ย่อไว้ที่ถาดระบบแล้ว ดับเบิลคลิกไอคอนเพื่อเปิด", ToolTipIcon.Info);
        }

        private void RestoreFromTray()
        {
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
