using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ZhuyinKeyboard.Tests
{
    internal sealed class FakeSender : IInputSender
    {
        internal readonly HashSet<ushort> Held = new HashSet<ushort>();
        internal readonly List<KeyStroke> Sent = new List<KeyStroke>();
        internal readonly List<KeyStroke> History = new List<KeyStroke>();
        internal bool Succeed = true;
        internal int Calls;
        public bool IsDown(ushort key) { return Held.Contains(key); }
        public bool Send(IList<KeyStroke> strokes) { Calls++; Sent.Clear(); Sent.AddRange(strokes); History.AddRange(strokes); return Succeed; }
    }

    internal sealed class ObservedTextBox : TextBox
    {
        internal int ShiftDowns;
        internal int ShiftUps;
        internal readonly List<Keys> KeyDowns = new List<Keys>();
        protected override void OnKeyDown(KeyEventArgs e) { KeyDowns.Add(e.KeyCode); if (e.KeyCode == Keys.ShiftKey) ShiftDowns++; base.OnKeyDown(e); }
        protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.ShiftKey) ShiftUps++; base.OnKeyUp(e); }
    }

    internal static class KeyboardTests
    {
        private static int passed;
        private static bool mouseHeld;
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool AttachThreadInput(uint source, uint target, bool attach);
        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point point);

        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Run("complete standard Zhuyin layout", TestLayout);
                Run("native INPUT size matches process architecture", delegate {
                    Equal(IntPtr.Size == 8 ? 40 : 28, Marshal.SizeOf(typeof(NativeMethods.Input)));
                });
                Run("ordinary key sends down and up", delegate {
                    FakeSender fake = new FakeSender(); new KeyboardController(fake).Press(Find("A"));
                    Sequence(fake, "65d 65u");
                });
                Run("Ctrl arms without sending global input", delegate {
                    FakeSender fake = new FakeSender(); KeyboardController controller = new KeyboardController(fake);
                    controller.Press(Find("Ctrl")); True(controller.IsArmed(0x11)); Equal(0, fake.Calls);
                    controller.Press(Find("Ctrl")); True(!controller.IsArmed(0x11)); Equal(0, fake.Calls);
                });
                Run("each Shift tap sends a complete pair and never latches", delegate {
                    FakeSender fake = new FakeSender(); KeyboardController controller = new KeyboardController(fake);
                    True(controller.Press(Find("Shift"))); True(!controller.IsArmed(0x10));
                    True(controller.Press(Find("Shift"))); True(!controller.IsArmed(0x10));
                    Equal(2, fake.Calls);
                    History(fake, "16d 16u 16d 16u");
                });
                Run("held Shift remains down across a Ctrl A chord", delegate {
                    FakeSender fake = new FakeSender(); KeyboardController controller = new KeyboardController(fake);
                    controller.Press(Find("Ctrl")); True(controller.BeginShift()); True(controller.IsArmed(0x10));
                    controller.Press(Find("A")); True(controller.IsArmed(0x10)); True(!controller.IsArmed(0x11));
                    True(controller.EndShift()); True(!controller.IsArmed(0x10));
                    History(fake, "16d 17d 65d 65u 17u 16u");
                });
                Run("existing physical Shift is never released", delegate {
                    FakeSender fake = new FakeSender(); fake.Held.Add(0x10); KeyboardController controller = new KeyboardController(fake);
                    True(controller.Press(Find("Shift"))); Equal(0, fake.Calls);
                    True(controller.BeginShift()); True(controller.EndShift()); Equal(0, fake.Calls);
                });
                Run("cancelling releases only the Shift owned by this keyboard", delegate {
                    FakeSender fake = new FakeSender(); KeyboardController controller = new KeyboardController(fake);
                    controller.BeginShift(); controller.ClearModifiers(); controller.EndShift();
                    History(fake, "16d 16u"); True(!controller.IsArmed(0x10));
                });
                Run("failed Shift down does not leave a held modifier", delegate {
                    FakeSender fake = new FakeSender(); fake.Succeed = false; KeyboardController controller = new KeyboardController(fake);
                    True(!controller.BeginShift()); True(!controller.IsArmed(0x10));
                    controller.EndShift(); Equal(1, fake.Calls);
                });
                Run("a failed Shift release can be retried", delegate {
                    FakeSender fake = new FakeSender(); KeyboardController controller = new KeyboardController(fake);
                    controller.BeginShift(); fake.Succeed = false; True(!controller.EndShift());
                    fake.Succeed = true; True(controller.EndShift()); History(fake, "16d 16u 16u");
                });
                Run("physical modifiers are never released", delegate {
                    FakeSender fake = new FakeSender(); fake.Held.Add(0x11); KeyboardController controller = new KeyboardController(fake);
                    controller.Press(Find("Ctrl")); controller.Press(Find("A")); Sequence(fake, "65d 65u");
                });
                Run("physically held ordinary key is never released", delegate {
                    FakeSender fake = new FakeSender(); fake.Held.Add(0x41); new KeyboardController(fake).Press(Find("A"));
                    Sequence(fake, "65d"); True(!fake.Sent[0].ReleaseOnFailure);
                });
                Run("Win Space chord releases Windows key", delegate {
                    FakeSender fake = new FakeSender(); KeyboardController controller = new KeyboardController(fake);
                    controller.Press(Find("Win")); controller.Press(Find("Space"));
                    Sequence(fake, "91d 32d 32u 91u"); True(fake.Sent[0].Extended && fake.Sent[3].Extended);
                });
                Run("held Windows key is preserved", delegate {
                    FakeSender fake = new FakeSender(); fake.Held.Add(0x5B); KeyboardController controller = new KeyboardController(fake);
                    controller.Press(Find("Win")); controller.Press(Find("Space"));
                    Sequence(fake, "32d 32u");
                });
                Run("failed input reports failure and clears armed keys", delegate {
                    FakeSender fake = new FakeSender(); fake.Succeed = false; KeyboardController controller = new KeyboardController(fake);
                    controller.Press(Find("Ctrl")); True(!controller.Press(Find("Q"))); True(!controller.IsArmed(0x11));
                });
                Run("arrow keys carry extended flag", delegate {
                    foreach (string label in new[] { "←", "↑", "↓", "→" }) True(Find(label).Extended);
                    True(!Find("Enter").Extended);
                });
                Run("key legends track mode, case, symbols, and unknown input methods", delegate {
                    using (KeyboardButton a = new KeyboardButton(Find("A")))
                    using (KeyboardButton digit = new KeyboardButton(Find("1")))
                    {
                        a.SetLegends(InputMode.Zhuyin, false, false); Equal("ㄇ", a.Legend);
                        a.SetLegends(InputMode.Zhuyin, false, false, true); Equal("A", a.Legend);
                        a.SetLegends(InputMode.Zhuyin, false, false); Equal("ㄇ", a.Legend);
                        digit.SetLegends(InputMode.Zhuyin, false, false); Equal("ㄅ", digit.Legend);
                        a.SetLegends(InputMode.English, false, false); Equal("a", a.Legend);
                        digit.SetLegends(InputMode.English, false, false); Equal("1", digit.Legend);
                        a.SetLegends(InputMode.English, false, true); Equal("A", a.Legend);
                        a.SetLegends(InputMode.English, true, true); Equal("a", a.Legend);
                        digit.SetLegends(InputMode.English, true, true); Equal("!", digit.Legend);
                        a.SetLegends(InputMode.Unknown, false, false); Equal("A，ㄇ", a.AccessibleName);
                    }
                });
                Run("all sizes fit without overlapping keys", TestWindowLayout);
                Run("mouse activation is suppressed", TestNoActivation);
                Run("all ordinary keys repeat while toggles and modifiers do not", delegate {
                    using (KeyboardForm form = new KeyboardForm(new FakeSender()))
                        foreach (KeyboardButton button in form.KeyButtons)
                            Equal(button.Definition.Action == KeyAction.Key && button.Definition.VirtualKey != 0x14, button.CanRepeat);
                });
                Run("startup command quotes the executable and uses quiet startup", delegate {
                    Equal("\"C:\\Keyboard App\\ZhuyinKeyboard.exe\" --startup", StartupRegistration.CommandFor(@"C:\Keyboard App\ZhuyinKeyboard.exe"));
                });
                Run("launch creates only a taskbar button until requested", delegate {
                    using (KeyboardForm keyboard = new KeyboardForm(new FakeSender()))
                    using (TaskbarForm taskbar = new TaskbarForm(keyboard))
                    {
                        IntPtr handle = keyboard.Handle;
                        taskbar.Show(); Pump(60); True(!keyboard.Visible);
                        taskbar.RequestToggle(); Pump(60); True(keyboard.Visible);
                        taskbar.RequestToggle(); Pump(60); True(!keyboard.Visible);
                    }
                });
                Run("one click recovers an off-screen or minimized keyboard", delegate {
                    using (KeyboardForm keyboard = new KeyboardForm(new FakeSender()))
                    {
                        keyboard.ToggleVisibility(); Pump(80);
                        keyboard.Location = new Point(-25000, -25000);
                        keyboard.ToggleVisibility(); Pump(80);
                        True(keyboard.Visible && Screen.FromControl(keyboard).WorkingArea.Contains(keyboard.Bounds));
                        NativeMethods.ShowWindow(keyboard.Handle, 7); // SW_SHOWMINNOACTIVE
                        Pump(80); True(NativeMethods.IsIconic(keyboard.Handle));
                        keyboard.ToggleVisibility(); Pump(80);
                        True(keyboard.Visible && !NativeMethods.IsIconic(keyboard.Handle));
                        True(Screen.FromControl(keyboard).WorkingArea.Contains(keyboard.Bounds));
                        keyboard.ToggleVisibility(); Pump(80); True(!keyboard.Visible);
                    }
                });
                int previewIndex = Array.IndexOf(args, "--preview");
                if (previewIndex >= 0) RenderPreview(args[previewIndex + 1]);
                if (args.Contains("--integration")) Run("real SendInput to an isolated text window", TestRealInput);
                Console.WriteLine("PASS: " + passed + " tests");
                return 0;
            }
            catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
        }

        private static KeyDefinition Find(string label) { return KeyboardLayout.AllKeys.First(key => key.Label == label); }
        private static void Run(string name, Action test) { test(); passed++; Console.WriteLine("PASS " + name); }
        private static void True(bool value) { if (!value) throw new Exception("Assertion failed"); }
        private static void Equal<T>(T expected, T actual) { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception("Expected [" + expected + "], got [" + actual + "]"); }
        private static void Sequence(FakeSender sender, string expected) { Equal(expected, string.Join(" ", sender.Sent.Select(key => key.VirtualKey + (key.KeyUp ? "u" : "d")))); }
        private static void History(FakeSender sender, string expected) { Equal(expected, string.Join(" ", sender.History.Select(key => key.VirtualKey + (key.KeyUp ? "u" : "d")))); }

        private static void TestLayout()
        {
            Equal(5, KeyboardLayout.Rows.Length);
            foreach (KeyDefinition[] row in KeyboardLayout.Rows) Equal(15f, row.Sum(key => key.Units));
            string actual = string.Concat(KeyboardLayout.AllKeys.Select(key => key.Zhuyin));
            string symbols = "ㄅㄆㄇㄈㄉㄊㄋㄌㄍㄎㄏㄐㄑㄒㄓㄔㄕㄖㄗㄘㄙㄧㄨㄩㄚㄛㄜㄝㄞㄟㄠㄡㄢㄣㄤㄥㄦˊˇˋ˙";
            Equal(symbols.Length, actual.Length);
            foreach (char symbol in symbols) Equal(1, actual.Count(value => value == symbol));
            Equal("ㄅ", Find("1").Zhuyin); Equal("ㄆ", Find("Q").Zhuyin); Equal("ㄇ", Find("A").Zhuyin); Equal("ㄈ", Find("Z").Zhuyin);
            Equal("ㄓ", Find("5").Zhuyin); Equal("ㄨ", Find("J").Zhuyin); Equal("ㄩ", Find("M").Zhuyin);
            Equal("ˇ", Find("3").Zhuyin); Equal("ˋ", Find("4").Zhuyin); Equal("ˊ", Find("6").Zhuyin); Equal("˙", Find("7").Zhuyin);
        }

        private static void TestWindowLayout()
        {
            using (KeyboardForm form = new KeyboardForm(new FakeSender()))
            {
                IntPtr handle = form.Handle;
                Equal(new Size(840, 293), form.ClientSize);
                Equal(KeyboardLayout.AllKeys.Count() + 1, form.Controls.Count);
                foreach (Size size in new[] { new Size(600, 216), new Size(690, 244), new Size(840, 293), new Size(1380, 440) })
                {
                    form.ClientSize = size;
                    KeyboardButton[] buttons = form.KeyButtons.ToArray();
                    Equal(KeyboardLayout.AllKeys.Count(), buttons.Length);
                    for (int i = 0; i < buttons.Length; i++)
                    {
                        True(form.ClientRectangle.Contains(buttons[i].Bounds));
                        True(!form.MinimizeButton.Bounds.IntersectsWith(buttons[i].Bounds));
                        True(buttons[i].Width >= 32 && buttons[i].Height >= 32);
                        True(!string.IsNullOrEmpty(buttons[i].AccessibleName));
                        for (int j = i + 1; j < buttons.Length; j++) True(!buttons[i].Bounds.IntersectsWith(buttons[j].Bounds));
                    }
                }
                Equal(4, form.KeyButtons.Count(button => button.Definition.Extended && button.Definition.Action == KeyAction.Key));
            }
        }

        private static void TestNoActivation()
        {
            using (KeyboardForm form = new KeyboardForm(new FakeSender()))
            {
                Equal(new IntPtr(NativeMethods.MaNoActivate), NativeMethods.SendMessage(form.Handle, NativeMethods.WmMouseActivate, IntPtr.Zero, IntPtr.Zero));
                foreach (KeyboardButton button in form.KeyButtons)
                    Equal(new IntPtr(NativeMethods.MaNoActivate), NativeMethods.SendMessage(button.Handle, NativeMethods.WmMouseActivate, IntPtr.Zero, IntPtr.Zero));
                Equal(new IntPtr(NativeMethods.MaNoActivate), NativeMethods.SendMessage(form.MinimizeButton.Handle, NativeMethods.WmMouseActivate, IntPtr.Zero, IntPtr.Zero));
                True(form.IsPinned && !form.ShowInTaskbar);
                int styles = NativeMethods.GetWindowLong(form.Handle, -20);
                True((styles & NativeMethods.WsExNoActivate) != 0);
                True((styles & 0x00000008) != 0);
            }
        }

        private static void RenderPreview(string path)
        {
            using (KeyboardForm form = new KeyboardForm(new FakeSender()))
            {
                form.Show();
                Application.DoEvents();
                form.ClientSize = new Size(840, 293);
                foreach (InputMode mode in new[] { InputMode.Zhuyin, InputMode.English, InputMode.Unknown })
                using (Bitmap bitmap = new Bitmap(form.Width, form.Height))
                {
                    form.SetInputMode(mode);
                    form.DrawToBitmap(bitmap, form.ClientRectangle);
                    bitmap.Save(mode == InputMode.Zhuyin ? path : System.IO.Path.ChangeExtension(path, mode + ".png"), ImageFormat.Png);
                }
            }
            Console.WriteLine("Preview: " + path);
        }

        // Only sends to a window owned by this test. Abort if the user changes focus.
        private static void TestRealInput()
        {
            if (new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }.Any(key => (NativeMethods.GetAsyncKeyState(key) & 0x8000) != 0))
                throw new Exception("Release physical modifiers before the integration test.");
            IntPtr previousForeground = NativeMethods.GetForegroundWindow();
            InputLanguage previousLanguage = InputLanguage.CurrentInputLanguage;
            using (Form host = new Form())
            using (ObservedTextBox text = new ObservedTextBox())
            using (KeyboardForm keyboard = new KeyboardForm(new WindowsInputSender()))
            using (TaskbarForm taskbar = new TaskbarForm(keyboard))
            {
                try
                {
                    host.Text = "注音小鍵盤 — 自動輸入測試";
                    host.Size = new Size(420, 160);
                    text.Multiline = true; text.Dock = DockStyle.Fill; host.Controls.Add(text);
                    InputLanguage english = InputLanguage.InstalledInputLanguages.Cast<InputLanguage>().FirstOrDefault(language => language.Culture.Name == "en-US");
                    if (english == null) throw new Exception("English (US) layout is needed for the isolated integration test.");
                    InputLanguage.CurrentInputLanguage = english;
                    host.Show(); host.Activate(); text.Focus(); Pump();
                    bool activated = NativeMethods.SetForegroundWindow(host.Handle);
                    if (!activated)
                    {
                        uint foregroundProcess;
                        uint foregroundThread = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out foregroundProcess);
                        uint ownThread = GetCurrentThreadId();
                        bool attached = AttachThreadInput(ownThread, foregroundThread, true);
                        try { activated = NativeMethods.SetForegroundWindow(host.Handle); }
                        finally { if (attached) AttachThreadInput(ownThread, foregroundThread, false); }
                    }
                    Pump();
                    RequireFocus(host, "activating test host (SetForegroundWindow=" + activated + ")");
                    text.Focus(); Pump(); True(text.Focused);
                    keyboard.Show(); Pump();
                    RequireFocus(host, "showing keyboard (keyboard=" + keyboard.Handle + ", test PID=" + System.Diagnostics.Process.GetCurrentProcess().Id + ")");
                    keyboard.SetPinned(false); Pump(); RequireFocus(host, "unpinning keyboard");
                    True((NativeMethods.GetWindowLong(keyboard.Handle, -20) & 8) == 0);
                    keyboard.SetPinned(true); Pump(); RequireFocus(host, "pinning keyboard");
                    True((NativeMethods.GetWindowLong(keyboard.Handle, -20) & 8) != 0);
                    keyboard.ChangeSize(-1); Pump(); RequireFocus(host, "resizing keyboard");
                    keyboard.ContextMenuStrip.Show(keyboard, new Point(8, 8)); Pump();
                    keyboard.ContextMenuStrip.Close(); Pump(); RequireFocus(host, "closing context menu");
                    True(text.Focused);
                    bool caps = (NativeMethods.GetKeyState(0x14) & 1) != 0;
                    Action<string> press = delegate(string label) {
                        RequireFocus(host, "before " + label);
                        KeyboardButton button = keyboard.KeyButtons.First(key => key.Definition.Label == label);
                        MouseButton(button, true);
                        MouseButton(button, false);
                        Pump();
                        RequireFocus(host, "after " + label);
                        True(text.Focused);
                    };
                    press("A"); Equal(caps ? "A" : "a", text.Text);
                    int shiftDowns = text.ShiftDowns, shiftUps = text.ShiftUps;
                    press("Shift");
                    Equal(shiftDowns + 1, text.ShiftDowns); Equal(shiftUps + 1, text.ShiftUps);
                    press("B"); Equal(caps ? "AB" : "ab", text.Text);
                    press("Backspace"); Equal(caps ? "A" : "a", text.Text);
                    KeyboardButton shift = keyboard.KeyButtons.First(button => button.Definition.VirtualKey == 0x10);
                    MouseButton(shift, true); Pump(KeyboardButton.ShiftHoldDelay + 100);
                    True((NativeMethods.GetAsyncKeyState(0x10) & 0x8000) != 0);
                    RequireFocus(host, "holding Shift while typing");
                    True(keyboard.PressKey(Find("B"))); Pump();
                    MouseButton(shift, false); Pump();
                    Equal(caps ? "Ab" : "aB", text.Text);
                    press("Backspace"); Equal(caps ? "A" : "a", text.Text);
                    press("C"); press("←"); press("D"); Equal(caps ? "ADC" : "adc", text.Text);
                    press("Ctrl");
                    KeyboardButton letter = keyboard.KeyButtons.First(key => key.Definition.Label == "A");
                    MouseButton(letter, true); Pump(1400); MouseButton(letter, false); Pump();
                    Equal(3, text.SelectionLength);
                    Console.WriteLine("PASS held Ctrl+A never repeats unmodified A");
                    press("Z"); Equal(caps ? "Z" : "z", text.Text);
                    using (TextBox second = new TextBox())
                    {
                        host.Controls.Add(second);
                        press("Ctrl"); second.Focus(); Pump();
                        True(!keyboard.KeyButtons.Any(key => key.Definition.Label == "Ctrl" && key.Selected));
                        text.Focus(); Pump();
                        Console.WriteLine("PASS changing fields cancels armed modifiers");
                    }
                    TestBackspaceHold(host, keyboard, text, press);
                    TestTaskbar(host, keyboard, text, taskbar);
                    TestOrdinaryHold(host, keyboard, text, caps);
                    // Closing while Shift is held must release our synthetic key.
                    MouseButton(shift, true); Pump(KeyboardButton.ShiftHoldDelay + 100);
                    True((NativeMethods.GetAsyncKeyState(0x10) & 0x8000) != 0);
                    keyboard.Close(); Pump();
                    True((NativeMethods.GetAsyncKeyState(0x10) & 0x8000) == 0);
                    True((NativeMethods.GetAsyncKeyState(0x11) & 0x8000) == 0);
                }
                finally
                {
                    if (mouseHeld) ReleaseTestMouse();
                    bool mayRestore = NativeMethods.GetForegroundWindow() == host.Handle;
                    InputLanguage.CurrentInputLanguage = previousLanguage;
                    keyboard.Close(); host.Close();
                    if (mayRestore && previousForeground != IntPtr.Zero) NativeMethods.SetForegroundWindow(previousForeground);
                }
            }
        }

        private static void Pump()
        {
            Pump(120);
        }

        private static void Pump(int milliseconds)
        {
            System.Diagnostics.Stopwatch elapsed = System.Diagnostics.Stopwatch.StartNew();
            do { Application.DoEvents(); Thread.Sleep(10); } while (elapsed.ElapsedMilliseconds < milliseconds);
            Application.DoEvents();
        }

        private static void MouseButton(KeyboardButton button, bool down)
        {
            if (down)
            {
                Cursor.Position = button.PointToScreen(new Point(button.Width / 2, button.Height / 2)); Application.DoEvents();
                Equal(button.Handle, WindowFromPoint(Cursor.Position));
            }
            NativeMethods.Input input = new NativeMethods.Input();
            input.Data.Mouse.Flags = down ? 0x0002u : 0x0004u;
            Equal(1u, NativeMethods.SendInput(1, new[] { input }, Marshal.SizeOf(typeof(NativeMethods.Input))));
            mouseHeld = down;
        }

        private static void ReleaseTestMouse()
        {
            NativeMethods.Input input = new NativeMethods.Input(); input.Data.Mouse.Flags = 0x0004;
            NativeMethods.SendInput(1, new[] { input }, Marshal.SizeOf(typeof(NativeMethods.Input)));
            mouseHeld = false;
        }

        private static void TestBackspaceHold(Form host, KeyboardForm keyboard, TextBox text, Action<string> press)
        {
            KeyboardButton backspace = keyboard.KeyButtons.First(button => button.Definition.VirtualKey == 0x08);
            text.Text = new string('x', 100); text.SelectionStart = text.TextLength;
            press("Backspace"); Equal(99, text.TextLength);
            RequireFocus(host, "before holding Backspace");
            MouseButton(backspace, true); Pump(1900);
            RequireFocus(host, "after holding Backspace");
            True(text.TextLength < 98);
            MouseButton(backspace, false); Pump();
            int releasedLength = text.TextLength;
            Pump(600); Equal(releasedLength, text.TextLength);

            MouseButton(backspace, true); Pump();
            NativeMethods.SendMessage(backspace.Handle, 0x02A3, IntPtr.Zero, IntPtr.Zero); // WM_MOUSELEAVE
            Pump(); int leftLength = text.TextLength;
            Pump(1100); Equal(leftLength, text.TextLength);
            MouseButton(backspace, false);

            using (Form other = new Form())
            using (TextBox otherText = new TextBox())
            {
                otherText.Text = "untouched"; other.Controls.Add(otherText);
                RequireFocus(host, "before Backspace focus change");
                MouseButton(backspace, true); Pump();
                other.Show(); other.Activate(); otherText.Focus(); Pump();
                Equal(other.Handle, NativeMethods.GetForegroundWindow());
                int previousLength = text.TextLength;
                Pump(1300); Equal("untouched", otherText.Text); Equal(previousLength, text.TextLength);
                MouseButton(backspace, false);
                other.Close(); host.Activate(); text.Focus(); Pump(); RequireFocus(host, "restoring test focus");
            }
            Console.WriteLine("PASS Backspace: single deletion, repeat, release, pointer leave, and focus change");
        }

        private static void RequireFocus(Form host, string step)
        {
            IntPtr foreground = NativeMethods.GetForegroundWindow();
            if (foreground == host.Handle) return;
            uint processId;
            NativeMethods.GetWindowThreadProcessId(foreground, out processId);
            throw new Exception("Test focus lost while " + step + "; host=" + host.Handle + ", foreground=" + foreground + ", foreground PID=" + processId);
        }

        private static void TestOrdinaryHold(Form host, KeyboardForm keyboard, ObservedTextBox text, bool caps)
        {
            foreach (string label in new[] { "A", "1", "Space", ".", "Enter" })
            {
                text.Clear();
                KeyboardButton button = keyboard.KeyButtons.First(key => key.Definition.Label == label);
                RequireFocus(host, "before holding " + label);
                MouseButton(button, true); Pump(1500);
                RequireFocus(host, "after holding " + label);
                MouseButton(button, false); Pump();
                string expected = label == "A" ? (caps ? "A" : "a") : label == "Space" ? " " : label == "Enter" ? "\r\n" : label;
                if (text.TextLength < expected.Length * 2) throw new Exception("Holding " + label + " did not repeat; text length=" + text.TextLength);
                Equal(string.Concat(Enumerable.Repeat(expected, text.TextLength / expected.Length)), text.Text);
                string released = text.Text;
                Pump(400); Equal(released, text.Text);
                Console.WriteLine("PASS repeat " + label + ": " + released.Length + " characters");
            }
            foreach (string label in new[] { "←", "→" })
            {
                bool vertical = label == "↑" || label == "↓";
                bool backward = label == "←" || label == "↑";
                text.Text = vertical ? string.Join("\r\n", Enumerable.Repeat(new string('x', 40), 50)) : new string('x', 500);
                text.SelectionStart = text.TextLength / 2; text.SelectionLength = 0;
                text.ScrollToCaret(); Pump();
                text.KeyDowns.Clear();
                int before = text.SelectionStart;
                KeyboardButton button = keyboard.KeyButtons.First(key => key.Definition.Label == label);
                RequireFocus(host, "before holding " + label);
                MouseButton(button, true); Pump(1500);
                RequireFocus(host, "after holding " + label);
                MouseButton(button, false); Pump();
                int after = text.SelectionStart;
                if (text.KeyDowns.Count < 2 || !(backward ? after < before : after > before))
                    throw new Exception("Holding " + label + " did not move repeatedly; before=" + before + ", after=" + after + ", keys=" + string.Join(",", text.KeyDowns));
                Pump(400); Equal(after, text.SelectionStart);
                Console.WriteLine("PASS repeat " + label + ": " + before + " -> " + after);
            }
            TestVerticalArrows(host, keyboard);
            Console.WriteLine("PASS held letters, digits, spaces, punctuation, Enter, and all four arrows; release stops repeat");
        }

        private static void TestVerticalArrows(Form originalHost, KeyboardForm keyboard)
        {
            // Native multiline EDIT scrolling releases capture on its own thread.
            // Use a separate UI thread, as an external application would.
            Form host = null; ObservedTextBox text = null; Exception failure = null;
            using (ManualResetEvent ready = new ManualResetEvent(false))
            {
                Thread hostThread = new Thread(delegate() {
                    try
                    {
                        using (Form window = new Form())
                        using (ObservedTextBox input = new ObservedTextBox())
                        {
                            host = window; text = input;
                            InputLanguage.CurrentInputLanguage = InputLanguage.InstalledInputLanguages.Cast<InputLanguage>().First(language => language.Culture.Name == "en-US");
                            window.Text = "注音小鍵盤 — 獨立視窗方向鍵測試"; window.Size = new Size(420, 160);
                            input.Multiline = true; input.Dock = DockStyle.Fill; window.Controls.Add(input);
                            window.Shown += delegate { input.Focus(); ready.Set(); };
                            Application.Run(window);
                        }
                    }
                    catch (Exception error) { failure = error; ready.Set(); }
                });
                hostThread.IsBackground = true; hostThread.SetApartmentState(ApartmentState.STA); hostThread.Start();
                try
                {
                    True(ready.WaitOne(5000)); if (failure != null) throw failure;
                    host.Invoke((MethodInvoker)delegate { host.Activate(); text.Focus(); }); Pump();
                    foreach (string label in new[] { "↑", "↓" })
                    {
                        host.Invoke((MethodInvoker)delegate {
                            text.Text = string.Join("\r\n", Enumerable.Repeat(new string('x', 40), 100));
                            text.SelectionStart = text.TextLength / 2; text.SelectionLength = 0; text.ScrollToCaret(); text.KeyDowns.Clear();
                        });
                        Pump(); RequireFocus(host, "before holding " + label);
                        int before = (int)text.Invoke((Func<int>)delegate { return text.SelectionStart; });
                        KeyboardButton button = keyboard.KeyButtons.First(key => key.Definition.Label == label);
                        MouseButton(button, true); Pump(1500); MouseButton(button, false); Pump();
                        RequireFocus(host, "after holding " + label);
                        int after = (int)text.Invoke((Func<int>)delegate { return text.SelectionStart; });
                        int count = (int)text.Invoke((Func<int>)delegate { return text.KeyDowns.Count(key => key == (label == "↑" ? Keys.Up : Keys.Down)); });
                        if (count < 2 || !(label == "↑" ? after < before : after > before)) throw new Exception("Vertical repeat failed: " + label + ", count=" + count + ", before=" + before + ", after=" + after);
                        Pump(400); Equal(after, (int)text.Invoke((Func<int>)delegate { return text.SelectionStart; }));
                        Console.WriteLine("PASS repeat " + label + ": " + before + " -> " + after + ", " + count + " key-downs");
                    }
                }
                finally
                {
                    if (mouseHeld) ReleaseTestMouse();
                    if (host != null && !host.IsDisposed && host.IsHandleCreated) host.Invoke((MethodInvoker)delegate { host.Close(); });
                    True(hostThread.Join(5000));
                    originalHost.Activate(); Pump(); RequireFocus(originalHost, "returning from arrow test");
                }
            }
        }

        private static void TestTaskbar(Form host, KeyboardForm keyboard, TextBox text, TaskbarForm taskbar)
        {
            {
                taskbar.Show(); Pump();
                True(taskbar.ShowInTaskbar && NativeMethods.IsIconic(taskbar.Handle));
                int styles = NativeMethods.GetWindowLong(taskbar.Handle, -20);
                True((styles & NativeMethods.WsExAppWindow) != 0 && (styles & NativeMethods.WsExToolWindow) == 0);
                RequireFocus(host, "showing taskbar button");
                Point position = keyboard.Location;
                text.Text = "taskbar test"; text.SelectionStart = 4;
                for (int i = 0; i < 4; i++)
                {
                    NativeMethods.SendMessage(taskbar.Handle, NativeMethods.WmActivate, new IntPtr(1), IntPtr.Zero);
                    Pump(30);
                    NativeMethods.SendMessage(taskbar.Handle, NativeMethods.WmSysCommand, new IntPtr(NativeMethods.ScRestore), IntPtr.Zero);
                    Pump(250); Equal(i % 2 != 0, keyboard.Visible);
                    True(NativeMethods.IsIconic(taskbar.Handle));
                    RequireFocus(host, "toggling keyboard from taskbar");
                    True(text.Focused); Equal(4, text.SelectionStart); Equal(position, keyboard.Location);
                }
                MouseButton(keyboard.MinimizeButton, true); Pump(80);
                MouseButton(keyboard.MinimizeButton, false); Pump();
                True(!keyboard.Visible);
                RequireFocus(host, "minimizing from the keyboard");
                True(text.Focused); Equal(4, text.SelectionStart);
                taskbar.RequestToggle(); Pump(); True(keyboard.Visible);
                True(text.Focused); Equal(4, text.SelectionStart);
                KeyboardButton a = keyboard.KeyButtons.First(key => key.Definition.Label == "A");
                text.Clear(); MouseButton(a, true); Pump();
                taskbar.RequestToggle(); Pump(); True(!keyboard.Visible);
                string hiddenText = text.Text;
                Pump(1200); Equal(hiddenText, text.Text);
                MouseButton(a, false);
                taskbar.RequestToggle(); Pump(); True(keyboard.Visible);
                KeyboardButton shift = keyboard.KeyButtons.First(key => key.Definition.VirtualKey == 0x10);
                MouseButton(shift, true); Pump(KeyboardButton.ShiftHoldDelay + 100); True((NativeMethods.GetAsyncKeyState(0x10) & 0x8000) != 0);
                taskbar.RequestToggle(); Pump(); True(!keyboard.Visible);
                True((NativeMethods.GetAsyncKeyState(0x10) & 0x8000) == 0);
                MouseButton(shift, false); Pump();
                taskbar.RequestToggle(); Pump(); True(keyboard.Visible);
                taskbar.Hide();
            }
            Console.WriteLine("PASS taskbar show/hide, focus and caret preservation, repeat cancellation, and Shift release");
        }
    }
}
