using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace TeachTool
{
    internal sealed class RegionSelectorForm : Form
    {
        private enum DragMode
        {
            None,
            NewSelection,
            Move,
            ResizeTL,
            ResizeT,
            ResizeTR,
            ResizeR,
            ResizeBR,
            ResizeB,
            ResizeBL,
            ResizeL,
            DrawAnnotation
        }

        private const int HandleRadius = 6;

        private readonly bool _allowAnnotate;
        private readonly Bitmap _screenSnapshot;
        private readonly Bitmap _annoLayer;
        private readonly Panel _actionBar;
        private readonly ToolTip _toolTip;
        private readonly Button _btnConfirm;
        private readonly Button _btnCancel;

        private Button _btnSelectMode;
        private Button _btnFreehand;
        private Button _btnRect;
        private Button _btnTriangle;
        private Button _btnCircle;
        private Button _btnArrow;
        private Button _btnText;
        private Button _btnEraser;
        private Button _btnColor;

        private DragMode _dragMode = DragMode.None;
        private Point _dragStart;
        private Rectangle _rectBeforeDrag;
        private Rectangle _selectedRect;
        private bool _hasSelection;

        private bool _drawMode;
        private DrawShapeType _currentShape = DrawShapeType.Freehand;
        private Color _currentColor = Color.Red;
        private readonly float _currentWidth = 4f;
        private readonly List<DrawItem> _drawItems = new List<DrawItem>();
        private readonly List<DrawAction> _undoStack = new List<DrawAction>();
        private readonly List<DrawAction> _redoStack = new List<DrawAction>();
        private DrawItem _currentDrawItem;
        private DrawItem _draggingTextItem;
        private Point _textDragOffset;

        public Rectangle SelectedRegion { get; private set; }
        public Bitmap CapturedImage { get; private set; }
        public bool CopyOnly { get; private set; }

        public List<DrawItem> GetDrawItems()
        {
            return new List<DrawItem>(_drawItems);
        }

        public RegionSelectorForm(string confirmText = "บันทึก", bool allowAnnotate = false, List<DrawItem> initialItems = null)
        {
            _allowAnnotate = allowAnnotate;
            Rectangle bounds = SystemInformation.VirtualScreen;

            _screenSnapshot = new Bitmap(bounds.Width, bounds.Height);
            using (var g = Graphics.FromImage(_screenSnapshot))
            {
                g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
            }

            if (_allowAnnotate)
            {
                _annoLayer = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppPArgb);
                if (initialItems != null && initialItems.Count > 0)
                {
                    _drawItems.AddRange(initialItems);
                    RedrawAnnotationLayer();
                }
            }

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            TopMost = true;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            KeyPreview = true;

            _actionBar = new Panel
            {
                BackColor = Color.FromArgb(30, 32, 40),
                Height = 38,
                Visible = false
            };

            _toolTip = new ToolTip
            {
                InitialDelay = 200,
                ReshowDelay = 80,
                AutoPopDelay = 4000
            };

            int x = 6;
            int y = 4;
            int h = 30;
            int s = 30;

            if (_allowAnnotate)
            {
                _btnSelectMode = MakeBarIconButton(AppIconType.SelectBox, L10n.T("ปรับกรอบ (ย้าย/ย่อขยาย)", "Adjust Box (Move / Resize)"), x, y, s, h, Color.FromArgb(0, 122, 204), (sd, e) => SetDrawMode(false));
                x += 33;
                _btnFreehand = MakeBarIconButton(AppIconType.Freehand, L10n.T("ปากกาอิสระ", "Freehand Pen"), x, y, s, h, Color.FromArgb(48, 52, 64), (sd, e) => SelectDrawShape(DrawShapeType.Freehand));
                x += 33;
                _btnRect = MakeBarIconButton(AppIconType.Rectangle, L10n.T("สี่เหลี่ยม", "Rectangle"), x, y, s, h, Color.FromArgb(48, 52, 64), (sd, e) => SelectDrawShape(DrawShapeType.Rectangle));
                x += 33;
                _btnTriangle = MakeBarIconButton(AppIconType.Triangle, L10n.T("สามเหลี่ยม", "Triangle"), x, y, s, h, Color.FromArgb(48, 52, 64), (sd, e) => SelectDrawShape(DrawShapeType.Triangle));
                x += 33;
                _btnCircle = MakeBarIconButton(AppIconType.Circle, L10n.T("วงกลม", "Circle"), x, y, s, h, Color.FromArgb(48, 52, 64), (sd, e) => SelectDrawShape(DrawShapeType.Circle));
                x += 33;
                _btnArrow = MakeBarIconButton(AppIconType.Arrow, L10n.T("ลูกศร", "Arrow"), x, y, s, h, Color.FromArgb(48, 52, 64), (sd, e) => SelectDrawShape(DrawShapeType.Arrow));
                x += 33;
                _btnText = MakeBarIconButton(AppIconType.Text, L10n.T("พิมพ์ข้อความ (ลากย้าย / ดับเบิลคลิกแก้ไข)", "Text Tool (drag to move / double-click to edit)"), x, y, s, h, Color.FromArgb(48, 52, 64), (sd, e) => SelectDrawShape(DrawShapeType.Text));
                x += 33;
                _btnEraser = MakeBarIconButton(AppIconType.Eraser, L10n.T("ยางลบ (ลบทั้งวัตถุ)", "Eraser (Delete object)"), x, y, s, h, Color.FromArgb(48, 52, 64), (sd, e) => SelectDrawShape(DrawShapeType.Eraser));
                x += 35;

                _btnColor = new Button
                {
                    Location = new Point(x, y),
                    Size = new Size(s, h),
                    BackColor = _currentColor,
                    ForeColor = Color.White,
                    Text = "▾",
                    TextAlign = ContentAlignment.BottomRight,
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    Font = new Font("Segoe UI", 7.5f, FontStyle.Bold)
                };
                _btnColor.FlatAppearance.BorderSize = 2;
                _btnColor.FlatAppearance.BorderColor = Color.FromArgb(200, 210, 230);
                _btnColor.Click += (sd, e) => ShowColorPopup();
                _toolTip.SetToolTip(_btnColor, L10n.T("เลือกสีปากกา", "Choose Color"));
                _actionBar.Controls.Add(_btnColor);
                x += 34;

                MakeBarIconButton(AppIconType.Undo, L10n.T("ย้อนกลับ (Ctrl+Z)", "Undo (Ctrl+Z)"), x, y, s, h, Color.FromArgb(48, 52, 64), (sd, e) => UndoDraw());
                x += 33;
                MakeBarIconButton(AppIconType.Redo, L10n.T("ทำซ้ำ (Ctrl+Y)", "Redo (Ctrl+Y)"), x, y, s, h, Color.FromArgb(48, 52, 64), (sd, e) => RedoDraw());
                x += 36;
            }

            if (_allowAnnotate)
            {
                MakeBarIconButton(AppIconType.Copy, L10n.T("คัดลอกลง Clipboard ทันที (Ctrl+C)", "Copy to Clipboard (Ctrl+C)"), x, y, s, h, Color.FromArgb(22, 163, 74), (sd, e) => ConfirmSelection(true));
                x += 33;
            }

            _btnConfirm = MakeBarIconButton(_allowAnnotate ? AppIconType.Save : AppIconType.GifRegion, confirmText + " (Enter)", x, y, s, h, Color.FromArgb(0, 122, 204), (sd, e) => ConfirmSelection(false));
            x += 33;

            _btnCancel = MakeBarIconButton(AppIconType.Close, L10n.T("ยกเลิก (ESC)", "Cancel (ESC)"), x, y, s, h, Color.FromArgb(140, 44, 44), (sd, e) => CancelSelection());
            x += 36;

            _actionBar.Width = x;
            Controls.Add(_actionBar);
        }

        private Button MakeBarIconButton(AppIconType iconType, string tooltip, int x, int y, int w, int h, Color bg, EventHandler onClick)
        {
            var btn = new Button
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = bg,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Image = IconFactory.Create(iconType, Color.White, 18),
                ImageAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
                Margin = Padding.Empty
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = Color.FromArgb(72, 78, 94);
            btn.Click += onClick;
            _toolTip.SetToolTip(btn, tooltip);
            _actionBar.Controls.Add(btn);
            return btn;
        }

        private void ShowColorPopup()
        {
            var dropDown = new ToolStripDropDown
            {
                Padding = Padding.Empty,
                Margin = Padding.Empty,
                BackColor = Color.FromArgb(30, 32, 40)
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
                    PickColor(col);
                    dropDown.Close();
                };
                panel.Controls.Add(sw);
            }

            var btnMore = new Button
            {
                Text = L10n.T("สีอื่นๆ...", "More colors..."),
                Location = new Point(8, 66),
                Size = new Size(146, 25),
                BackColor = Color.FromArgb(48, 52, 64),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnMore.FlatAppearance.BorderColor = Color.FromArgb(80, 86, 104);
            btnMore.Click += (s, e) =>
            {
                dropDown.Close();
                OpenColorDialog();
            };
            panel.Controls.Add(btnMore);

            var host = new ToolStripControlHost(panel)
            {
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            dropDown.Items.Add(host);
            dropDown.Show(_btnColor, new Point(0, _btnColor.Height + 2));
        }

        private void SetDrawMode(bool draw)
        {
            _drawMode = draw;
            UpdateBarButtons();
            Cursor = _drawMode ? Cursors.Cross : Cursors.Default;
        }

        private void SelectDrawShape(DrawShapeType shape)
        {
            _currentShape = shape;
            SetDrawMode(true);
        }

        private void PickColor(Color c)
        {
            _currentColor = c;
            if (_btnColor != null)
            {
                _btnColor.BackColor = c;
                double luma = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
                _btnColor.ForeColor = luma > 0.6 ? Color.Black : Color.White;
            }
        }

        private void OpenColorDialog()
        {
            using (var dlg = new ColorDialog { Color = _currentColor, FullOpen = true })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    PickColor(dlg.Color);
                }
            }
        }

        private void UpdateBarButtons()
        {
            if (!_allowAnnotate) return;
            Color normal = Color.FromArgb(48, 52, 64);
            Color active = Color.FromArgb(0, 122, 204);

            _btnSelectMode.BackColor = !_drawMode ? active : normal;
            _btnFreehand.BackColor = (_drawMode && _currentShape == DrawShapeType.Freehand) ? active : normal;
            _btnRect.BackColor = (_drawMode && _currentShape == DrawShapeType.Rectangle) ? active : normal;
            _btnTriangle.BackColor = (_drawMode && _currentShape == DrawShapeType.Triangle) ? active : normal;
            _btnCircle.BackColor = (_drawMode && _currentShape == DrawShapeType.Circle) ? active : normal;
            _btnArrow.BackColor = (_drawMode && _currentShape == DrawShapeType.Arrow) ? active : normal;
            _btnText.BackColor = (_drawMode && _currentShape == DrawShapeType.Text) ? active : normal;
            _btnEraser.BackColor = (_drawMode && _currentShape == DrawShapeType.Eraser) ? active : normal;
        }

        private void UndoDraw()
        {
            DrawGeometry.ApplyUndo(_drawItems, _undoStack, _redoStack);
            RedrawAnnotationLayer();
            Invalidate();
        }

        private void RedoDraw()
        {
            DrawGeometry.ApplyRedo(_drawItems, _undoStack, _redoStack);
            RedrawAnnotationLayer();
            Invalidate();
        }

        private void ConfirmSelection(bool copyOnly = false)
        {
            if (!_hasSelection || _selectedRect.Width < 10 || _selectedRect.Height < 10) return;

            CopyOnly = copyOnly;

            Rectangle vs = SystemInformation.VirtualScreen;
            SelectedRegion = new Rectangle(
                vs.Left + _selectedRect.Left,
                vs.Top + _selectedRect.Top,
                _selectedRect.Width,
                _selectedRect.Height);

            if (_allowAnnotate)
            {
                var result = new Bitmap(_selectedRect.Width, _selectedRect.Height);
                using (var g = Graphics.FromImage(result))
                {
                    g.DrawImage(_screenSnapshot, new Rectangle(0, 0, _selectedRect.Width, _selectedRect.Height), _selectedRect, GraphicsUnit.Pixel);
                    if (_annoLayer != null)
                    {
                        g.DrawImage(_annoLayer, new Rectangle(0, 0, _selectedRect.Width, _selectedRect.Height), _selectedRect, GraphicsUnit.Pixel);
                    }
                }
                CapturedImage = result;
                if (copyOnly)
                {
                    try
                    {
                        Clipboard.SetDataObject(new Bitmap(result), true, 10, 50);
                    }
                    catch
                    {
                        // ToolbarForm will also retry setting clipboard
                    }
                }
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void CancelSelection()
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                CancelSelection();
            }
            else if (e.KeyCode == Keys.Enter && _hasSelection)
            {
                ConfirmSelection(false);
            }
            else if (_allowAnnotate && e.Control && e.KeyCode == Keys.C && _hasSelection)
            {
                ConfirmSelection(true);
            }
            else if (_allowAnnotate && e.Control && e.KeyCode == Keys.Z)
            {
                UndoDraw();
            }
            else if (_allowAnnotate && e.Control && e.KeyCode == Keys.Y)
            {
                RedoDraw();
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                CancelSelection();
                return;
            }

            if (e.Button != MouseButtons.Left) return;

            if (_allowAnnotate && _drawMode && _hasSelection)
            {
                if (_currentShape == DrawShapeType.Text)
                {
                    DrawItem hit = DrawGeometry.HitTestText(_drawItems, e.Location);
                    if (hit != null)
                    {
                        _dragMode = DragMode.DrawAnnotation;
                        _draggingTextItem = hit;
                        _textDragOffset = new Point(e.X - hit.Start.X, e.Y - hit.Start.Y);
                        base.OnMouseDown(e);
                        return;
                    }

                    using (var dlg = new TextInputPopup(PointToScreen(e.Location), "", 24f, _currentColor))
                    {
                        if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.EnteredText))
                        {
                            var item = new DrawItem
                            {
                                ShapeType = DrawShapeType.Text,
                                Color = _currentColor,
                                Width = _currentWidth,
                                Start = e.Location,
                                End = new Point(e.Location.X + 40, e.Location.Y + 30),
                                Text = dlg.EnteredText,
                                FontSize = dlg.SelectedFontSize
                            };
                            _drawItems.Add(item);
                            _undoStack.Add(new DrawAction { Type = DrawActionType.Add, Item = item, Index = _drawItems.Count - 1 });
                            _redoStack.Clear();
                            RedrawAnnotationLayer();
                            Invalidate();
                        }
                    }
                    base.OnMouseDown(e);
                    return;
                }

                _dragMode = DragMode.DrawAnnotation;
                if (_currentShape == DrawShapeType.Eraser)
                {
                    if (DrawGeometry.EraseAt(_drawItems, _undoStack, _redoStack, e.Location))
                    {
                        RedrawAnnotationLayer();
                        Invalidate();
                    }
                    base.OnMouseDown(e);
                    return;
                }

                _currentDrawItem = new DrawItem
                {
                    ShapeType = _currentShape,
                    Color = _currentColor,
                    Width = _currentWidth,
                    Start = e.Location,
                    End = e.Location
                };
                if (_currentShape == DrawShapeType.Freehand)
                {
                    _currentDrawItem.Points.Add(e.Location);
                }
                RedrawAnnotationLayer();
                Invalidate();
                base.OnMouseDown(e);
                return;
            }

            _dragStart = e.Location;
            _rectBeforeDrag = _selectedRect;

            if (_hasSelection)
            {
                _dragMode = HitTest(e.Location);
                if (_dragMode == DragMode.None)
                {
                    _dragMode = DragMode.NewSelection;
                    _selectedRect = new Rectangle(e.Location, Size.Empty);
                    _hasSelection = false;
                }
            }
            else
            {
                _dragMode = DragMode.NewSelection;
                _selectedRect = new Rectangle(e.Location, Size.Empty);
            }

            _actionBar.Visible = false;
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragMode == DragMode.DrawAnnotation)
            {
                if (_draggingTextItem != null)
                {
                    int w = _draggingTextItem.End.X - _draggingTextItem.Start.X;
                    int h = _draggingTextItem.End.Y - _draggingTextItem.Start.Y;
                    _draggingTextItem.Start = new Point(e.X - _textDragOffset.X, e.Y - _textDragOffset.Y);
                    _draggingTextItem.End = new Point(_draggingTextItem.Start.X + w, _draggingTextItem.Start.Y + h);
                    RedrawAnnotationLayer();
                    Invalidate();
                    base.OnMouseMove(e);
                    return;
                }

                if (_currentShape == DrawShapeType.Eraser)
                {
                    if (DrawGeometry.EraseAt(_drawItems, _undoStack, _redoStack, e.Location))
                    {
                        RedrawAnnotationLayer();
                        Invalidate();
                    }
                    base.OnMouseMove(e);
                    return;
                }

                if (_currentDrawItem == null)
                {
                    base.OnMouseMove(e);
                    return;
                }

                if (_currentDrawItem.ShapeType == DrawShapeType.Freehand)
                {
                    var pts = _currentDrawItem.Points;
                    if (pts.Count == 0 || ((pts[pts.Count - 1].X - e.X) * (pts[pts.Count - 1].X - e.X) + (pts[pts.Count - 1].Y - e.Y) * (pts[pts.Count - 1].Y - e.Y)) >= 16)
                    {
                        pts.Add(e.Location);
                    }
                }
                else
                {
                    _currentDrawItem.End = e.Location;
                }
                RedrawAnnotationLayer();
                Invalidate();
                base.OnMouseMove(e);
                return;
            }

            if (_dragMode == DragMode.None)
            {
                if (_drawMode && _hasSelection)
                {
                    if (_currentShape == DrawShapeType.Text && DrawGeometry.HitTestText(_drawItems, e.Location) != null)
                        Cursor = Cursors.SizeAll;
                    else
                        Cursor = _currentShape == DrawShapeType.Text ? Cursors.IBeam : Cursors.Cross;
                }
                else
                    Cursor = _hasSelection ? CursorForMode(HitTest(e.Location)) : Cursors.Cross;
                base.OnMouseMove(e);
                return;
            }

            int dx = e.X - _dragStart.X;
            int dy = e.Y - _dragStart.Y;

            if (_dragMode == DragMode.NewSelection)
            {
                int x = Math.Min(_dragStart.X, e.X);
                int y = Math.Min(_dragStart.Y, e.Y);
                int w = Math.Abs(dx);
                int h = Math.Abs(dy);
                _selectedRect = ClampRect(new Rectangle(x, y, w, h));
            }
            else if (_dragMode == DragMode.Move)
            {
                int nx = Math.Max(0, Math.Min(Width - _rectBeforeDrag.Width, _rectBeforeDrag.X + dx));
                int ny = Math.Max(0, Math.Min(Height - _rectBeforeDrag.Height, _rectBeforeDrag.Y + dy));
                _selectedRect = new Rectangle(nx, ny, _rectBeforeDrag.Width, _rectBeforeDrag.Height);
            }
            else
            {
                int left = _rectBeforeDrag.Left;
                int top = _rectBeforeDrag.Top;
                int right = _rectBeforeDrag.Right;
                int bottom = _rectBeforeDrag.Bottom;

                if (_dragMode == DragMode.ResizeTL || _dragMode == DragMode.ResizeL || _dragMode == DragMode.ResizeBL)
                    left = Math.Min(right - 10, Math.Max(0, _rectBeforeDrag.Left + dx));
                if (_dragMode == DragMode.ResizeTR || _dragMode == DragMode.ResizeR || _dragMode == DragMode.ResizeBR)
                    right = Math.Max(left + 10, Math.Min(Width, _rectBeforeDrag.Right + dx));
                if (_dragMode == DragMode.ResizeTL || _dragMode == DragMode.ResizeT || _dragMode == DragMode.ResizeTR)
                    top = Math.Min(bottom - 10, Math.Max(0, _rectBeforeDrag.Top + dy));
                if (_dragMode == DragMode.ResizeBL || _dragMode == DragMode.ResizeB || _dragMode == DragMode.ResizeBR)
                    bottom = Math.Max(top + 10, Math.Min(Height, _rectBeforeDrag.Bottom + dy));

                _selectedRect = new Rectangle(left, top, right - left, bottom - top);
            }

            Invalidate();
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragMode == DragMode.DrawAnnotation && e.Button == MouseButtons.Left)
            {
                _dragMode = DragMode.None;
                if (_draggingTextItem != null)
                {
                    _draggingTextItem = null;
                    base.OnMouseUp(e);
                    return;
                }
                if (_currentShape == DrawShapeType.Eraser || _currentDrawItem == null)
                {
                    base.OnMouseUp(e);
                    return;
                }

                if (_currentDrawItem.ShapeType == DrawShapeType.Freehand)
                {
                    if (_currentDrawItem.Points.Count == 1)
                    {
                        _currentDrawItem.Points.Add(new Point(e.X + 1, e.Y + 1));
                    }
                }
                else
                {
                    _currentDrawItem.End = e.Location;
                }
                _drawItems.Add(_currentDrawItem);
                _undoStack.Add(new DrawAction { Type = DrawActionType.Add, Item = _currentDrawItem, Index = _drawItems.Count - 1 });
                _redoStack.Clear();
                _currentDrawItem = null;
                RedrawAnnotationLayer();
                Invalidate();
                base.OnMouseUp(e);
                return;
            }

            if (_dragMode != DragMode.None && e.Button == MouseButtons.Left)
            {
                _dragMode = DragMode.None;
                _hasSelection = _selectedRect.Width >= 10 && _selectedRect.Height >= 10;
                if (_hasSelection)
                {
                    PositionActionBar();
                    _actionBar.Visible = true;
                }
                else
                {
                    _selectedRect = Rectangle.Empty;
                    _actionBar.Visible = false;
                }
                Invalidate();
            }
            base.OnMouseUp(e);
        }

        private void RedrawAnnotationLayer()
        {
            if (_annoLayer == null) return;
            using (var g = Graphics.FromImage(_annoLayer))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Empty);
                foreach (var item in _drawItems)
                {
                    DrawItemOnGraphics(g, item);
                }
                if (_currentDrawItem != null)
                {
                    DrawItemOnGraphics(g, _currentDrawItem);
                }
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (_allowAnnotate && _drawMode && _hasSelection && _currentShape == DrawShapeType.Text && e.Button == MouseButtons.Left)
            {
                DrawItem hit = DrawGeometry.HitTestText(_drawItems, e.Location);
                if (hit != null)
                {
                    using (var dlg = new TextInputPopup(PointToScreen(hit.Start), hit.Text, hit.FontSize, hit.Color))
                    {
                        if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.EnteredText))
                        {
                            hit.Text = dlg.EnteredText;
                            hit.FontSize = dlg.SelectedFontSize;
                            hit.Color = _currentColor;
                            RedrawAnnotationLayer();
                            Invalidate();
                        }
                    }
                }
            }
            base.OnMouseDoubleClick(e);
        }

        private static void DrawItemOnGraphics(Graphics g, DrawItem item)
        {
            if (item.ShapeType == DrawShapeType.Text)
            {
                DrawGeometry.DrawText(g, item);
                return;
            }

            if (item.ShapeType == DrawShapeType.Eraser)
            {
                if (item.Points.Count < 2) return;
                g.CompositingMode = CompositingMode.SourceCopy;
                using (var pen = new Pen(Color.Empty, Math.Max(14f, item.Width * 4f)))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, item.Points.ToArray());
                }
                g.CompositingMode = CompositingMode.SourceOver;
                return;
            }

            using (var pen = new Pen(item.Color, item.Width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                switch (item.ShapeType)
                {
                    case DrawShapeType.Freehand:
                        DrawGeometry.DrawFreehandSmooth(g, pen, item.Points);
                        break;
                    case DrawShapeType.Rectangle:
                        Rectangle rect = NormRect(item.Start, item.End);
                        if (rect.Width > 0 && rect.Height > 0) g.DrawRectangle(pen, rect);
                        break;
                    case DrawShapeType.Circle:
                        Rectangle er = NormRect(item.Start, item.End);
                        if (er.Width > 0 && er.Height > 0) g.DrawEllipse(pen, er);
                        break;
                    case DrawShapeType.Triangle:
                        Rectangle tr = NormRect(item.Start, item.End);
                        if (tr.Width > 0 && tr.Height > 0)
                        {
                            g.DrawPolygon(pen, new[]
                            {
                                new Point(tr.Left + tr.Width / 2, tr.Top),
                                new Point(tr.Right, tr.Bottom),
                                new Point(tr.Left, tr.Bottom)
                            });
                        }
                        break;
                    case DrawShapeType.Arrow:
                        float arrowSize = Math.Max(4f, item.Width * 1.4f);
                        using (var cap = new AdjustableArrowCap(arrowSize, arrowSize, true))
                        {
                            pen.CustomEndCap = cap;
                            g.DrawLine(pen, item.Start, item.End);
                        }
                        break;
                }
            }
        }

        private static Rectangle NormRect(Point a, Point b)
        {
            return new Rectangle(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
        }

        private DragMode HitTest(Point p)
        {
            if (!_hasSelection) return DragMode.None;

            Rectangle r = _selectedRect;
            int cx = r.Left + r.Width / 2;
            int cy = r.Top + r.Height / 2;

            if (NearPoint(p, r.Left, r.Top)) return DragMode.ResizeTL;
            if (NearPoint(p, cx, r.Top)) return DragMode.ResizeT;
            if (NearPoint(p, r.Right, r.Top)) return DragMode.ResizeTR;
            if (NearPoint(p, r.Right, cy)) return DragMode.ResizeR;
            if (NearPoint(p, r.Right, r.Bottom)) return DragMode.ResizeBR;
            if (NearPoint(p, cx, r.Bottom)) return DragMode.ResizeB;
            if (NearPoint(p, r.Left, r.Bottom)) return DragMode.ResizeBL;
            if (NearPoint(p, r.Left, cy)) return DragMode.ResizeL;
            if (r.Contains(p)) return DragMode.Move;

            return DragMode.None;
        }

        private static bool NearPoint(Point p, int x, int y)
        {
            return Math.Abs(p.X - x) <= HandleRadius + 3 && Math.Abs(p.Y - y) <= HandleRadius + 3;
        }

        private static Cursor CursorForMode(DragMode mode)
        {
            switch (mode)
            {
                case DragMode.ResizeTL:
                case DragMode.ResizeBR:
                    return Cursors.SizeNWSE;
                case DragMode.ResizeTR:
                case DragMode.ResizeBL:
                    return Cursors.SizeNESW;
                case DragMode.ResizeT:
                case DragMode.ResizeB:
                    return Cursors.SizeNS;
                case DragMode.ResizeL:
                case DragMode.ResizeR:
                    return Cursors.SizeWE;
                case DragMode.Move:
                    return Cursors.SizeAll;
                default:
                    return Cursors.Cross;
            }
        }

        private Rectangle ClampRect(Rectangle r)
        {
            int x = Math.Max(0, r.X);
            int y = Math.Max(0, r.Y);
            int right = Math.Min(Width, r.Right);
            int bottom = Math.Min(Height, r.Bottom);
            return new Rectangle(x, y, Math.Max(0, right - x), Math.Max(0, bottom - y));
        }

        private void PositionActionBar()
        {
            int bx = Math.Max(8, Math.Min(Width - _actionBar.Width - 8, _selectedRect.Right - _actionBar.Width));
            int by = _selectedRect.Bottom + 8;
            if (by + _actionBar.Height > Height - 8)
            {
                by = _selectedRect.Top - _actionBar.Height - 8;
            }
            if (by < 8)
            {
                by = _selectedRect.Bottom - _actionBar.Height - 8;
            }
            _actionBar.Location = new Point(bx, by);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;

            g.DrawImageUnscaled(_screenSnapshot, 0, 0);
            if (_annoLayer != null)
            {
                g.DrawImageUnscaled(_annoLayer, 0, 0);
            }

            using (var dimBrush = new SolidBrush(Color.FromArgb(125, 0, 0, 0)))
            {
                if (_selectedRect.Width > 0 && _selectedRect.Height > 0)
                {
                    g.FillRectangle(dimBrush, 0, 0, Width, _selectedRect.Top);
                    g.FillRectangle(dimBrush, 0, _selectedRect.Bottom, Width, Height - _selectedRect.Bottom);
                    g.FillRectangle(dimBrush, 0, _selectedRect.Top, _selectedRect.Left, _selectedRect.Height);
                    g.FillRectangle(dimBrush, _selectedRect.Right, _selectedRect.Top, Width - _selectedRect.Right, _selectedRect.Height);
                }
                else
                {
                    g.FillRectangle(dimBrush, 0, 0, Width, Height);
                }
            }

            if (_selectedRect.Width > 0 && _selectedRect.Height > 0)
            {
                using (var pen = new Pen(Color.DeepSkyBlue, 2f))
                {
                    pen.DashStyle = _hasSelection ? DashStyle.Solid : DashStyle.Dash;
                    g.DrawRectangle(pen, _selectedRect);
                }

                if (_hasSelection && !_drawMode)
                {
                    DrawHandles(g, _selectedRect);
                }

                string label = string.Format("{0} x {1}", _selectedRect.Width, _selectedRect.Height);
                using (var font = new Font("Segoe UI", 9.5f, FontStyle.Bold))
                using (var bg = new SolidBrush(Color.FromArgb(210, 20, 22, 28)))
                using (var fg = new SolidBrush(Color.White))
                {
                    SizeF sz = g.MeasureString(label, font);
                    int lx = _selectedRect.Left;
                    int ly = _selectedRect.Top - (int)sz.Height - 6;
                    if (ly < 4) ly = _selectedRect.Top + 6;
                    g.FillRectangle(bg, lx, ly, sz.Width + 10, sz.Height + 4);
                    g.DrawString(label, font, fg, lx + 5, ly + 2);
                }
            }
            else
            {
                string hint = L10n.T(
                    "ลากเมาส์เพื่อวงพื้นที่ที่ต้องการ (ปรับขนาด/ย้าย หรือวาดเพิ่มเติมได้ แล้วกด 'บันทึกภาพ' | ESC ยกเลิก)",
                    "Drag to select a region (resize/move or annotate, then click Save | ESC to cancel)");
                using (var font = new Font("Segoe UI", 12f, FontStyle.Bold))
                using (var bg = new SolidBrush(Color.FromArgb(190, 20, 22, 28)))
                using (var fg = new SolidBrush(Color.White))
                {
                    SizeF sz = g.MeasureString(hint, font);
                    float hx = (Width - sz.Width) / 2f;
                    g.FillRectangle(bg, hx - 12, 34, sz.Width + 24, sz.Height + 10);
                    g.DrawString(hint, font, fg, hx, 39f);
                }
            }
        }

        private static void DrawHandles(Graphics g, Rectangle r)
        {
            int cx = r.Left + r.Width / 2;
            int cy = r.Top + r.Height / 2;
            Point[] pts =
            {
                new Point(r.Left, r.Top),
                new Point(cx, r.Top),
                new Point(r.Right, r.Top),
                new Point(r.Right, cy),
                new Point(r.Right, r.Bottom),
                new Point(cx, r.Bottom),
                new Point(r.Left, r.Bottom),
                new Point(r.Left, cy)
            };

            using (var fill = new SolidBrush(Color.White))
            using (var border = new Pen(Color.DeepSkyBlue, 1.5f))
            {
                foreach (Point pt in pts)
                {
                    var hRect = new Rectangle(pt.X - 4, pt.Y - 4, 8, 8);
                    g.FillRectangle(fill, hRect);
                    g.DrawRectangle(border, hRect);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_screenSnapshot != null) _screenSnapshot.Dispose();
                if (_annoLayer != null) _annoLayer.Dispose();
                if (CapturedImage != null) CapturedImage.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
