using System;
using System.Runtime.InteropServices;
using System.Text;

namespace ZhuyinKeyboard
{
    internal static class NativeMethods
    {
        internal const int WmMouseActivate = 0x0021;
        internal const int MaNoActivate = 3;
        internal const int WsExNoActivate = 0x08000000;
        internal const int WsExToolWindow = 0x00000080;
        internal const int WsExAppWindow = 0x00040000;
        internal const int WmActivate = 0x0006;
        internal const int WmSysCommand = 0x0112;
        internal const int ScRestore = 0xF120;
        internal const int ScMinimize = 0xF020;

        [StructLayout(LayoutKind.Sequential)]
        internal struct Input
        {
            internal uint Type;
            internal InputUnion Data;
        }

        // Include MOUSEINPUT: the native union is larger than KEYBDINPUT.
        // This keeps sizeof(INPUT) correct on both x86 (28) and x64 (40).
        [StructLayout(LayoutKind.Explicit)]
        internal struct InputUnion
        {
            [FieldOffset(0)] internal MouseInput Mouse;
            [FieldOffset(0)] internal KeyboardInput Keyboard;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct KeyboardInput
        {
            internal ushort VirtualKey;
            internal ushort ScanCode;
            internal uint Flags;
            internal uint Time;
            internal UIntPtr ExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct MouseInput
        {
            internal int X;
            internal int Y;
            internal uint MouseData;
            internal uint Flags;
            internal uint Time;
            internal UIntPtr ExtraInfo;
        }

        [DllImport("user32.dll")]
        internal static extern bool IsHungAppWindow(IntPtr window);
        [DllImport("user32.dll")]
        internal static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")]
        internal static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern int GetClassName(IntPtr window, StringBuilder name, int size);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern uint SendInput(uint count, Input[] inputs, int size);
        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        internal static extern short GetAsyncKeyState(int virtualKey);
        [DllImport("user32.dll")]
        internal static extern short GetKeyState(int virtualKey);
        [DllImport("user32.dll")]
        internal static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        internal static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        internal static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll")]
        internal static extern IntPtr GetKeyboardLayout(uint threadId);
        [DllImport("user32.dll")]
        internal static extern uint MapVirtualKeyEx(uint code, uint mapType, IntPtr layout);
        [DllImport("user32.dll")]
        internal static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")]
        internal static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")]
        internal static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")]
        internal static extern bool IsIconic(IntPtr window);
    }
}
