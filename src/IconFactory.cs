using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace TeachTool
{
    internal enum AppIconType
    {
        RegionShot,
        FullShot,
        SelectBox,
        Copy,
        Save,
        DrawToggle,
        Freehand,
        Rectangle,
        Triangle,
        Circle,
        Arrow,
        Text,
        Eraser,
        Undo,
        Redo,
        Clear,
        GifRegion,
        GifFull,
        KeyOsd,
        Folder,
        Help,
        Minimize,
        Close
    }

    internal static class IconFactory
    {
        public static Bitmap Create(AppIconType type, Color color, int size = 20)
        {
            var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (var pen = new Pen(color, 1.8f))
                using (var brush = new SolidBrush(color))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;

                    switch (type)
                    {
                        case AppIconType.RegionShot:
                            using (var dash = new Pen(color, 1.7f) { DashStyle = DashStyle.Dash })
                            {
                                g.DrawRectangle(dash, 3, 3, 14, 14);
                            }
                            g.DrawLine(pen, 10, 7, 10, 13);
                            g.DrawLine(pen, 7, 10, 13, 10);
                            break;

                        case AppIconType.FullShot:
                            g.DrawRectangle(pen, 2, 3, 16, 12);
                            g.DrawLine(pen, 7, 17, 13, 17);
                            g.DrawLine(pen, 10, 15, 10, 17);
                            g.FillEllipse(brush, 8, 7, 4, 4);
                            break;

                        case AppIconType.SelectBox:
                            using (var dash = new Pen(color, 1.6f) { DashStyle = DashStyle.Dash })
                            {
                                g.DrawRectangle(dash, 3, 3, 14, 14);
                            }
                            g.FillRectangle(brush, 1, 1, 4, 4);
                            g.FillRectangle(brush, 15, 1, 4, 4);
                            g.FillRectangle(brush, 1, 15, 4, 4);
                            g.FillRectangle(brush, 15, 15, 4, 4);
                            break;

                        case AppIconType.Save:
                            g.DrawLine(pen, 4, 10, 8, 15);
                            g.DrawLine(pen, 8, 15, 16, 5);
                            break;

                        case AppIconType.DrawToggle:
                            g.DrawLine(pen, 4, 16, 6, 11);
                            g.DrawLine(pen, 6, 11, 14, 3);
                            g.DrawLine(pen, 14, 3, 17, 6);
                            g.DrawLine(pen, 17, 6, 9, 14);
                            g.DrawLine(pen, 9, 14, 4, 16);
                            break;

                        case AppIconType.Freehand:
                            g.DrawBezier(pen, 3, 14, 7, 3, 13, 17, 17, 6);
                            break;

                        case AppIconType.Rectangle:
                            g.DrawRectangle(pen, 3, 4, 14, 12);
                            break;

                        case AppIconType.Triangle:
                            g.DrawPolygon(pen, new[] { new Point(10, 3), new Point(17, 16), new Point(3, 16) });
                            break;

                        case AppIconType.Circle:
                            g.DrawEllipse(pen, 3, 3, 14, 14);
                            break;

                        case AppIconType.Arrow:
                            using (var cap = new AdjustableArrowCap(4.5f, 4.5f, true))
                            {
                                pen.CustomEndCap = cap;
                                g.DrawLine(pen, 4, 16, 16, 4);
                            }
                            break;

                        case AppIconType.Text:
                            using (var f = new Font("Segoe UI", 12f, FontStyle.Bold))
                            {
                                SizeF sz = g.MeasureString("T", f);
                                g.DrawString("T", f, brush, (size - sz.Width) / 2f + 0.5f, (size - sz.Height) / 2f);
                            }
                            break;

                        case AppIconType.Eraser:
                            Point[] er = { new Point(4, 13), new Point(11, 4), new Point(17, 9), new Point(10, 17), new Point(5, 17) };
                            g.DrawPolygon(pen, er);
                            g.DrawLine(pen, 8, 8, 13, 13);
                            break;

                        case AppIconType.Undo:
                            g.DrawArc(pen, 5, 6, 11, 10, 190, 210);
                            g.DrawLine(pen, 4, 9, 7, 5);
                            g.DrawLine(pen, 4, 9, 9, 10);
                            break;

                        case AppIconType.Redo:
                            g.DrawArc(pen, 4, 6, 11, 10, -20, -210);
                            g.DrawLine(pen, 16, 9, 13, 5);
                            g.DrawLine(pen, 16, 9, 11, 10);
                            break;

                        case AppIconType.Clear:
                            g.DrawLine(pen, 4, 5, 16, 5);
                            g.DrawLine(pen, 8, 3, 12, 3);
                            g.DrawRectangle(pen, 5, 6, 10, 11);
                            g.DrawLine(pen, 8, 9, 8, 14);
                            g.DrawLine(pen, 12, 9, 12, 14);
                            break;

                        case AppIconType.GifRegion:
                            using (var recBrush = new SolidBrush(Color.FromArgb(235, 70, 70)))
                            {
                                g.FillEllipse(recBrush, 4, 4, 12, 12);
                            }
                            g.DrawEllipse(pen, 2, 2, 16, 16);
                            break;

                        case AppIconType.GifFull:
                            g.DrawRectangle(pen, 2, 3, 16, 14);
                            using (var recBrush = new SolidBrush(Color.FromArgb(235, 70, 70)))
                            {
                                g.FillEllipse(recBrush, 7, 7, 6, 6);
                            }
                            break;

                        case AppIconType.KeyOsd:
                            g.DrawRectangle(pen, 2, 5, 16, 10);
                            g.FillRectangle(brush, 4, 7, 2, 2);
                            g.FillRectangle(brush, 8, 7, 2, 2);
                            g.FillRectangle(brush, 12, 7, 4, 2);
                            g.FillRectangle(brush, 6, 11, 8, 2);
                            break;

                        case AppIconType.Folder:
                            g.DrawPolygon(pen, new[]
                            {
                                new Point(2, 5), new Point(8, 5), new Point(10, 7),
                                new Point(18, 7), new Point(18, 16), new Point(2, 16)
                            });
                            break;

                        case AppIconType.Help:
                            g.DrawEllipse(pen, 2, 2, 16, 16);
                            using (var f = new Font("Segoe UI", 10.5f, FontStyle.Bold))
                            {
                                SizeF sz = g.MeasureString("?", f);
                                g.DrawString("?", f, brush, (size - sz.Width) / 2f + 0.5f, (size - sz.Height) / 2f);
                            }
                            break;

                        case AppIconType.Minimize:
                            g.DrawLine(pen, 4, 13, 16, 13);
                            break;

                        case AppIconType.Close:
                            g.DrawLine(pen, 5, 5, 15, 15);
                            g.DrawLine(pen, 15, 5, 5, 15);
                            break;

                        case AppIconType.Copy:
                            g.DrawRectangle(pen, 6, 6, 10, 11);
                            g.DrawLine(pen, 4, 13, 4, 3);
                            g.DrawLine(pen, 4, 3, 13, 3);
                            break;
                    }
                }
            }
            return bmp;
        }

        public static Bitmap CreateBrushSizeIcon(int widthIndex, Color color, int size = 20)
        {
            var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                float[] diameters = { 4f, 8f, 13f };
                float d = diameters[Math.Max(0, Math.Min(diameters.Length - 1, widthIndex))];
                using (var brush = new SolidBrush(color))
                {
                    float offset = (size - d) / 2f;
                    g.FillEllipse(brush, offset, offset, d, d);
                }
            }
            return bmp;
        }

        public static Icon CreateTrayIcon(int size = 32)
        {
            using (var bmp = new Bitmap(size, size))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                int pad = Math.Max(1, (int)(size * 0.06f));
                int w = size - pad * 2;
                int r = Math.Max(4, (int)(size * 0.25f));
                using (var path = new GraphicsPath())
                {
                    path.AddArc(pad, pad, r, r, 180, 90);
                    path.AddArc(pad + w - r, pad, r, r, 270, 90);
                    path.AddArc(pad + w - r, pad + w - r, r, r, 0, 90);
                    path.AddArc(pad, pad + w - r, r, r, 90, 90);
                    path.CloseFigure();

                    using (var bg = new SolidBrush(Color.FromArgb(0, 120, 212)))
                    {
                        g.FillPath(bg, path);
                    }
                }

                // Bold white C-curve + yellow pen tip accent (Windows 11 Tray style)
                using (var cPen = new Pen(Color.White, Math.Max(2.2f, size * 0.14f)))
                {
                    cPen.StartCap = LineCap.Round;
                    cPen.EndCap = LineCap.Round;
                    float m = size * 0.26f;
                    g.DrawArc(cPen, m, m, size - m * 2, size - m * 2, 42, 276);
                }

                float dot = Math.Max(3f, size * 0.18f);
                using (var dotBrush = new SolidBrush(Color.FromArgb(255, 220, 60)))
                {
                    g.FillEllipse(dotBrush, size * 0.66f, size * 0.20f, dot, dot);
                }

                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }
}
