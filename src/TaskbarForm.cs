using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace ZhuyinKeyboard
{
    // Keep a minimized taskbar window alive while the nonactivating keyboard is hidden.
    // Consume Restore before Windows activates it, so clicking never takes text focus.
    internal sealed class TaskbarForm : Form
    {
        private readonly KeyboardForm keyboard;
        private readonly Timer targetTimer = new Timer();
        private IntPtr lastTarget;
        private uint lastTargetThread;
        private bool togglePending;
        private bool receivedTaskbarClick;
        private int lastTaskbarTick;

        internal TaskbarForm(KeyboardForm keyboardWindow)
        {
            keyboard = keyboardWindow;
            Text = "注音小鍵盤";
            ShowInTaskbar = true;
            ShowIcon = true;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            Size = new Size(1, 1);
            WindowState = FormWindowState.Minimized;
            targetTimer.Interval = 100;
            targetTimer.Tick += delegate { RememberTarget(NativeMethods.GetForegroundWindow()); };
            RememberTarget(NativeMethods.GetForegroundWindow());
            targetTimer.Start();
            keyboard.FormClosed += delegate { Close(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle = (parameters.ExStyle & ~NativeMethods.WsExToolWindow) | NativeMethods.WsExNoActivate | NativeMethods.WsExAppWindow;
                return parameters;
            }
        }

        private bool IsTaskbarOrKeyboard(IntPtr window)
        {
            uint process;
            uint thread = NativeMethods.GetWindowThreadProcessId(window, out process);
            if (thread == 0) return false;
            if (IsHandleCreated)
            {
                uint ownProcess;
                NativeMethods.GetWindowThreadProcessId(Handle, out ownProcess);
                if (process == ownProcess) return true;
            }
            if (keyboard.IsHandleCreated && window == keyboard.Handle) return true;

            StringBuilder name = new StringBuilder(64);
            NativeMethods.GetClassName(window, name, name.Capacity);
            string windowClass = name.ToString();
            return windowClass == "Shell_TrayWnd" || windowClass == "Shell_SecondaryTrayWnd"
                || windowClass == "TaskListThumbnailWnd";
        }

        private void RememberTarget(IntPtr window)
        {
            if (window == IntPtr.Zero || IsTaskbarOrKeyboard(window) || NativeMethods.IsIconic(window)) return;
            uint process;
            uint thread = NativeMethods.GetWindowThreadProcessId(window, out process);
            if (thread == 0) return;
            lastTarget = window;
            lastTargetThread = thread;
        }

        private void RestoreTaskbarTarget()
        {
            IntPtr foreground = NativeMethods.GetForegroundWindow();
            // A later click in a different app takes priority over the saved target.
            if (!IsTaskbarOrKeyboard(foreground) || !NativeMethods.IsWindow(lastTarget)
                || NativeMethods.IsIconic(lastTarget) || !NativeMethods.IsWindowVisible(lastTarget)) return;
            uint process;
            uint targetThread = NativeMethods.GetWindowThreadProcessId(lastTarget, out process);
            // Let the foreground app restore its own focused control. Sharing
            // input queues would let a stalled editor block our message loop.
            if (targetThread == lastTargetThread && !NativeMethods.IsHungAppWindow(lastTarget))
                NativeMethods.SetForegroundWindow(lastTarget);
        }

        internal void RequestToggle()
        {
            if (togglePending || IsDisposed || Disposing) return;
            togglePending = true;
            BeginInvoke((MethodInvoker)delegate {
                togglePending = false;
                if (IsDisposed || keyboard.IsDisposed) return;
                RestoreTaskbarTarget();
                keyboard.ToggleVisibility();
            });
        }

        private void RequestTaskbarToggle()
        {
            // One shell click can send Activate followed by Restore in separate turns.
            int now = Environment.TickCount;
            if (receivedTaskbarClick && unchecked((uint)(now - lastTaskbarTick)) < 200) return;
            receivedTaskbarClick = true;
            lastTaskbarTick = now;
            RequestToggle();
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == NativeMethods.WmMouseActivate)
            {
                message.Result = new IntPtr(NativeMethods.MaNoActivate);
                return;
            }
            if (message.Msg == NativeMethods.WmSysCommand)
            {
                int command = message.WParam.ToInt32() & 0xFFF0;
                if (command == NativeMethods.ScRestore || command == NativeMethods.ScMinimize)
                {
                    RememberTarget(NativeMethods.GetForegroundWindow());
                    RequestTaskbarToggle();
                    return;
                }
            }
            if (message.Msg == NativeMethods.WmActivate && (message.WParam.ToInt32() & 0xFFFF) != 0)
            {
                RememberTarget(message.LParam);
                // Let the shell finish activation before restoring the editor.
                RequestTaskbarToggle();
                return;
            }
            base.WndProc(ref message);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                targetTimer.Dispose();
                keyboard.Dispose();
                if (Icon != null) Icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
