using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ZhuyinKeyboard
{
    internal sealed class KeyStroke
    {
        internal readonly ushort VirtualKey;
        internal readonly bool KeyUp;
        internal readonly bool Extended;
        internal readonly bool ReleaseOnFailure;
        internal KeyStroke(ushort virtualKey, bool keyUp, bool extended) : this(virtualKey, keyUp, extended, true) { }
        internal KeyStroke(ushort virtualKey, bool keyUp, bool extended, bool releaseOnFailure)
        {
            VirtualKey = virtualKey; KeyUp = keyUp; Extended = extended; ReleaseOnFailure = releaseOnFailure;
        }
    }

    internal interface IInputSender
    {
        bool Send(IList<KeyStroke> strokes);
        bool IsDown(ushort virtualKey);
    }

    internal sealed class WindowsInputSender : IInputSender
    {
        public bool IsDown(ushort virtualKey)
        {
            return (NativeMethods.GetAsyncKeyState(virtualKey) & 0x8000) != 0;
        }

        public bool Send(IList<KeyStroke> strokes)
        {
            uint processId;
            uint threadId = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out processId);
            IntPtr layout = NativeMethods.GetKeyboardLayout(threadId);
            NativeMethods.Input[] inputs = new NativeMethods.Input[strokes.Count];
            for (int i = 0; i < strokes.Count; i++)
            {
                KeyStroke stroke = strokes[i];
                // Right Shift also works with IMEs that reserve left Shift for chords.
                uint scan = NativeMethods.MapVirtualKeyEx(stroke.VirtualKey == 0x10 ? 0xA1u : stroke.VirtualKey, 0, layout);
                inputs[i].Type = 1;
                inputs[i].Data.Keyboard = new NativeMethods.KeyboardInput {
                    VirtualKey = scan == 0 ? stroke.VirtualKey : (ushort)0,
                    ScanCode = (ushort)scan,
                    Flags = (scan == 0 ? 0u : 0x0008u) | (stroke.KeyUp ? 0x0002u : 0u) | (stroke.Extended ? 0x0001u : 0u)
                };
            }
            uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(NativeMethods.Input)));
            if (sent == inputs.Length) return true;

            // A partial batch must not leave one of our synthetic modifiers held.
            // Never release a modifier that was already down before this batch.
            List<NativeMethods.Input> releases = new List<NativeMethods.Input>();
            for (int i = (int)sent - 1; i >= 0; i--)
            {
                if (strokes[i].KeyUp || !strokes[i].ReleaseOnFailure) continue;
                NativeMethods.Input release = inputs[i];
                release.Data.Keyboard.Flags |= 0x0002;
                releases.Add(release);
            }
            if (releases.Count > 0)
                NativeMethods.SendInput((uint)releases.Count, releases.ToArray(), Marshal.SizeOf(typeof(NativeMethods.Input)));
            return false;
        }
    }

    internal sealed class KeyboardController
    {
        private readonly IInputSender sender;
        private readonly HashSet<ushort> armed = new HashSet<ushort>();
        private static readonly ushort[] ModifierOrder = { 0x5B, 0x11, 0x12, 0x10 };
        private bool shiftHeld;
        private bool ownsShift;
        internal event EventHandler Changed;
        internal KeyboardController(IInputSender sender) { this.sender = sender; }

        internal bool HasArmedModifiers { get { return armed.Count != 0; } }
        internal bool IsArmed(ushort key) { return key == 0x10 ? shiftHeld : armed.Contains(key); }
        internal void ClearModifiers() { armed.Clear(); EndShift(); }

        internal bool BeginShift()
        {
            if (shiftHeld) return true;
            if (ownsShift && !EndShift()) return false;
            ownsShift = !sender.IsDown(0x10);
            if (ownsShift && !sender.Send(new[] { new KeyStroke(0x10, false, false) }))
            {
                ownsShift = false;
                return false;
            }
            shiftHeld = true;
            OnChanged();
            return true;
        }

        internal bool EndShift()
        {
            shiftHeld = false;
            bool success = !ownsShift || sender.Send(new[] { new KeyStroke(0x10, true, false) });
            if (success) ownsShift = false;
            OnChanged();
            return success;
        }

        internal bool Press(KeyDefinition key)
        {
            if (key.VirtualKey == 0x10)
            {
                // Keep a tap atomic: don't repaint, yield, or switch targets
                // between key-down and key-up. Held Shift uses Begin/EndShift.
                if (ownsShift && !shiftHeld && !EndShift()) return false;
                if (shiftHeld || sender.IsDown(0x10)) return true;
                return sender.Send(new[] {
                    new KeyStroke(0x10, false, false), new KeyStroke(0x10, true, false)
                });
            }
            if (key.Action == KeyAction.Modifier)
            {
                if (!armed.Add(key.VirtualKey)) armed.Remove(key.VirtualKey);
                OnChanged();
                return true;
            }
            List<KeyStroke> strokes = new List<KeyStroke>();
            List<ushort> pressed = new List<ushort>();
            foreach (ushort modifier in ModifierOrder)
            {
                if (!armed.Contains(modifier) || sender.IsDown(modifier)) continue;
                strokes.Add(new KeyStroke(modifier, false, modifier == 0x5B));
                pressed.Add(modifier);
            }

            ushort virtualKey = key.VirtualKey;
            // Don't send a key-up for a key physically held by the user.
            bool alreadyDown = sender.IsDown(virtualKey);
            strokes.Add(new KeyStroke(virtualKey, false, key.Extended, !alreadyDown));
            if (!alreadyDown) strokes.Add(new KeyStroke(virtualKey, true, key.Extended));
            for (int i = pressed.Count - 1; i >= 0; i--)
                strokes.Add(new KeyStroke(pressed[i], true, pressed[i] == 0x5B));
            bool changed = HasArmedModifiers;
            armed.Clear();
            bool success = sender.Send(strokes);
            if (changed) OnChanged();
            return success;
        }

        private void OnChanged() { if (Changed != null) Changed(this, EventArgs.Empty); }
    }
}
