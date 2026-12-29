using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ZhuyinKeyboard
{
    internal sealed class KeyboardForm : Form
    {
        private readonly List<KeyboardButton[]> rows = new List<KeyboardButton[]>();
        private const int CaptionHeight = 24;
        private readonly KeyboardButton minimizeButton;
        private readonly KeyboardController controller;
        private readonly ToolTip errorTip = new ToolTip();
        private readonly Timer stateTimer = new Timer();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly ToolStripMenuItem pinItem = new ToolStripMenuItem("置頂");
        private readonly ToolStripMenuItem startupItem = new ToolStripMenuItem("開機自動啟動");
        private readonly List<ToolStripMenuItem> sizeItems = new List<ToolStripMenuItem>();
        private static readonly Size[] Sizes = { new Size(600, 216), new Size(690, 244), new Size(840, 293) };
        private int sizeIndex = 2;
        private bool pinned = true;
        private InputMode mode;
        private IntPtr modeTarget;
        private IntPtr modifierTarget;
        private bool readingMode;
        private bool priorCaps;
        private bool priorShift;
        private bool priorShortcut;
        private static bool ShortcutDown()
        {
            return NativeMethods.GetAsyncKeyState(0x11) < 0 || NativeMethods.GetAsyncKeyState(0x12) < 0 ||
                NativeMethods.GetAsyncKeyState(0x5B) < 0 || NativeMethods.GetAsyncKeyState(0x5C) < 0;
        }
        internal KeyboardButton MinimizeButton { get { return minimizeButton; } }
        internal bool IsPinned { get { return pinned; } }
        internal IEnumerable<KeyboardButton> KeyButtons
        {
            get { foreach (KeyboardButton[] row in rows) foreach (KeyboardButton key in row) yield return key; }
        }

        internal KeyboardForm(IInputSender sender)
        {
            controller = new KeyboardController(sender);
            controller.Changed += ControllerChanged;
            Text = "注音小鍵盤";
            AccessibleName = Text;
            SetStyle(ControlStyles.Selectable, false);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Surface;
            Cursor = Cursors.SizeAll;
            DoubleBuffered = true;
            ClientSize = Sizes[sizeIndex];
            ConfigureMenu();
            minimizeButton = new KeyboardButton(new KeyDefinition("−", 0, "", "", 1, KeyAction.WindowCommand, false));
            minimizeButton.Name = "MinimizeKeyboard";
            minimizeButton.AccessibleName = "最小化";
            minimizeButton.AccessibleDescription = "將注音小鍵盤收回工作列";
            minimizeButton.Click += delegate { HideKeyboard(); };
            Controls.Add(minimizeButton);
            errorTip.BackColor = Theme.Key;
            errorTip.ForeColor = Theme.Ink;
            foreach (KeyDefinition[] definitions in KeyboardLayout.Rows)
            {
                List<KeyboardButton> buttons = new List<KeyboardButton>();
                foreach (KeyDefinition definition in definitions)
                {
                    KeyboardButton button = new KeyboardButton(definition);
                    button.ContextMenuStrip = menu;
                    button.Click += delegate(object source, EventArgs args) { PressKey(((KeyboardButton)source).Definition); };
                    button.HoldStarted += StartHold;
                    button.HoldEnded += EndHold;
                    button.ShiftTapped += TapShift;
                    button.Repeated += delegate(object source, EventArgs args) {
                        KeyboardButton repeated = (KeyboardButton)source;
                        if (!PressKey(repeated.Definition)) repeated.CancelPress();
                    };
                    buttons.Add(button);
                    Controls.Add(button);
                }
                rows.Add(buttons.ToArray());
            }
            stateTimer.Interval = 120;
            stateTimer.Tick += delegate {
                foreach (KeyboardButton button in KeyButtons) button.CancelIfTargetChanged();
                RefreshInputMode();
                bool caps = (NativeMethods.GetKeyState(0x14) & 1) != 0;
                bool shift = (NativeMethods.GetAsyncKeyState(0x10) & 0x8000) != 0;
                if (caps != priorCaps || shift != priorShift || priorShortcut != ShortcutDown()) UpdateKeyStates();
            };
            VisibleChanged += delegate {
                stateTimer.Enabled = Visible;
                modeTarget = IntPtr.Zero;
                mode = InputMode.Unknown;
                if (Visible) { UpdateKeyStates(); RefreshInputMode(); }
            };
            LayoutKeyboard();
        }

        private void RefreshInputMode()
        {
            IntPtr target = InputModeReader.FocusedWindow(NativeMethods.GetForegroundWindow());
            CheckModifierTarget(target);
            if (target != modeTarget)
            {
                modeTarget = target;
                SetInputMode(InputMode.Unknown);
            }
            if (readingMode || target == IntPtr.Zero || !HasInputTarget()) return;
            // Never wait for an external IME on the keyboard's UI thread.
            readingMode = true;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate {
                InputMode current = InputModeReader.Read(target);
                try
                {
                    BeginInvoke((MethodInvoker)delegate {
                        readingMode = false;
                        if (!IsDisposed && Visible && modeTarget == target &&
                            InputModeReader.FocusedWindow(NativeMethods.GetForegroundWindow()) == target)
                            SetInputMode(current);
                    });
                }
                catch (InvalidOperationException) { /* The keyboard is closing. */ }
            });
        }

        internal void SetInputMode(InputMode current)
        {
            if (mode == current) return;
            mode = current;
            UpdateKeyStates();
        }

        private void CheckModifierTarget(IntPtr target)
        {
            if (modifierTarget == IntPtr.Zero || modifierTarget == target) return;
            modifierTarget = IntPtr.Zero;
            controller.ClearModifiers();
        }

        private void ConfigureMenu()
        {
            menu.Renderer = new ToolStripProfessionalRenderer(new Theme.MenuColors());
            menu.BackColor = Theme.Surface;
            menu.ForeColor = Theme.Ink;
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = true;
            pinItem.Checked = pinned;
            pinItem.Click += delegate { SetPinned(!pinned); };
            menu.Items.Add(pinItem);
            startupItem.Click += delegate {
                try { StartupRegistration.SetEnabled(!StartupRegistration.IsEnabled); startupItem.Checked = StartupRegistration.IsEnabled; }
                catch (Exception error) { if (!(error is System.Security.SecurityException) && !(error is UnauthorizedAccessException) && !(error is System.IO.IOException) && !(error is InvalidOperationException)) throw; ShowError("無法儲存開機啟動設定"); }
            };
            menu.Opening += delegate { startupItem.Checked = StartupRegistration.IsEnabled; };
            menu.Items.Add(startupItem);
            string[] names = { "小", "中", "大" };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                ToolStripMenuItem item = new ToolStripMenuItem(names[i]) { Checked = index == sizeIndex };
                item.Click += delegate { ChangeSize(index - sizeIndex); };
                sizeItems.Add(item);
                menu.Items.Add(item);
            }
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("隱藏", null, delegate { HideKeyboard(); });
            menu.Items.Add("關閉", null, delegate { Close(); });
            ContextMenuStrip = menu;
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= NativeMethods.WsExNoActivate | NativeMethods.WsExToolWindow;
                if (pinned) parameters.ExStyle |= 8; // WS_EX_TOPMOST
                return parameters;
            }
        }

        // Form.TopMost activates the window in .NET Framework. Use SWP_NOACTIVATE.
        internal void SetPinned(bool value)
        {
            if (IsHandleCreated && !NativeMethods.SetWindowPos(Handle, new IntPtr(value ? -1 : -2), 0, 0, 0, 0, 0x0013)) return;
            pinned = value;
            pinItem.Checked = value;
        }

        internal void ToggleVisibility()
        {
            Rectangle work = Screen.FromControl(this).WorkingArea;
            Rectangle overlap = Rectangle.Intersect(work, Bounds);
            bool onScreen = overlap.Width >= Width / 2 && overlap.Height >= Height / 2;
            if (Visible && NativeMethods.IsWindowVisible(Handle) && !NativeMethods.IsIconic(Handle) && onScreen)
            {
                HideKeyboard();
                return;
            }

            if (NativeMethods.IsIconic(Handle))
                NativeMethods.ShowWindow(Handle, 4); // SW_SHOWNOACTIVATE restores without taking focus.
            if (!onScreen) PositionAtBottom();
            if (!Visible) Show();
            ChangeSize(0);
            // Raise without activating, including after a native hide or monitor change.
            NativeMethods.SetWindowPos(Handle, pinned ? new IntPtr(-1) : IntPtr.Zero,
                0, 0, 0, 0, 0x0053); // SHOWWINDOW | NOACTIVATE | NOMOVE | NOSIZE
        }

        internal void HideKeyboard()
        {
            foreach (KeyboardButton button in KeyButtons) button.CancelPress();
            modifierTarget = IntPtr.Zero;
            controller.ClearModifiers();
            menu.Close();
            Hide();
        }

        private bool HasInputTarget()
        {
            IntPtr foreground = NativeMethods.GetForegroundWindow();
            if (foreground == IntPtr.Zero) return false;
            Control target = Control.FromHandle(foreground);
            return !(target is KeyboardForm) && !(target is TaskbarForm) && !(target is ToolStripDropDown);
        }

        private void StartHold(object source, EventArgs args)
        {
            KeyboardButton button = (KeyboardButton)source;
            if (!HasInputTarget())
            {
                button.CancelPress();
                ShowError("請先點選文字輸入位置");
            }
            else if (button.Definition.VirtualKey == 0x10)
            {
                if (!controller.BeginShift())
                {
                    button.CancelPress();
                    ShowError("無法送出按鍵，請確認目標程式權限");
                }
            }
            else
            {
                // A one-shot Ctrl+A must not turn into repeated plain letters.
                bool chord = controller.HasArmedModifiers;
                if (!PressKey(button.Definition) || chord) button.CancelPress();
            }
        }

        private void EndHold(object source, EventArgs args)
        {
            if (((KeyboardButton)source).Definition.VirtualKey == 0x10)
            {
                if (!controller.EndShift()) ShowError("無法釋放 Shift，請再點一次 Shift");
            }
        }

        private void TapShift(object source, EventArgs args)
        {
            // Finish WM_LBUTTONUP (including release of mouse capture) first.
            // Some TSF IMEs ignore Shift taps while a mouse gesture is in progress.
            IntPtr target = NativeMethods.GetForegroundWindow();
            IntPtr focused = InputModeReader.FocusedWindow(target);
            KeyDefinition key = ((KeyboardButton)source).Definition;
            BeginInvoke((MethodInvoker)delegate {
                if (!IsDisposed && !Disposing && Visible && NativeMethods.GetForegroundWindow() == target
                    && InputModeReader.FocusedWindow(target) == focused)
                    PressKey(key);
            });
        }

        private void ControllerChanged(object source, EventArgs args) { UpdateKeyStates(); }

        internal bool PressKey(KeyDefinition definition)
        {
            IntPtr target = InputModeReader.FocusedWindow(NativeMethods.GetForegroundWindow());
            CheckModifierTarget(target);
            if (!HasInputTarget())
            {
                controller.ClearModifiers();
                ShowError("請先點選文字輸入位置");
                return false;
            }
            bool success = controller.Press(definition);
            modifierTarget = controller.HasArmedModifiers ? target : IntPtr.Zero;
            if (!success) ShowError("無法送出按鍵，請確認目標程式權限");
            return success;
        }

        private void ShowError(string text)
        {
            Point point = PointToClient(Cursor.Position);
            errorTip.Show(text, this, Math.Max(0, Math.Min(point.X, Width - 180)), Math.Max(0, point.Y - 24), 2500);
        }

        private void UpdateKeyStates()
        {
            priorCaps = (NativeMethods.GetKeyState(0x14) & 1) != 0;
            priorShortcut = ShortcutDown();
            priorShift = (NativeMethods.GetAsyncKeyState(0x10) & 0x8000) != 0;
            foreach (KeyboardButton button in KeyButtons)
            {
                button.Selected = button.Definition.Action == KeyAction.Modifier ? controller.IsArmed(button.Definition.VirtualKey) : button.Definition.VirtualKey == 0x14 && priorCaps;
                button.SetLegends(mode, controller.IsArmed(0x10) || priorShift, priorCaps, controller.HasArmedModifiers || priorShortcut);
            }
        }

        internal void ChangeSize(int direction)
        {
            sizeIndex = Math.Max(0, Math.Min(Sizes.Length - 1, sizeIndex + direction));
            Rectangle work = Screen.FromControl(this).WorkingArea;
            float dpi;
            using (Graphics graphics = CreateGraphics()) dpi = graphics.DpiX / 96f;
            Size = new Size(Math.Min((int)(Sizes[sizeIndex].Width * dpi), work.Width), Math.Min((int)(Sizes[sizeIndex].Height * dpi), work.Height));
            for (int i = 0; i < sizeItems.Count; i++) sizeItems[i].Checked = i == sizeIndex;
            ClampToScreen();
        }

        private void ClampToScreen()
        {
            Rectangle work = Screen.FromControl(this).WorkingArea;
            Location = new Point(Math.Max(work.Left, Math.Min(Left, work.Right - Width)), Math.Max(work.Top, Math.Min(Top, work.Bottom - Height)));
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            PositionAtBottom();
        }

        private void PositionAtBottom()
        {
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            ChangeSize(0);
            Location = new Point(work.Left + (work.Width - Width) / 2, work.Bottom - Height - 12);
            ClampToScreen();
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); LayoutKeyboard(); }

        private void LayoutKeyboard()
        {
            if (rows.Count == 0) return;
            int margin = Math.Max(4, (int)Math.Round(ClientSize.Width / 138f));
            int gap = Math.Max(2, (int)Math.Round(ClientSize.Width / 345f));
            int caption = Math.Max(CaptionHeight, (int)Math.Round(ClientSize.Width * CaptionHeight / 690f));
            minimizeButton.Bounds = new Rectangle(ClientSize.Width - margin - caption * 3 / 2, margin,
                caption * 3 / 2, caption - gap);
            float rowHeight = (ClientSize.Height - margin * 2 - caption + gap) / 5f;
            float unit = (ClientSize.Width - margin * 2 + gap) / 15f;
            for (int r = 0; r < rows.Count; r++)
            {
                float x = margin;
                int y = margin + caption + (int)Math.Round(r * rowHeight);
                int bottom = margin + caption + (int)Math.Round((r + 1) * rowHeight);
                foreach (KeyboardButton button in rows[r])
                {
                    int left = (int)Math.Round(x);
                    x += button.Definition.Units * unit;
                    button.Bounds = new Rectangle(left, y, (int)Math.Round(x) - left - gap, bottom - y - gap);
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(Handle, 0x00A1, new IntPtr(2), IntPtr.Zero);
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == NativeMethods.WmMouseActivate) { message.Result = new IntPtr(NativeMethods.MaNoActivate); return; }
            if (message.Msg == 0x02E0) { base.WndProc(ref message); ChangeSize(0); return; }
            if (message.Msg == 0x0232) ClampToScreen();
            base.WndProc(ref message);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                stateTimer.Dispose();
                foreach (KeyboardButton button in KeyButtons) button.CancelPress();
                controller.EndShift();
                controller.Changed -= ControllerChanged;
                errorTip.Dispose();
                menu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
