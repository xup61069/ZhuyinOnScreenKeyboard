using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ZhuyinKeyboard.Tests
{
    // Use actual output: TSF input mode need not match IMM32 conversion flags.
    internal static class ImeShiftTests
    {
        [DllImport("imm32.dll")] private static extern IntPtr ImmGetContext(IntPtr window);
        [DllImport("imm32.dll")] private static extern bool ImmReleaseContext(IntPtr window, IntPtr context);
        [DllImport("imm32.dll", CharSet = CharSet.Unicode)] private static extern int ImmGetCompositionStringW(IntPtr context, uint kind, byte[] value, uint length);
        [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint source, uint target, bool attach);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);
        private static bool mouseHeld;
        private static IntPtr targetWindow;

        [STAThread]
        private static int Main()
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            IntPtr previousWindow = NativeMethods.GetForegroundWindow();
            Form host = null; TextBox text = null; Exception hostError = null;
            using (ManualResetEvent ready = new ManualResetEvent(false))
            using (KeyboardForm keyboard = new KeyboardForm(new WindowsInputSender()))
            {
                // Match an external application with a separate UI thread and message loop.
                Thread hostThread = new Thread(delegate() {
                    try
                    {
                        using (Form window = new Form())
                        using (TextBox input = new TextBox())
                        {
                            host = window; text = input;
                            window.Text = "注音小鍵盤 — Shift 中英文切換測試"; window.Size = new Size(420, 160);
                            input.Multiline = true; input.Dock = DockStyle.Fill; input.ImeMode = ImeMode.NoControl; window.Controls.Add(input);
                            InputLanguage.CurrentInputLanguage = InputLanguage.InstalledInputLanguages.Cast<InputLanguage>().First(language => language.Culture.Name == "zh-TW");
                            window.Shown += delegate { input.Focus(); ready.Set(); };
                            Application.Run(window);
                        }
                    }
                    catch (Exception error) { hostError = error; ready.Set(); }
                });
                hostThread.SetApartmentState(ApartmentState.STA); hostThread.IsBackground = true;
                bool threadStarted = false;
                try
                {
                    foreach (int key in new[] { 0x01, 0x10, 0x11, 0x12, 0x5B, 0x5C })
                        if ((NativeMethods.GetAsyncKeyState(key) & 0x8000) != 0) throw new Exception("Release mouse and modifier keys before testing.");
                    hostThread.Start(); threadStarted = true;
                    if (!ready.WaitOne(5000)) throw new Exception("Test host did not start.");
                    if (hostError != null) throw hostError;
                    targetWindow = host.Handle;
                    host.Invoke((MethodInvoker)delegate { host.Activate(); text.Focus(); }); Pump();
                    host.Invoke((MethodInvoker)delegate {
                        uint process; uint target = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out process);
                        uint own = GetCurrentThreadId(); bool attached = own != target && AttachThreadInput(own, target, true);
                        try { NativeMethods.SetForegroundWindow(host.Handle); text.Focus(); }
                        finally { if (attached) AttachThreadInput(own, target, false); }
                    });
                    host.Invoke((MethodInvoker)delegate { text.Focus(); }); keyboard.Show(); Pump(); RequireTarget();
                    bool initial = ReadNativeMode(keyboard, text);
                    // A Shift sent independently of the UI must also update the labels.
                    KeyboardButton digit = keyboard.KeyButtons.Single(key => key.Definition.Label == "1");
                    for (int i = 0; i < 2; i++)
                    {
                        RequireTarget();
                        if (!new WindowsInputSender().Send(new[] { new KeyStroke(0x10, false, false), new KeyStroke(0x10, true, false) }))
                            throw new Exception("Independent Shift failed");
                        Pump(400);
                        Equal(i == 0 ? !initial : initial, digit.Legend == "ㄅ");
                        Equal(i == 0 ? !initial : initial, ReadNativeMode(keyboard, text));
                    }
                    Console.WriteLine("PASS independent Shift changes keycaps before typing");
                    keyboard.PressKey(KeyboardLayout.AllKeys.First(key => key.Label == "Ctrl"));
                    if (digit.Legend != "1") throw new Exception("Shortcut did not reveal the number row");
                    keyboard.PressKey(KeyboardLayout.AllKeys.First(key => key.Label == "Ctrl"));
                    Equal(initial, digit.Legend == "ㄅ");
                    foreach (KeyboardButton shift in keyboard.KeyButtons.Where(button => button.Definition.VirtualKey == 0x10))
                    {
                        for (int i = 0; i < 2; i++)
                        {
                            bool before = ReadNativeMode(keyboard, text);
                            Tap(shift, 80);
                            Equal(!before, ReadNativeMode(keyboard, text));
                        }
                    }
                    Console.WriteLine("PASS both Shift buttons toggle between Chinese composition and 1, with matching legends");
                    KeyboardButton leftShift = keyboard.KeyButtons.First(button => button.Definition.VirtualKey == 0x10);
                    for (int i = 0; i < 2; i++)
                    {
                        bool before = ReadNativeMode(keyboard, text);
                        MoveTo(leftShift); Mouse(true); Pump(KeyboardButton.ShiftHoldDelay + 100);
                        if ((NativeMethods.GetAsyncKeyState(0xA1) & 0x8000) == 0) throw new Exception("Right Shift did not stay down.");
                        if (i == 0) keyboard.PressKey(KeyboardLayout.AllKeys.First(key => key.Label == "A"));
                        else new WindowsInputSender().Send(new[] { new KeyStroke(0x41, false, false), new KeyStroke(0x41, true, false) });
                        Pump(80); Mouse(false); Pump(); RequireTarget();
                        keyboard.PressKey(KeyboardLayout.AllKeys.First(key => key.Label == "Esc")); Pump();
                        Equal(before, ReadNativeMode(keyboard, text));
                    }
                    Console.WriteLine("PASS held Shift chords preserve the input language");
                    MoveTo(leftShift); Mouse(true); Pump(1500);
                    if ((NativeMethods.GetAsyncKeyState(0xA1) & 0x8000) == 0) throw new Exception("Held Shift was released early.");
                    Mouse(false); Pump();
                    MoveTo(leftShift); Mouse(true); Pump(80);
                    NativeMethods.SendMessage(leftShift.Handle, 0x02A3, IntPtr.Zero, IntPtr.Zero); Pump(); Mouse(false); Pump();
                    if ((NativeMethods.GetAsyncKeyState(0x10) & 0x8000) != 0) throw new Exception("Cancelled Shift was left down.");
                    for (int i = 0; i < 4; i++)
                    {
                        bool before = ReadNativeMode(keyboard, text);
                        Tap(leftShift, 80, 150);
                        Equal(!before, ReadNativeMode(keyboard, text));
                    }
                    if (ReadNativeMode(keyboard, text) != initial) { Tap(leftShift, 80); Equal(initial, ReadNativeMode(keyboard, text)); }
                    Console.WriteLine("PASS long hold and cancellation release Shift, consecutive taps toggle reliably");
                    // Stop the editor message pump briefly. The keyboard must remain responsive.
                    using (ManualResetEvent paused = new ManualResetEvent(false))
                    {
                        // An STA WaitOne can still dispatch sent window messages.
                        host.BeginInvoke((MethodInvoker)delegate { paused.Set(); Thread.Sleep(1500); });
                        if (!paused.WaitOne(1500)) throw new Exception("Editor did not pause");
                        var elapsed = System.Diagnostics.Stopwatch.StartNew();
                        Pump(600);
                        if (digit.AccessibleName != digit.Definition.AccessibleLabel)
                            throw new Exception("Expected dual legends, got " + digit.AccessibleName + " after " + elapsed.ElapsedMilliseconds + " ms");
                        keyboard.ToggleVisibility(); Pump(50);
                        if (keyboard.Visible || elapsed.ElapsedMilliseconds >= 1300)
                            throw new Exception("Keyboard did not hide during editor stall");
                        host.Invoke((MethodInvoker)delegate { text.Focus(); });
                    }
                    keyboard.ToggleVisibility(); Pump(400);
                    Equal(initial, ReadNativeMode(keyboard, text));
                    Console.WriteLine("PASS stalled editor fallback, hide and recovery");
                    return 0;
                }
                catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
                finally
                {
                    if (mouseHeld) Mouse(false);
                    bool restore = host != null && !host.IsDisposed && NativeMethods.GetForegroundWindow() == host.Handle;
                    keyboard.Close();
                    if (host != null && !host.IsDisposed && host.IsHandleCreated) host.Invoke((MethodInvoker)delegate { host.Close(); });
                    if (threadStarted) hostThread.Join(5000);
                    if (restore && previousWindow != IntPtr.Zero) NativeMethods.SetForegroundWindow(previousWindow);
                }
            }
        }

        private static bool ReadNativeMode(KeyboardForm keyboard, TextBox text)
        {
            RequireTarget(); text.Invoke((MethodInvoker)delegate { text.Clear(); });
            keyboard.PressKey(KeyboardLayout.AllKeys.First(key => key.Label == "1")); Pump(); RequireTarget();
            bool native = (bool)text.Invoke((Func<bool>)delegate {
                IntPtr context = ImmGetContext(text.Handle);
                try
                {
                    byte[] buffer = new byte[512]; int length = ImmGetCompositionStringW(context, 8, buffer, (uint)buffer.Length);
                    string composition = length > 0 ? System.Text.Encoding.Unicode.GetString(buffer, 0, length) : "";
                    if (composition.Length > 0 && text.Text.Length == 0) return true;
                    if (composition.Length == 0 && text.Text == "1") return false;
                    throw new Exception("Unexpected real IME output: " + composition + ", " + text.Text);
                }
                finally { if (context != IntPtr.Zero) ImmReleaseContext(text.Handle, context); }
            });
            keyboard.PressKey(KeyboardLayout.AllKeys.First(key => key.Label == "Esc")); Pump();
            text.Invoke((MethodInvoker)delegate { text.Clear(); });
            foreach (KeyboardButton button in keyboard.KeyButtons.Where(key => key.Definition.Label == "1"))
                if (button.Legend != (native ? "ㄅ" : "1"))
                    throw new Exception("Keycap disagrees with real composition. Native=" + native + ", legend=" + button.Legend);
            return native;
        }
        private static void Equal(bool expected, bool actual) { if (expected != actual) throw new Exception("Expected native input " + expected + ", got " + actual); }
        private static void MoveTo(KeyboardButton shift)
        {
            Cursor.Position = shift.PointToScreen(new Point(shift.Width / 2, shift.Height / 2)); Pump(30);
            if (WindowFromPoint(Cursor.Position) != shift.Handle)
            {
                IntPtr actual = WindowFromPoint(Cursor.Position);
                uint pid; NativeMethods.GetWindowThreadProcessId(actual, out pid);
                var name = new System.Text.StringBuilder(64); NativeMethods.GetClassName(actual, name, name.Capacity);
                throw new Exception("Test key obstructed by " + name + ", pid=" + pid + " at " + Cursor.Position + " key=" + shift.RectangleToScreen(shift.ClientRectangle));
            }
        }
        private static void Tap(KeyboardButton shift, int hold, int settle = 350) { MoveTo(shift); Mouse(true); Pump(hold); Mouse(false); Pump(settle); }
        private static void RequireTarget() { if (NativeMethods.GetForegroundWindow() != targetWindow) throw new Exception("IME test lost focus; input cancelled."); }
        private static void Mouse(bool down)
        {
            if (down) RequireTarget();
            NativeMethods.Input input = new NativeMethods.Input(); input.Data.Mouse.Flags = down ? 2u : 4u;
            if (NativeMethods.SendInput(1, new[] { input }, Marshal.SizeOf(typeof(NativeMethods.Input))) != 1) throw new Exception("Mouse input failed.");
            mouseHeld = down;
        }
        private static void Pump() { Pump(350); }
        private static void Pump(int milliseconds)
        {
            System.Diagnostics.Stopwatch elapsed = System.Diagnostics.Stopwatch.StartNew();
            do { Application.DoEvents(); Thread.Sleep(10); } while (elapsed.ElapsedMilliseconds < milliseconds);
        }
    }
}
