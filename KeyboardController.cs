#pragma warning disable CA1416

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace MyJarvis.Computer
{
    /// <summary>
    /// Ввод текста и нажатие клавиш через SendInput. Для текста используется KEYEVENTF_UNICODE —
    /// это позволяет печатать кириллицу и любые символы без переключения раскладки,
    /// в отличие от классического SendKeys.
    /// </summary>
    public class KeyboardController
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct INPUT
        {
            [FieldOffset(0)] public uint type;
            [FieldOffset(8)] public KEYBDINPUT ki; // union — на x64 offset 8 после type+padding
        }

        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_UNICODE = 0x0004;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        // Небольшой whitelist именованных клавиш для PressKey/Hotkey (Virtual-Key коды).
        private static readonly Dictionary<string, ushort> KeyMap = new(StringComparer.OrdinalIgnoreCase)
        {
            ["enter"] = 0x0D,
            ["esc"] = 0x1B,
            ["escape"] = 0x1B,
            ["tab"] = 0x09,
            ["space"] = 0x20,
            ["backspace"] = 0x08,
            ["ctrl"] = 0x11,
            ["alt"] = 0x12,
            ["shift"] = 0x10,
            ["win"] = 0x5B,
            ["up"] = 0x26,
            ["down"] = 0x28,
            ["left"] = 0x25,
            ["right"] = 0x27,
            ["f1"] = 0x70, ["f2"] = 0x71, ["f3"] = 0x72, ["f4"] = 0x73,
            ["f5"] = 0x74, ["f6"] = 0x75, ["f7"] = 0x76, ["f8"] = 0x77,
            ["f9"] = 0x78, ["f10"] = 0x79, ["f11"] = 0x7A, ["f12"] = 0x7B,
        };

        /// <summary>Печатает произвольный текст (Unicode) в текущее активное окно.</summary>
        public void TypeText(string text)
        {
            var inputs = new List<INPUT>();
            foreach (char c in text)
            {
                inputs.Add(new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wScan = c, dwFlags = KEYEVENTF_UNICODE } });
                inputs.Add(new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wScan = c, dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP } });
            }
            SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf(typeof(INPUT)));
        }

        /// <summary>Нажимает одну именованную клавишу (например "enter", "f5"). Возвращает false, если имя неизвестно.</summary>
        public bool PressKey(string keyName)
        {
            if (!KeyMap.TryGetValue(keyName, out var vk))
                return false;

            var inputs = new[]
            {
                new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wVk = vk } },
                new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wVk = vk, dwFlags = KEYEVENTF_KEYUP } }
            };
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
            return true;
        }

        /// <summary>Комбинация клавиш, например ["ctrl", "s"]. Модификаторы зажимаются, потом отпускаются в обратном порядке.</summary>
        public bool PressHotkey(IReadOnlyList<string> keys)
        {
            var vkCodes = new List<ushort>();
            foreach (var k in keys)
            {
                if (KeyMap.TryGetValue(k, out var vk))
                {
                    vkCodes.Add(vk);
                }
                else if (k.Length == 1)
                {
                    vkCodes.Add((ushort)char.ToUpper(k[0])); // буквы/цифры совпадают с VK-кодами A-Z, 0-9
                }
                else
                {
                    return false;
                }
            }

            var downs = new List<INPUT>();
            var ups = new List<INPUT>();
            foreach (var vk in vkCodes)
            {
                downs.Add(new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wVk = vk } });
                ups.Insert(0, new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wVk = vk, dwFlags = KEYEVENTF_KEYUP } });
            }

            var all = new List<INPUT>();
            all.AddRange(downs);
            all.AddRange(ups);

            SendInput((uint)all.Count, all.ToArray(), Marshal.SizeOf(typeof(INPUT)));
            return true;
        }
    }
}
