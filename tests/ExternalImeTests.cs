using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ZhuyinKeyboard.Tests
{
    internal static class ExternalImeTests
    {
        private delegate bool EnumProc(IntPtr window, IntPtr data);
        [StructLayout(LayoutKind.Sequential)] private struct Rect { internal int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumProc callback, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int length);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);
        [DllImport("imm32.dll")] private static extern IntPtr ImmGetContext(IntPtr window);
        [DllImport("imm32.dll")] private static extern bool ImmReleaseContext(IntPtr window, IntPtr context);
        [DllImport("imm32.dll", CharSet = CharSet.Unicode)] private static extern int ImmGetCompositionStringW(IntPtr context, uint kind, byte[] value, uint length);
        private static Form host;
        private static TextBox input;
        private static bool mouseHeld;
        private static bool originallyVisible;
        private static IntPtr keyboard;
        private static IntPtr firstDigit;
        private static IntPtr previousWindow;
        private static Point previousCursor;
        private static int result;

        [STAThread]
        private static int Main()
        {
            previousWindow = NativeMethods.GetForegroundWindow(); previousCursor = Cursor.Position;
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            using (host = new Form())
            using (input = new TextBox())
            {
                host.Text = "注音小鍵盤 — 獨立程式 Shift 測試"; host.Size = new Size(500, 200);
                host.StartPosition = FormStartPosition.CenterScreen;
                input.Multiline = true; input.Dock = DockStyle.Fill; input.ImeMode = ImeMode.NoControl; host.Controls.Add(input);
                InputLanguage.CurrentInputLanguage = InputLanguage.InstalledInputLanguages.Cast<InputLanguage>().First(language => language.Culture.Name == "zh-TW");
                host.Shown += async delegate { await Run(); };
                Application.Run(host);
            }
            return result;
        }

        private static async Task Run()
        {
            try
            {
                foreach (int key in new[] { 0x01, 0x10, 0x11, 0x12, 0x5B, 0x5C })
                    if ((NativeMethods.GetAsyncKeyState(key) & 0x8000) != 0) throw new Exception("Release mouse and modifiers before testing.");
                Process process = Process.GetProcessesByName("ZhuyinKeyboard").Single(p => string.Equals(p.MainModule.FileName, System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ZhuyinKeyboard.exe"), StringComparison.OrdinalIgnoreCase));
                Stopwatch startup = Stopwatch.StartNew();
                while (keyboard == IntPtr.Zero && startup.ElapsedMilliseconds < 5000 && !process.HasExited)
                {
                    EnumWindows(delegate(IntPtr window, IntPtr unused) {
                        uint pid; NativeMethods.GetWindowThreadProcessId(window, out pid);
                        if (pid == process.Id && (NativeMethods.GetWindowLong(window, -20) & NativeMethods.WsExToolWindow) != 0)
                        {
                            StringBuilder title = new StringBuilder(128); GetWindowText(window, title, 128);
                            if (title.ToString() == "注音小鍵盤") keyboard = window;
                        }
                        return true;
                    }, IntPtr.Zero);
                    if (keyboard == IntPtr.Zero) await Task.Delay(50);
                }
                if (keyboard == IntPtr.Zero) throw new Exception("Running keyboard window not found.");
                originallyVisible = IsWindowVisible(keyboard);
                if (!originallyVisible) Toggle();
                await Task.Delay(500);
                input.Focus(); host.Activate();
                Console.WriteLine("READY: waiting for the dedicated test window to be focused");
                Stopwatch wait = Stopwatch.StartNew();
                while (NativeMethods.GetForegroundWindow() != host.Handle && wait.ElapsedMilliseconds < 45000) await Task.Delay(100);
                RequireFocus(); input.Focus();
                List<IntPtr> shifts = new List<IntPtr>();
                EnumChildWindows(keyboard, delegate(IntPtr window, IntPtr unused) {
                    StringBuilder label = new StringBuilder(32); GetWindowText(window, label, 32);
                    if (label.ToString() == "1" || label.ToString() == "ㄅ") firstDigit = window;
                    if (label.ToString() == "Shift") shifts.Add(window);
                    return true;
                }, IntPtr.Zero);
                if (firstDigit == IntPtr.Zero) throw new Exception("Digit key not found.");
                if (shifts.Count != 2) throw new Exception("Expected two external Shift buttons.");
                bool initial = await ReadMode();
                foreach (IntPtr button in shifts)
                {
                    foreach (int duration in new[] { 40, 80, 180, 300 })
                    {
                        bool before = await ReadMode();
                        await Tap(button, duration);
                        bool after = await ReadMode();
                        if (before == after) throw new Exception("External Shift tap did not toggle: " + duration + "ms.");
                        Console.WriteLine("PASS external mouse Shift " + duration + "ms: " + before + " -> " + after);
                    }
                }
                bool beforeRapid = await ReadMode();
                for (int i = 0; i < 5; i++) await Tap(shifts[0], 40, 60);
                if (beforeRapid == await ReadMode()) throw new Exception("Rapid taps lost a toggle.");
                Console.WriteLine("PASS five rapid external taps toggle once each");
                bool beforeCancel = await ReadMode();
                await MoveTo(shifts[0]); Mouse(true); await Task.Delay(60);
                NativeMethods.SendMessage(shifts[0], 0x02A3, IntPtr.Zero, IntPtr.Zero); Mouse(false); await Task.Delay(500);
                if (beforeCancel != await ReadMode() || ShiftDown()) throw new Exception("Cancelled short press toggled or stuck Shift.");
                await MoveTo(shifts[0]); Mouse(true); await Task.Delay(60);
                Toggle(); await Task.Delay(500); Mouse(false); await Task.Delay(100);
                if (IsWindowVisible(keyboard) || ShiftDown() || beforeCancel != await ReadMode()) throw new Exception("Hidden pending Shift was sent.");
                Toggle(); await Task.Delay(300);
                Console.WriteLine("PASS cancellation and hiding a pending tap send no Shift");
                // Exercise a real held chord in English mode, including selected text.
                if (await ReadMode()) await Tap(shifts[0], 80);
                foreach (IntPtr button in shifts)
                {
                    input.Clear();
                    await MoveTo(button); Mouse(true); await Task.Delay(KeyboardButton.ShiftHoldDelay + 120);
                    if (!ShiftDown()) throw new Exception("Held Shift was not down.");
                    Key(0x41); await Task.Delay(100); Mouse(false); await Task.Delay(200);
                    if (input.Text != "A" || ShiftDown()) throw new Exception("Held Shift did not produce A or failed to release.");
                    if (await ReadMode()) throw new Exception("A Shift chord changed the input language.");
                    input.Text = "abc"; input.SelectionStart = 1;
                    await MoveTo(button); Mouse(true); await Task.Delay(KeyboardButton.ShiftHoldDelay + 120);
                    Key(0x27); await Task.Delay(100); Mouse(false); await Task.Delay(200);
                    if (input.SelectedText != "b" || ShiftDown()) throw new Exception("Shift+Right selection failed.");
                }
                Console.WriteLine("PASS external held Shift+A and Shift+Right, language preserved, no stuck modifier");
                if (await ReadMode() != initial) await Tap(shifts[0], 80);
                Console.WriteLine("PASS independent-process Shift integration");
            }
            catch (Exception error) { result = 1; Console.Error.WriteLine("FAIL " + error); }
            finally
            {
                if (mouseHeld) Mouse(false);
                if (keyboard != IntPtr.Zero && IsWindowVisible(keyboard) != originallyVisible) Toggle();
                if (NativeMethods.GetForegroundWindow() == host.Handle)
                {
                    Cursor.Position = previousCursor;
                    if (previousWindow != IntPtr.Zero) NativeMethods.SetForegroundWindow(previousWindow);
                }
                host.Close();
            }
        }
        private static void Toggle() { using (EventWaitHandle toggle = EventWaitHandle.OpenExisting(@"Local\ZhuyinKeyboard.Toggle.942E6B82")) toggle.Set(); }
        private static void RequireFocus() { if (NativeMethods.GetForegroundWindow() != host.Handle) throw new Exception("Test lost focus; input cancelled."); }
        private static void Key(ushort key) { RequireFocus(); bool extended = key >= 0x25 && key <= 0x28; if (!new WindowsInputSender().Send(new[] { new KeyStroke(key, false, extended), new KeyStroke(key, true, extended) })) throw new Exception("Input failed."); }
        private static bool ShiftDown() { return (NativeMethods.GetAsyncKeyState(0x10) & 0x8000) != 0; }
        private static async Task MoveTo(IntPtr button)
        {
            RequireFocus(); Rect bounds;
            if (!GetWindowRect(button, out bounds)) throw new Exception("Test key is missing.");
            Cursor.Position = new Point((bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2);
            await Task.Delay(30);
            if (WindowFromPoint(Cursor.Position) != button) throw new Exception("Test keyboard is obstructed.");
        }
        private static async Task Tap(IntPtr button, int duration, int settle = 200)
        {
            await MoveTo(button); Mouse(true); await Task.Delay(duration); Mouse(false); await Task.Delay(settle);
            RequireFocus(); if (ShiftDown()) throw new Exception("Tap left Shift down.");
        }
        private static void Mouse(bool down)
        {
            if (down) RequireFocus();
            NativeMethods.Input value = new NativeMethods.Input(); value.Data.Mouse.Flags = down ? 2u : 4u;
            if (NativeMethods.SendInput(1, new[] { value }, Marshal.SizeOf(typeof(NativeMethods.Input))) != 1) throw new Exception("Mouse failed.");
            mouseHeld = down;
        }
        private static async Task<bool> ReadMode()
        {
            RequireFocus(); input.Clear(); Key(0x31); await Task.Delay(250); RequireFocus();
            IntPtr context = ImmGetContext(input.Handle); string composition;
            try
            {
                byte[] buffer = new byte[512]; int length = ImmGetCompositionStringW(context, 8, buffer, (uint)buffer.Length);
                composition = length > 0 ? Encoding.Unicode.GetString(buffer, 0, length) : "";
            }
            finally { if (context != IntPtr.Zero) ImmReleaseContext(input.Handle, context); }
            bool chinese = composition.Length > 0 && input.Text.Length == 0;
            if (!chinese && !(composition.Length == 0 && input.Text == "1")) throw new Exception("Unexpected test output: " + composition + ", " + input.Text);
            Key(0x1B); await Task.Delay(150); input.Clear();
            StringBuilder legend = new StringBuilder(32);
            GetWindowText(firstDigit, legend, legend.Capacity);
            if (legend.ToString() != (chinese ? "ㄅ" : "1"))
                throw new Exception("External keycap disagrees with typed output. Legend=" + legend + ", Chinese=" + chinese);
            return chinese;
        }
    }
}
