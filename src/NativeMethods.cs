using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace MpAutoEnd
{
    internal static class NativeMethods
    {
        // DPI Awareness
        [DllImport("user32.dll")]
        internal static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        internal static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        internal static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);

        internal static void EnableHighDpi()
        {
            try
            {
                if (!SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2))
                {
                    SetProcessDPIAware();
                }
            }
            catch
            {
                try { SetProcessDPIAware(); } catch { }
            }
        }

        // Global HotKey
        internal const int WM_HOTKEY = 0x0312;
        internal const uint MOD_NONE = 0x0000;

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        // Foreground Window Info
        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        internal static extern IntPtr WindowFromPoint(POINT point);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

        internal const uint GA_ROOT = 2;

        [StructLayout(LayoutKind.Sequential)]
        internal struct POINT
        {
            public int X;
            public int Y;
        }

        internal static string GetWindowTitle(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return string.Empty;
            var sb = new StringBuilder(256);
            GetWindowText(hWnd, sb, sb.Capacity);
            return sb.ToString().Trim();
        }

        internal static string GetForegroundWindowTitle()
        {
            return GetWindowTitle(GetForegroundWindow());
        }

        internal static string GetWindowTitleAtPoint(int x, int y)
        {
            IntPtr hWnd = WindowFromPoint(new POINT { X = x, Y = y });
            if (hWnd == IntPtr.Zero) return string.Empty;
            IntPtr root = GetAncestor(hWnd, GA_ROOT);
            if (root != IntPtr.Zero) hWnd = root;
            return GetWindowTitle(hWnd);
        }

        // SendInput
        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint KEYEVENTF_SCANCODE = 0x0008;
        private const uint MAPVK_VK_TO_VSC = 0;

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)]
            public MOUSEINPUT mi;
            [FieldOffset(0)]
            public KEYBDINPUT ki;
            [FieldOffset(0)]
            public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public UIntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public UIntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        // 判斷是否為擴充按鍵（如 End、Home、PageUp、PageDown、Insert、Delete、方向鍵）
        internal static bool IsExtendedKey(ushort vk)
        {
            switch (vk)
            {
                case 0x21: // PageUp
                case 0x22: // PageDown
                case 0x23: // End
                case 0x24: // Home
                case 0x25: // Left
                case 0x26: // Up
                case 0x27: // Right
                case 0x28: // Down
                case 0x2D: // Insert
                case 0x2E: // Delete
                case 0xA3: // RControl
                case 0xA5: // RMenu
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 模擬按下並放開指定按鍵。
        /// useScanCode = true 時採用硬體掃描碼（支援大多數 DirectInput 遊戲），
        /// 並正確附帶 KEYEVENTF_EXTENDEDKEY 避免 End 鍵被誤判為小鍵盤 1。
        /// </summary>
        internal static bool SendKeyPress(ushort virtualKeyCode, bool useScanCode, int holdDurationMs = 55)
        {
            ushort scanCode = (ushort)MapVirtualKey(virtualKeyCode, MAPVK_VK_TO_VSC);
            bool extended = IsExtendedKey(virtualKeyCode);

            uint downFlags = extended ? KEYEVENTF_EXTENDEDKEY : 0;
            uint upFlags = KEYEVENTF_KEYUP | (extended ? KEYEVENTF_EXTENDEDKEY : 0);

            ushort vkField = virtualKeyCode;
            if (useScanCode && scanCode != 0)
            {
                downFlags |= KEYEVENTF_SCANCODE;
                upFlags |= KEYEVENTF_SCANCODE;
                vkField = 0; // 使用 KEYEVENTF_SCANCODE 時由 scanCode + EXTENDEDKEY 決定按鍵
            }

            INPUT[] down = new INPUT[1];
            down[0].type = INPUT_KEYBOARD;
            down[0].U.ki = new KEYBDINPUT
            {
                wVk = vkField,
                wScan = scanCode,
                dwFlags = downFlags,
                time = 0,
                dwExtraInfo = UIntPtr.Zero
            };

            INPUT[] up = new INPUT[1];
            up[0].type = INPUT_KEYBOARD;
            up[0].U.ki = new KEYBDINPUT
            {
                wVk = vkField,
                wScan = scanCode,
                dwFlags = upFlags,
                time = 0,
                dwExtraInfo = UIntPtr.Zero
            };

            int size = Marshal.SizeOf(typeof(INPUT));
            uint sentDown = SendInput(1, down, size);
            if (holdDurationMs > 0)
            {
                Thread.Sleep(holdDurationMs);
            }
            uint sentUp = SendInput(1, up, size);

            return sentDown == 1 && sentUp == 1;
        }
    }
}
