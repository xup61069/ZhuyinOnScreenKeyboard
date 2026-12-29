using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ZhuyinKeyboard
{
    internal sealed class KeyboardButton : Button
    {
        internal readonly KeyDefinition Definition;
        private bool hovered;
        private bool pressed;
        private bool holdStarted;
        private bool selected;
        private Font primaryFont;
        private Font secondaryFont;
        private Font utilityFont;
        private readonly Timer repeatTimer;
        private readonly Timer shiftHoldTimer;
        internal const int ShiftHoldDelay = 400;
        private int repeatInterval;
        private IntPtr pressedWindow;
        private IntPtr pressedTarget;
        internal event EventHandler HoldStarted;
        internal event EventHandler HoldEnded;
        internal event EventHandler Repeated;
        internal event EventHandler ShiftTapped;
        private InputMode mode;
        private bool shifted;
        private bool caps;
        private bool shortcut;
        internal void SetLegends(InputMode value, bool shiftDown, bool capsLock, bool shortcutDown = false)
        {
            if (mode == value && shifted == shiftDown && caps == capsLock && shortcut == shortcutDown) return;
            mode = value;
            shifted = shiftDown;
            caps = capsLock;
            shortcut = shortcutDown;
            if (Definition.VirtualKey == 0x10)
                AccessibleName = mode == InputMode.Unknown ? "Shift" : "Shift，目前為" + (mode == InputMode.Zhuyin ? "注音" : "英文");
            else if (Definition.Zhuyin.Length > 0 || Definition.ShiftLabel.Length > 0)
            {
                Text = Legend;
                AccessibleName = Dual || NumberHint ? Definition.AccessibleLabel : Text;
            }
            Invalidate();
        }

        private bool Dual { get { return Definition.Zhuyin.Length > 0 && mode == InputMode.Unknown && !shifted && !shortcut; } }
        private bool NumberHint
        {
            get { return mode == InputMode.Zhuyin && !shifted && !shortcut && Definition.VirtualKey >= 0x30 && Definition.VirtualKey <= 0x39; }
        }
        internal string Legend
        {
            get
            {
                if (shifted && Definition.ShiftLabel.Length > 0) return Definition.ShiftLabel;
                if (shortcut) return Definition.Label;
                if (!shifted && mode == InputMode.Zhuyin && Definition.Zhuyin.Length > 0) return Definition.Zhuyin;
                if (mode != InputMode.Unknown && Definition.VirtualKey >= 0x41 && Definition.VirtualKey <= 0x5A)
                    return caps ^ shifted ? Definition.Label : Definition.Label.ToLowerInvariant();
                return Definition.Label;
            }
        }
        internal bool Selected
        {
            get { return selected; }
            set { if (selected == value) return; selected = value; Invalidate(); }
        }

        internal KeyboardButton(KeyDefinition definition)
        {
            Definition = definition;
            Name = "Key" + definition.VirtualKey + definition.Label;
            Text = definition.Label;
            AccessibleName = definition.AccessibleLabel;
            AccessibleDescription = definition.VirtualKey == 0x10 ? "點一下並放開，切換中英文；按住 0.4 秒後維持 Shift，放開時釋放。" : definition.Action == KeyAction.Modifier ? "點一下預備組合鍵，再點其他鍵；再點一次取消。" : definition.VirtualKey == 0x14 ? "切換大寫鎖定。" : "按下立即輸入，按住連續輸入；放開即停止。";
            AccessibleRole = AccessibleRole.PushButton;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Cursor = Cursors.Hand;
            BackColor = Theme.Surface;
            FlatStyle = FlatStyle.Flat;
            if (definition.VirtualKey == 0x10)
            {
                shiftHoldTimer = new Timer { Interval = ShiftHoldDelay };
                shiftHoldTimer.Tick += delegate {
                    shiftHoldTimer.Stop();
                    CancelIfTargetChanged();
                    if (!pressed) return;
                    holdStarted = true;
                    if (HoldStarted != null) HoldStarted(this, EventArgs.Empty);
                };
            }
            if (CanRepeat)
            {
                repeatTimer = new Timer();
                repeatTimer.Tick += delegate {
                    CancelIfTargetChanged();
                    if (!pressed) return;
                    repeatTimer.Interval = repeatInterval;
                    if (Repeated != null) Repeated(this, EventArgs.Empty);
                };
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == NativeMethods.WmMouseActivate)
            {
                message.Result = new IntPtr(NativeMethods.MaNoActivate);
                return;
            }
            base.WndProc(ref message);
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; CancelPress(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || pressed) return;
            pressed = true;
            holdStarted = false;
            pressedWindow = NativeMethods.GetForegroundWindow();
            pressedTarget = InputModeReader.FocusedWindow(pressedWindow);
            if (shiftHoldTimer != null) shiftHoldTimer.Start();
            else if (IsImmediate)
            {
                holdStarted = true;
                if (HoldStarted != null) HoldStarted(this, EventArgs.Empty);
            }
            if (repeatTimer != null && pressed)
            {
                repeatInterval = Math.Max(1, (int)Math.Round(1000 / (2.5 + SystemInformation.KeyboardSpeed * 27.5 / 31)));
                repeatTimer.Interval = (SystemInformation.KeyboardDelay + 1) * 250;
                repeatTimer.Start();
            }
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool shiftTap = e.Button == MouseButtons.Left && pressed && !holdStarted && shiftHoldTimer != null
                && ClientRectangle.Contains(e.Location) && StillOnTarget();
            if (e.Button == MouseButtons.Left) CancelPress();
            base.OnMouseUp(e);
            if (shiftTap && ShiftTapped != null) ShiftTapped(this, EventArgs.Empty);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (!Capture) CancelPress();
            base.OnMouseCaptureChanged(e);
        }

        protected override void OnVisibleChanged(EventArgs e) { if (!Visible) CancelPress(); base.OnVisibleChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { if (!Enabled) CancelPress(); base.OnEnabledChanged(e); }

        internal bool CanRepeat { get { return Definition.Action == KeyAction.Key && Definition.VirtualKey != 0x14; } }
        private bool IsImmediate { get { return CanRepeat || Definition.VirtualKey == 0x10; } }

        protected override void OnClick(EventArgs e)
        {
            // These keys are handled on mouse-down/up. Don't send again on Click.
            if (!IsImmediate) base.OnClick(e);
        }

        internal void CancelIfTargetChanged()
        {
            if (pressed && !StillOnTarget()) CancelPress();
        }

        private bool StillOnTarget()
        {
            return NativeMethods.GetForegroundWindow() == pressedWindow &&
                InputModeReader.FocusedWindow(pressedWindow) == pressedTarget;
        }

        internal void CancelPress()
        {
            if (repeatTimer != null) repeatTimer.Stop();
            if (shiftHoldTimer != null) shiftHoldTimer.Stop();
            if (!pressed) return;
            pressed = false;
            bool endHold = holdStarted;
            holdStarted = false;
            if (endHold && HoldEnded != null) HoldEnded(this, EventArgs.Empty);
            Invalidate();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            DisposeFonts();
            float scale = Math.Max(0.7f, Height / 40f);
            primaryFont = new Font("Microsoft JhengHei UI", 16 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            secondaryFont = new Font("Segoe UI", 11 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            utilityFont = new Font("Segoe UI", 12 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            graphics.Clear(Theme.Surface);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            bool utility = Definition.Units > 1 || Definition.Zhuyin.Length == 0;
            Color fill = pressed || Selected ? Theme.Selected : hovered ? Theme.Hover : utility ? Theme.Utility : Theme.Key;
            using (GraphicsPath path = Theme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 4))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(Selected ? Theme.Muted : Theme.Border))
            {
                graphics.FillPath(brush, path);
                graphics.DrawPath(pen, path);
            }
            if (primaryFont == null) return;
            string latin = Legend;
            int offset = pressed ? 1 : 0;
            if (Dual)
            {
                Theme.Text(graphics, latin, secondaryFont, Theme.Muted,
                    new Rectangle(5, 2 + offset, Width - 10, Height / 2), TextFormatFlags.Left | TextFormatFlags.Top);
                Theme.Text(graphics, Definition.Zhuyin, primaryFont, Theme.Ink,
                    new Rectangle(3, Height / 4 + offset, Width - 8, Height * 3 / 4 - 3), TextFormatFlags.Right | TextFormatFlags.Bottom);
            }
            else if (Definition.VirtualKey == 0x10 && mode != InputMode.Unknown)
            {
                int badge = Height / 2;
                int left = (Width - badge - Height) / 2;
                Theme.Text(graphics, "Shift", utilityFont, Theme.Ink,
                    new Rectangle(left, offset, Height, Height), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                Rectangle box = new Rectangle(left + Height, (Height - badge) / 2 + offset, badge, badge);
                using (GraphicsPath path = Theme.RoundRect(box, 4))
                using (SolidBrush brush = new SolidBrush(mode == InputMode.Zhuyin ? Theme.Accent : Theme.Muted))
                    graphics.FillPath(brush, path);
                Theme.Text(graphics, mode == InputMode.Zhuyin ? "中" : "英", utilityFont, Theme.Surface,
                    box, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            else
            {
                if (NumberHint)
                    Theme.Text(graphics, Definition.Label, secondaryFont, Theme.Muted,
                        new Rectangle(4, 1 + offset, Width - 8, Height / 2), TextFormatFlags.Left | TextFormatFlags.Top);
                bool character = Definition.Zhuyin.Length > 0 || Definition.ShiftLabel.Length > 0;
                Theme.Text(graphics, latin, character ? primaryFont : utilityFont, Theme.Ink,
                    new Rectangle(2, offset + (NumberHint ? Height / 10 : 0), Width - 4, Height - 2), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        private void DisposeFonts()
        {
            if (primaryFont != null) primaryFont.Dispose();
            if (secondaryFont != null) secondaryFont.Dispose();
            if (utilityFont != null) utilityFont.Dispose();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                CancelPress();
                if (repeatTimer != null) repeatTimer.Dispose();
                if (shiftHoldTimer != null) shiftHoldTimer.Dispose();
                DisposeFonts();
            }
            base.Dispose(disposing);
        }
    }
}
