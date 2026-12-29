using System.Collections.Generic;

namespace ZhuyinKeyboard
{
    internal enum KeyAction { Key, Modifier, WindowCommand }

    internal sealed class KeyDefinition
    {
        public readonly string Label;
        public readonly string ShiftLabel;
        public readonly string Zhuyin;
        public readonly ushort VirtualKey;
        public readonly float Units;
        public readonly KeyAction Action;
        public readonly bool Extended;

        public KeyDefinition(string label, ushort virtualKey, string zhuyin, string shiftLabel, float units, KeyAction action, bool extended)
        {
            Label = label;
            VirtualKey = virtualKey;
            Zhuyin = zhuyin;
            ShiftLabel = shiftLabel;
            Units = units;
            Action = action;
            Extended = extended;
        }

        public string AccessibleLabel
        {
            get { return Zhuyin.Length == 0 ? Label : Label + "，" + Zhuyin; }
        }
    }

    internal static class KeyboardLayout
    {
        private static KeyDefinition K(string label, ushort vk, string zhuyin, string shifted)
        {
            return new KeyDefinition(label, vk, zhuyin, shifted, 1, KeyAction.Key, false);
        }

        private static KeyDefinition Special(string label, ushort vk, float units)
        {
            return new KeyDefinition(label, vk, "", "", units, KeyAction.Key, vk >= 0x21 && vk <= 0x2E);
        }

        private static KeyDefinition Modifier(string label, ushort vk, float units)
        {
            return new KeyDefinition(label, vk, "", "", units, KeyAction.Modifier, vk == 0x5B);
        }

        // Microsoft Bopomofo standard (Taiwan / 大千) physical key positions.
        public static readonly KeyDefinition[][] Rows = {
            new[] {
                K("`", 0xC0, "", "~"), K("1", 0x31, "ㄅ", "!"), K("2", 0x32, "ㄉ", "@"),
                K("3", 0x33, "ˇ", "#"), K("4", 0x34, "ˋ", "$"), K("5", 0x35, "ㄓ", "%"),
                K("6", 0x36, "ˊ", "^"), K("7", 0x37, "˙", "&"), K("8", 0x38, "ㄚ", "*"),
                K("9", 0x39, "ㄞ", "("), K("0", 0x30, "ㄢ", ")"), K("-", 0xBD, "ㄦ", "_"),
                K("=", 0xBB, "", "+"), Special("Backspace", 0x08, 2)
            },
            new[] {
                Special("Tab", 0x09, 1.5f), K("Q", 0x51, "ㄆ", ""), K("W", 0x57, "ㄊ", ""),
                K("E", 0x45, "ㄍ", ""), K("R", 0x52, "ㄐ", ""), K("T", 0x54, "ㄔ", ""),
                K("Y", 0x59, "ㄗ", ""), K("U", 0x55, "ㄧ", ""), K("I", 0x49, "ㄛ", ""),
                K("O", 0x4F, "ㄟ", ""), K("P", 0x50, "ㄣ", ""), K("[", 0xDB, "", "{"),
                K("]", 0xDD, "", "}"), new KeyDefinition("\\", 0xDC, "", "|", 1.5f, KeyAction.Key, false)
            },
            new[] {
                Special("Caps", 0x14, 1.75f), K("A", 0x41, "ㄇ", ""), K("S", 0x53, "ㄋ", ""),
                K("D", 0x44, "ㄎ", ""), K("F", 0x46, "ㄑ", ""), K("G", 0x47, "ㄕ", ""),
                K("H", 0x48, "ㄘ", ""), K("J", 0x4A, "ㄨ", ""), K("K", 0x4B, "ㄜ", ""),
                K("L", 0x4C, "ㄠ", ""), K(";", 0xBA, "ㄤ", ":"), K("'", 0xDE, "", "\""),
                Special("Enter", 0x0D, 2.25f)
            },
            new[] {
                Modifier("Shift", 0x10, 2.25f), K("Z", 0x5A, "ㄈ", ""), K("X", 0x58, "ㄌ", ""),
                K("C", 0x43, "ㄏ", ""), K("V", 0x56, "ㄒ", ""), K("B", 0x42, "ㄖ", ""),
                K("N", 0x4E, "ㄙ", ""), K("M", 0x4D, "ㄩ", ""), K(",", 0xBC, "ㄝ", "<"),
                K(".", 0xBE, "ㄡ", ">"), K("/", 0xBF, "ㄥ", "?"), Modifier("Shift", 0x10, 2.75f)
            },
            new[] {
                Modifier("Ctrl", 0x11, 1.25f), Modifier("Win", 0x5B, 1.25f), Modifier("Alt", 0x12, 1.25f),
                Special("Space", 0x20, 4.25f), Modifier("Alt", 0x12, 1), Modifier("Ctrl", 0x11, 1), Special("Esc", 0x1B, 1),
                Special("←", 0x25, 1), Special("↑", 0x26, 1), Special("↓", 0x28, 1), Special("→", 0x27, 1)
            }
        };

        public static IEnumerable<KeyDefinition> AllKeys
        {
            get { foreach (KeyDefinition[] row in Rows) foreach (KeyDefinition key in row) yield return key; }
        }
    }
}
