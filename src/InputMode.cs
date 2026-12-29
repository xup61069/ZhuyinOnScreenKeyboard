using System;
using System.Runtime.InteropServices;

namespace ZhuyinKeyboard
{
    internal enum InputMode { Unknown, Zhuyin, English }

    internal static class InputModeReader
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct GuiThreadInfo
        {
            internal int Size, Flags;
            internal IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
            internal int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);
        [DllImport("imm32.dll")]
        private static extern IntPtr ImmGetDefaultIMEWnd(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr command,
            IntPtr param, uint flags, uint timeout, out IntPtr result);

        internal static IntPtr FocusedWindow(IntPtr foreground)
        {
            uint pid;
            uint thread = NativeMethods.GetWindowThreadProcessId(foreground, out pid);
            GuiThreadInfo info = new GuiThreadInfo { Size = Marshal.SizeOf(typeof(GuiThreadInfo)) };
            if (thread != 0 && GetGUIThreadInfo(thread, ref info) && info.Focus != IntPtr.Zero)
                return info.Focus;
            return foreground;
        }

        private static bool Query(IntPtr ime, int command, out IntPtr value)
        {
            // WM_IME_CONTROL, SMTO_BLOCK | SMTO_ABORTIFHUNG | SMTO_ERRORONEXIT.
            return SendMessageTimeout(ime, 0x0283, new IntPtr(command), IntPtr.Zero,
                0x23, 40, out value) != IntPtr.Zero;
        }

        internal static InputMode Read(IntPtr target)
        {
            uint pid;
            uint thread = NativeMethods.GetWindowThreadProcessId(target, out pid);
            if (thread == 0) return InputMode.Unknown;
            int language = (int)(NativeMethods.GetKeyboardLayout(thread).ToInt64() & 0xffff);
            if ((language & 0x3ff) == 9) return InputMode.English;
            if (language != 0x0404) return InputMode.Unknown;

            IntPtr ime = ImmGetDefaultIMEWnd(target);
            IntPtr open, conversion;
            if (ime == IntPtr.Zero || !Query(ime, 5, out open)) return InputMode.Unknown;
            // Some Taiwan IMEs leave IME_CMODE_NATIVE set even when closed.
            if (open == IntPtr.Zero) return InputMode.English;
            if (!Query(ime, 1, out conversion)) return InputMode.Unknown;
            return (conversion.ToInt64() & 1) != 0 ? InputMode.Zhuyin : InputMode.English;
        }
    }
}
