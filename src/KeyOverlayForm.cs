using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TeachTool
{
    internal sealed class KeyOverlayForm : Form
    {
        private IntPtr _hookId = IntPtr.Zero;
        private readonly NativeMethods.LowLevelKeyboardProc _hookProc;
        private readonly Timer _fadeTimer;
        private readonly List<string> _recentKeys = new List<string>();
        private DateTime _lastKeyTime = DateTime.MinValue;
        private bool _enabled;

        public bool IsKeyDisplayEnabled { get { return _enabled; } }

        public KeyOverlayForm()
        {
            _hookProc = HookCallback;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(24, 24, 30);
            TransparencyKey = Color.Magenta;
            Opacity = 0.90;
            Size = new Size(460, 64);

            PositionBottomCenter();

            _fadeTimer = new Timer { Interval = 100 };
            _fadeTimer.Tick += FadeTimer_Tick;

            // Ensure window handle exists before any BeginInvoke from keyboard hook
            CreateHandle();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            if (enabled)
            {
                InstallHook();
                _fadeTimer.Start();
                PushKey(L10n.T("แสดงปุ่มกด: เปิด", "Key Display: ON"));
            }
            else
            {
                UninstallHook();
                _fadeTimer.Stop();
                _recentKeys.Clear();
                Hide();
            }
        }

        private void PositionBottomCenter()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(
                wa.Left + (wa.Width - Width) / 2,
                wa.Bottom - Height - 28);
        }

        private void InstallHook()
        {
            if (_hookId != IntPtr.Zero) return;
            _hookId = NativeMethods.SetWindowsHookEx(
                NativeMethods.WH_KEYBOARD_LL,
                _hookProc,
                NativeMethods.GetModuleHandle(null),
                0);
        }

        private void UninstallHook()
        {
            if (_hookId != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && (wParam == (IntPtr)NativeMethods.WM_KEYDOWN || wParam == (IntPtr)NativeMethods.WM_SYSKEYDOWN))
            {
                var hookStruct = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
                Keys key = (Keys)hookStruct.vkCode;
                string formatted = FormatKeyCombo(key);
                if (!string.IsNullOrEmpty(formatted) && IsHandleCreated && !IsDisposed)
                {
                    BeginInvoke((Action)(() => PushKey(formatted)));
                }
            }
            return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        private static bool IsModifierKey(Keys key)
        {
            return key == Keys.LControlKey || key == Keys.RControlKey || key == Keys.ControlKey ||
                   key == Keys.LShiftKey || key == Keys.RShiftKey || key == Keys.ShiftKey ||
                   key == Keys.LMenu || key == Keys.RMenu || key == Keys.Menu ||
                   key == Keys.LWin || key == Keys.RWin;
        }

        private static bool IsKeyDown(int vk)
        {
            return (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        private static string FormatKeyCombo(Keys key)
        {
            if (IsModifierKey(key))
            {
                if (key == Keys.LControlKey || key == Keys.RControlKey || key == Keys.ControlKey) return "Ctrl";
                if (key == Keys.LShiftKey || key == Keys.RShiftKey || key == Keys.ShiftKey) return "Shift";
                if (key == Keys.LMenu || key == Keys.RMenu || key == Keys.Menu) return "Alt";
                if (key == Keys.LWin || key == Keys.RWin) return "Win";
            }

            var parts = new List<string>();
            if (IsKeyDown(0x11)) parts.Add("Ctrl");  // VK_CONTROL
            if (IsKeyDown(0x10)) parts.Add("Shift"); // VK_SHIFT
            if (IsKeyDown(0x12)) parts.Add("Alt");   // VK_MENU
            if (IsKeyDown(0x5B) || IsKeyDown(0x5C)) parts.Add("Win");

            parts.Add(FriendlyKeyName(key));
            return string.Join(" + ", parts);
        }

        private static string FriendlyKeyName(Keys key)
        {
            if (key >= Keys.D0 && key <= Keys.D9)
                return ((char)('0' + (key - Keys.D0))).ToString();
            if (key >= Keys.NumPad0 && key <= Keys.NumPad9)
                return "Num" + (key - Keys.NumPad0);

            switch (key)
            {
                case Keys.Return: return "Enter";
                case Keys.Back: return "Backspace";
                case Keys.Escape: return "Esc";
                case Keys.Capital: return "CapsLock";
                case Keys.Space: return "Space";
                case Keys.Next: return "PageDown";
                case Keys.PageUp: return "PageUp";
                case Keys.Oemtilde: return "~";
                case Keys.OemMinus: return "-";
                case Keys.Oemplus: return "=";
                case Keys.OemOpenBrackets: return "[";
                case Keys.OemCloseBrackets: return "]";
                case Keys.OemPipe: return "\\";
                case Keys.OemSemicolon: return ";";
                case Keys.OemQuotes: return "'";
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.OemQuestion: return "/";
                default: return key.ToString();
            }
        }

        private void PushKey(string keyText)
        {
            if (!_enabled) return;

            if ((DateTime.UtcNow - _lastKeyTime).TotalMilliseconds > 1600)
            {
                _recentKeys.Clear();
            }

            // Avoid duplicating a standalone modifier right before a combo
            if (_recentKeys.Count > 0 && keyText.Contains(" + "))
            {
                string last = _recentKeys[_recentKeys.Count - 1];
                if (last == "Ctrl" || last == "Shift" || last == "Alt" || last == "Win")
                {
                    _recentKeys.RemoveAt(_recentKeys.Count - 1);
                }
            }

            _recentKeys.Add(keyText);
            if (_recentKeys.Count > 5)
            {
                _recentKeys.RemoveAt(0);
            }

            _lastKeyTime = DateTime.UtcNow;
            UpdateWidthAndShow();
        }

        private void UpdateWidthAndShow()
        {
            string display = string.Join("   |   ", _recentKeys);
            using (Graphics g = CreateGraphics())
            using (var font = new Font("Segoe UI", 14f, FontStyle.Bold))
            {
                SizeF sz = g.MeasureString(display, font);
                Width = Math.Max(160, Math.Min(900, (int)sz.Width + 44));
            }
            PositionBottomCenter();
            if (!Visible)
            {
                Show();
                NativeMethods.SetWindowPos(
                    Handle,
                    new IntPtr(NativeMethods.HWND_TOPMOST),
                    0, 0, 0, 0,
                    NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_SHOWWINDOW);
            }
            Invalidate();
        }

        private void FadeTimer_Tick(object sender, EventArgs e)
        {
            if (Visible && (DateTime.UtcNow - _lastKeyTime).TotalMilliseconds > 1800)
            {
                _recentKeys.Clear();
                Hide();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Magenta);

            if (_recentKeys.Count == 0) return;

            Rectangle rect = new Rectangle(1, 1, Width - 3, Height - 3);
            using (GraphicsPath path = RoundedRect(rect, 14))
            using (var bg = new SolidBrush(Color.FromArgb(28, 28, 36)))
            using (var border = new Pen(Color.FromArgb(90, 180, 255), 2f))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }

            string display = string.Join("   |   ", _recentKeys);
            using (var font = new Font("Segoe UI", 14f, FontStyle.Bold))
            using (var fg = new SolidBrush(Color.White))
            {
                SizeF sz = g.MeasureString(display, font);
                g.DrawString(display, font, fg, (Width - sz.Width) / 2f, (Height - sz.Height) / 2f);
            }
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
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
                UninstallHook();
                _fadeTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
