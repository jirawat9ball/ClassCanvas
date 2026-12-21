using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TeachTool
{
    internal enum DrawShapeType
    {
        Freehand,
        Rectangle,
        Triangle,
        Circle,
        Arrow,
        Text,
        Eraser
    }

    internal sealed class DrawItem
    {
        public DrawShapeType ShapeType;
        public Color Color;
        public float Width;
        public List<Point> Points = new List<Point>();
        public Point Start;
        public Point End;
        public string Text;
        public float FontSize = 24f;
    }

    internal enum DrawActionType
    {
        Add,
        Remove
    }

    internal sealed class DrawAction
    {
        public DrawActionType Type;
        public DrawItem Item;
        public int Index;
    }

    internal static class DrawGeometry
    {
        public static bool EraseAt(List<DrawItem> items, List<DrawAction> undoStack, List<DrawAction> redoStack, Point p)
        {
            for (int i = items.Count - 1; i >= 0; i--)
            {
                DrawItem item = items[i];
                float tolerance = Math.Max(10f, item.Width + 6f);
                if (HitTest(item, p, tolerance))
                {
                    items.RemoveAt(i);
                    undoStack.Add(new DrawAction { Type = DrawActionType.Remove, Item = item, Index = i });
                    redoStack.Clear();
                    return true;
                }
            }
            return false;
        }

        public static void ApplyUndo(List<DrawItem> items, List<DrawAction> undoStack, List<DrawAction> redoStack)
        {
            if (undoStack.Count == 0) return;
            int last = undoStack.Count - 1;
            DrawAction act = undoStack[last];
            undoStack.RemoveAt(last);

            if (act.Type == DrawActionType.Add)
            {
                items.Remove(act.Item);
            }
            else
            {
                int idx = Math.Max(0, Math.Min(items.Count, act.Index));
                items.Insert(idx, act.Item);
            }
            redoStack.Add(act);
        }

        public static void ApplyRedo(List<DrawItem> items, List<DrawAction> undoStack, List<DrawAction> redoStack)
        {
            if (redoStack.Count == 0) return;
            int last = redoStack.Count - 1;
            DrawAction act = redoStack[last];
            redoStack.RemoveAt(last);

            if (act.Type == DrawActionType.Add)
            {
                int idx = Math.Max(0, Math.Min(items.Count, act.Index));
                items.Insert(idx, act.Item);
            }
            else
            {
                items.Remove(act.Item);
            }
            undoStack.Add(act);
        }

        public static bool HitTest(DrawItem item, Point p, float tolerance)
        {
            switch (item.ShapeType)
            {
                case DrawShapeType.Freehand:
                    for (int i = 0; i < item.Points.Count - 1; i++)
                    {
                        if (DistanceToSegment(p, item.Points[i], item.Points[i + 1]) <= tolerance)
                            return true;
                    }
                    return false;

                case DrawShapeType.Arrow:
                    return DistanceToSegment(p, item.Start, item.End) <= tolerance;

                case DrawShapeType.Rectangle:
                    Rectangle r = NormRect(item.Start, item.End);
                    Point tl = new Point(r.Left, r.Top);
                    Point tr = new Point(r.Right, r.Top);
                    Point br = new Point(r.Right, r.Bottom);
                    Point bl = new Point(r.Left, r.Bottom);
                    return DistanceToSegment(p, tl, tr) <= tolerance ||
                           DistanceToSegment(p, tr, br) <= tolerance ||
                           DistanceToSegment(p, br, bl) <= tolerance ||
                           DistanceToSegment(p, bl, tl) <= tolerance;

                case DrawShapeType.Triangle:
                    Rectangle trRect = NormRect(item.Start, item.End);
                    Point top = new Point(trRect.Left + trRect.Width / 2, trRect.Top);
                    Point bRight = new Point(trRect.Right, trRect.Bottom);
                    Point bLeft = new Point(trRect.Left, trRect.Bottom);
                    return DistanceToSegment(p, top, bRight) <= tolerance ||
                           DistanceToSegment(p, bRight, bLeft) <= tolerance ||
                           DistanceToSegment(p, bLeft, top) <= tolerance;

                case DrawShapeType.Circle:
                    Rectangle er = NormRect(item.Start, item.End);
                    if (er.Width <= 0 || er.Height <= 0) return false;
                    float rx = er.Width / 2f;
                    float ry = er.Height / 2f;
                    float cx = er.Left + rx;
                    float cy = er.Top + ry;
                    const int segments = 36;
                    PointF prev = new PointF(cx + rx, cy);
                    for (int s = 1; s <= segments; s++)
                    {
                        double angle = (Math.PI * 2.0 * s) / segments;
                        PointF next = new PointF(cx + (float)(rx * Math.Cos(angle)), cy + (float)(ry * Math.Sin(angle)));
                        if (DistanceToSegment(p, prev, next) <= tolerance)
                            return true;
                        prev = next;
                    }
                    return false;

                case DrawShapeType.Text:
                    Rectangle trBox = NormRect(item.Start, item.End);
                    trBox.Inflate(6, 6);
                    return trBox.Contains(p);

                default:
                    return false;
            }
        }

        public static DrawItem HitTestText(List<DrawItem> items, Point p)
        {
            for (int i = items.Count - 1; i >= 0; i--)
            {
                if (items[i].ShapeType == DrawShapeType.Text && HitTest(items[i], p, 6f))
                {
                    return items[i];
                }
            }
            return null;
        }

        public static void DrawText(Graphics g, DrawItem item)
        {
            if (string.IsNullOrEmpty(item.Text)) return;
            float sz = item.FontSize > 0 ? item.FontSize : 24f;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var font = new Font("Segoe UI", sz, FontStyle.Bold))
            using (var brush = new SolidBrush(item.Color))
            {
                SizeF measured = g.MeasureString(item.Text, font);
                item.End = new Point(
                    item.Start.X + Math.Max(10, (int)Math.Ceiling(measured.Width)),
                    item.Start.Y + Math.Max(10, (int)Math.Ceiling(measured.Height)));
                g.DrawString(item.Text, font, brush, item.Start);
            }
        }

        private static Rectangle NormRect(Point a, Point b)
        {
            return new Rectangle(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
        }

        private static float DistanceToSegment(PointF p, PointF a, PointF b)
        {
            float dx = b.X - a.X;
            float dy = b.Y - a.Y;
            float lenSq = dx * dx + dy * dy;
            if (lenSq < 0.0001f)
            {
                float px = p.X - a.X;
                float py = p.Y - a.Y;
                return (float)Math.Sqrt(px * px + py * py);
            }
            float t = ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lenSq;
            t = Math.Max(0f, Math.Min(1f, t));
            float projX = a.X + t * dx;
            float projY = a.Y + t * dy;
            float distX = p.X - projX;
            float distY = p.Y - projY;
            return (float)Math.Sqrt(distX * distX + distY * distY);
        }

        public static void DrawFreehandSmooth(Graphics g, Pen pen, List<Point> points)
        {
            if (points == null || points.Count < 2) return;
            if (points.Count == 2)
            {
                g.DrawLine(pen, points[0], points[1]);
                return;
            }

            using (var path = new GraphicsPath())
            {
                PointF prevMid = new PointF(
                    (points[0].X + points[1].X) * 0.5f,
                    (points[0].Y + points[1].Y) * 0.5f);
                path.AddLine(points[0], prevMid);

                for (int i = 1; i < points.Count - 1; i++)
                {
                    PointF ctrl = points[i];
                    PointF nextMid = new PointF(
                        (ctrl.X + points[i + 1].X) * 0.5f,
                        (ctrl.Y + points[i + 1].Y) * 0.5f);

                    PointF c1 = new PointF(
                        prevMid.X + (2f / 3f) * (ctrl.X - prevMid.X),
                        prevMid.Y + (2f / 3f) * (ctrl.Y - prevMid.Y));
                    PointF c2 = new PointF(
                        nextMid.X + (2f / 3f) * (ctrl.X - nextMid.X),
                        nextMid.Y + (2f / 3f) * (ctrl.Y - nextMid.Y));

                    path.AddBezier(prevMid, c1, c2, nextMid);
                    prevMid = nextMid;
                }

                path.AddLine(prevMid, points[points.Count - 1]);
                g.DrawPath(pen, path);
            }
        }
    }

    internal sealed class TextInputPopup : Form
    {
        private readonly TextBox _txt;
        private readonly Label _lblSize;
        public string EnteredText { get { return _txt.Text; } }
        public float SelectedFontSize { get; private set; }

        public TextInputPopup(Point screenLocation, string initialText, float initialSize, Color textColor)
        {
            SelectedFontSize = Math.Max(12f, Math.Min(72f, initialSize));

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = Color.FromArgb(30, 32, 40);
            ForeColor = Color.White;
            Size = new Size(300, 96);

            Rectangle wa = SystemInformation.VirtualScreen;
            int x = Math.Max(wa.Left + 8, Math.Min(wa.Right - Width - 8, screenLocation.X));
            int y = Math.Max(wa.Top + 8, Math.Min(wa.Bottom - Height - 8, screenLocation.Y));
            Location = new Point(x, y);

            _txt = new TextBox
            {
                Location = new Point(8, 8),
                Size = new Size(284, 48),
                Multiline = true,
                AcceptsReturn = false,
                BackColor = Color.FromArgb(44, 48, 60),
                ForeColor = textColor.A == 0 ? Color.White : textColor,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Text = initialText ?? ""
            };
            _txt.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && !e.Shift)
                {
                    e.SuppressKeyPress = true;
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };

            var btnDec = MakeMiniBtn("A-", 8, 62, 34, (s, e) => AdjustSize(-4f));
            _lblSize = new Label
            {
                Location = new Point(45, 65),
                Size = new Size(46, 22),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Text = ((int)SelectedFontSize).ToString() + "pt"
            };
            var btnInc = MakeMiniBtn("A+", 94, 62, 34, (s, e) => AdjustSize(4f));

            var btnOk = MakeMiniBtn("✓", 218, 62, 36, (s, e) => { DialogResult = DialogResult.OK; Close(); });
            btnOk.BackColor = Color.FromArgb(0, 122, 204);
            var btnCancel = MakeMiniBtn("✕", 258, 62, 34, (s, e) => { DialogResult = DialogResult.Cancel; Close(); });
            btnCancel.BackColor = Color.FromArgb(140, 44, 44);

            Controls.Add(_txt);
            Controls.Add(btnDec);
            Controls.Add(_lblSize);
            Controls.Add(btnInc);
            Controls.Add(btnOk);
            Controls.Add(btnCancel);
        }

        private Button MakeMiniBtn(string text, int x, int y, int w, EventHandler onClick)
        {
            var b = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, 26),
                BackColor = Color.FromArgb(48, 52, 64),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(72, 78, 94);
            b.Click += onClick;
            return b;
        }

        private void AdjustSize(float delta)
        {
            SelectedFontSize = Math.Max(12f, Math.Min(72f, SelectedFontSize + delta));
            _lblSize.Text = ((int)SelectedFontSize).ToString() + "pt";
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _txt.Focus();
            _txt.SelectAll();
        }
    }

    internal sealed class DrawingOverlayForm : Form
    {
        private const int ULW_ALPHA = 0x02;
        private const byte AC_SRC_OVER = 0x00;
        private const byte AC_SRC_ALPHA = 0x01;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int x, y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE { public int cx, cy; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool UpdateLayeredWindow(
            IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", ExactSpelling = true)]
        private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        private readonly List<DrawItem> _items = new List<DrawItem>();
        private readonly List<DrawAction> _undoStack = new List<DrawAction>();
        private readonly List<DrawAction> _redoStack = new List<DrawAction>();
        private DrawItem _currentItem;
        private DrawItem _draggingTextItem;
        private Point _textDragOffset;
        private bool _isDrawing;
        private bool _interactive;

        public DrawShapeType CurrentShape { get; set; }
        public Color CurrentColor { get; set; }
        public float CurrentWidth { get; set; }
        public bool IsInteractive { get { return _interactive; } }

        public DrawingOverlayForm()
        {
            CurrentShape = DrawShapeType.Freehand;
            CurrentColor = Color.Red;
            CurrentWidth = 4f;
            Rectangle bounds = SystemInformation.VirtualScreen;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            TopMost = true;
            ShowInTaskbar = false;
            Cursor = Cursors.Cross;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
                if (!_interactive)
                {
                    cp.ExStyle |= NativeMethods.WS_EX_TRANSPARENT;
                }
                return cp;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RedrawLayered();
        }

        public void SetInteractive(bool interactive)
        {
            _interactive = interactive;
            if (IsHandleCreated)
            {
                NativeMethods.SetClickThrough(Handle, !interactive);
                RedrawLayered();
            }
        }

        public void Undo()
        {
            DrawGeometry.ApplyUndo(_items, _undoStack, _redoStack);
            RedrawLayered();
        }

        public void Redo()
        {
            DrawGeometry.ApplyRedo(_items, _undoStack, _redoStack);
            RedrawLayered();
        }

        public List<DrawItem> CloneItems()
        {
            var copy = new List<DrawItem>(_items.Count);
            foreach (var it in _items)
            {
                copy.Add(new DrawItem
                {
                    ShapeType = it.ShapeType,
                    Color = it.Color,
                    Width = it.Width,
                    Start = it.Start,
                    End = it.End,
                    Points = new List<Point>(it.Points)
                });
            }
            return copy;
        }

        public void ReplaceItems(List<DrawItem> items)
        {
            _items.Clear();
            _undoStack.Clear();
            _redoStack.Clear();
            if (items != null)
            {
                _items.AddRange(items);
            }
            RedrawLayered();
        }

        public void ClearAll()
        {
            _items.Clear();
            _undoStack.Clear();
            _redoStack.Clear();
            _currentItem = null;
            _isDrawing = false;
            RedrawLayered();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (!_interactive || e.Button != MouseButtons.Left) return;

            if (CurrentShape == DrawShapeType.Text)
            {
                DrawItem hit = DrawGeometry.HitTestText(_items, e.Location);
                if (hit != null)
                {
                    _isDrawing = true;
                    _draggingTextItem = hit;
                    _textDragOffset = new Point(e.X - hit.Start.X, e.Y - hit.Start.Y);
                    return;
                }

                float defaultSize = CurrentWidth <= 2f ? 16f : (CurrentWidth >= 8f ? 36f : 24f);
                using (var dlg = new TextInputPopup(PointToScreen(e.Location), "", defaultSize, CurrentColor))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.EnteredText))
                    {
                        var item = new DrawItem
                        {
                            ShapeType = DrawShapeType.Text,
                            Color = CurrentColor,
                            Width = CurrentWidth,
                            Start = e.Location,
                            End = new Point(e.Location.X + 40, e.Location.Y + 30),
                            Text = dlg.EnteredText,
                            FontSize = dlg.SelectedFontSize
                        };
                        _items.Add(item);
                        _undoStack.Add(new DrawAction { Type = DrawActionType.Add, Item = item, Index = _items.Count - 1 });
                        _redoStack.Clear();
                        RedrawLayered();
                    }
                }
                return;
            }

            _isDrawing = true;
            if (CurrentShape == DrawShapeType.Eraser)
            {
                if (DrawGeometry.EraseAt(_items, _undoStack, _redoStack, e.Location))
                {
                    RedrawLayered();
                }
                return;
            }

            _currentItem = new DrawItem
            {
                ShapeType = CurrentShape,
                Color = CurrentColor,
                Width = CurrentWidth,
                Start = e.Location,
                End = e.Location
            };
            if (CurrentShape == DrawShapeType.Freehand)
            {
                _currentItem.Points.Add(e.Location);
            }
            RedrawLayered();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (!_interactive || e.Button != MouseButtons.Left || CurrentShape != DrawShapeType.Text) return;

            DrawItem hit = DrawGeometry.HitTestText(_items, e.Location);
            if (hit != null)
            {
                using (var dlg = new TextInputPopup(PointToScreen(hit.Start), hit.Text, hit.FontSize, hit.Color))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.EnteredText))
                    {
                        hit.Text = dlg.EnteredText;
                        hit.FontSize = dlg.SelectedFontSize;
                        hit.Color = CurrentColor;
                        RedrawLayered();
                    }
                }
            }
            base.OnMouseDoubleClick(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!_isDrawing)
            {
                if (_interactive && CurrentShape == DrawShapeType.Text && DrawGeometry.HitTestText(_items, e.Location) != null)
                    Cursor = Cursors.SizeAll;
                else
                    Cursor = CurrentShape == DrawShapeType.Text ? Cursors.IBeam : Cursors.Cross;
                return;
            }

            if (_draggingTextItem != null)
            {
                int w = _draggingTextItem.End.X - _draggingTextItem.Start.X;
                int h = _draggingTextItem.End.Y - _draggingTextItem.Start.Y;
                _draggingTextItem.Start = new Point(e.X - _textDragOffset.X, e.Y - _textDragOffset.Y);
                _draggingTextItem.End = new Point(_draggingTextItem.Start.X + w, _draggingTextItem.Start.Y + h);
                RedrawLayered();
                return;
            }

            if (CurrentShape == DrawShapeType.Eraser)
            {
                if (DrawGeometry.EraseAt(_items, _undoStack, _redoStack, e.Location))
                {
                    RedrawLayered();
                }
                return;
            }

            if (_currentItem == null) return;

            if (_currentItem.ShapeType == DrawShapeType.Freehand)
            {
                var pts = _currentItem.Points;
                if (pts.Count == 0 || DistanceSq(pts[pts.Count - 1], e.Location) >= 16)
                {
                    pts.Add(e.Location);
                }
            }
            else
            {
                _currentItem.End = e.Location;
            }
            RedrawLayered();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!_isDrawing) return;
            _isDrawing = false;

            if (_draggingTextItem != null)
            {
                _draggingTextItem = null;
                return;
            }

            if (CurrentShape == DrawShapeType.Eraser || _currentItem == null) return;

            if (_currentItem.ShapeType == DrawShapeType.Freehand)
            {
                if (_currentItem.Points.Count == 1)
                {
                    _currentItem.Points.Add(new Point(e.X + 1, e.Y + 1));
                }
            }
            else
            {
                _currentItem.End = e.Location;
            }
            _items.Add(_currentItem);
            _undoStack.Add(new DrawAction { Type = DrawActionType.Add, Item = _currentItem, Index = _items.Count - 1 });
            _redoStack.Clear();
            _currentItem = null;
            RedrawLayered();
        }

        private static int DistanceSq(Point a, Point b)
        {
            int dx = a.X - b.X;
            int dy = a.Y - b.Y;
            return dx * dx + dy * dy;
        }

        public void RedrawLayered()
        {
            if (!IsHandleCreated || Width <= 0 || Height <= 0) return;

            using (var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    // Alpha=1 when interactive so Windows hit-tests the full screen for mouse input;
                    // Alpha=0 when pass-through.
                    g.Clear(_interactive ? Color.FromArgb(1, 0, 0, 0) : Color.FromArgb(0, 0, 0, 0));

                    foreach (var item in _items)
                    {
                        DrawShape(g, item, _interactive);
                    }
                    if (_currentItem != null)
                    {
                        DrawShape(g, _currentItem, _interactive);
                    }
                }

                IntPtr screenDc = GetDC(IntPtr.Zero);
                IntPtr memDc = CreateCompatibleDC(screenDc);
                IntPtr hBitmap = IntPtr.Zero;
                IntPtr oldBitmap = IntPtr.Zero;

                try
                {
                    hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
                    oldBitmap = SelectObject(memDc, hBitmap);

                    var size = new SIZE { cx = Width, cy = Height };
                    var pointSource = new POINT { x = 0, y = 0 };
                    var topPos = new POINT { x = Left, y = Top };
                    var blend = new BLENDFUNCTION
                    {
                        BlendOp = AC_SRC_OVER,
                        BlendFlags = 0,
                        SourceConstantAlpha = 255,
                        AlphaFormat = AC_SRC_ALPHA
                    };

                    UpdateLayeredWindow(Handle, screenDc, ref topPos, ref size, memDc, ref pointSource, 0, ref blend, ULW_ALPHA);
                }
                finally
                {
                    ReleaseDC(IntPtr.Zero, screenDc);
                    if (hBitmap != IntPtr.Zero)
                    {
                        SelectObject(memDc, oldBitmap);
                        NativeMethods.DeleteObject(hBitmap);
                    }
                    DeleteDC(memDc);
                }
            }
        }

        private static void DrawShape(Graphics g, DrawItem item, bool interactive)
        {
            if (item.ShapeType == DrawShapeType.Text)
            {
                DrawGeometry.DrawText(g, item);
                return;
            }

            if (item.ShapeType == DrawShapeType.Eraser)
            {
                if (item.Points.Count < 2) return;
                Color eraseColor = interactive ? Color.FromArgb(1, 0, 0, 0) : Color.FromArgb(0, 0, 0, 0);
                float eraserWidth = Math.Max(14f, item.Width * 4f);
                g.CompositingMode = CompositingMode.SourceCopy;
                using (var pen = new Pen(eraseColor, eraserWidth))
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
                        Rectangle rect = GetNormalizedRect(item.Start, item.End);
                        if (rect.Width > 0 && rect.Height > 0)
                        {
                            g.DrawRectangle(pen, rect);
                        }
                        break;

                    case DrawShapeType.Circle:
                        Rectangle ellipseRect = GetNormalizedRect(item.Start, item.End);
                        if (ellipseRect.Width > 0 && ellipseRect.Height > 0)
                        {
                            g.DrawEllipse(pen, ellipseRect);
                        }
                        break;

                    case DrawShapeType.Triangle:
                        Rectangle triRect = GetNormalizedRect(item.Start, item.End);
                        if (triRect.Width > 0 && triRect.Height > 0)
                        {
                            Point top = new Point(triRect.Left + triRect.Width / 2, triRect.Top);
                            Point bottomLeft = new Point(triRect.Left, triRect.Bottom);
                            Point bottomRight = new Point(triRect.Right, triRect.Bottom);
                            g.DrawPolygon(pen, new[] { top, bottomRight, bottomLeft });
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

        private static Rectangle GetNormalizedRect(Point a, Point b)
        {
            return new Rectangle(
                Math.Min(a.X, b.X),
                Math.Min(a.Y, b.Y),
                Math.Abs(a.X - b.X),
                Math.Abs(a.Y - b.Y));
        }
    }
}
