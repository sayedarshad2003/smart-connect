using System.Runtime.InteropServices;

namespace SmartConnect.Host.Services;

/// <summary>
/// Injects mouse and keyboard events into Windows using Win32 SendInput.
/// </summary>
public sealed class Win32InputInjector
{
    private const uint InputMouse = 0;
    private const uint InputKeyboard = 1;

    private const uint MouseEventMove = 0x0001;
    private const uint MouseEventLeftDown = 0x0002;
    private const uint MouseEventLeftUp = 0x0004;
    private const uint MouseEventRightDown = 0x0008;
    private const uint MouseEventRightUp = 0x0010;
    private const uint MouseEventMiddleDown = 0x0020;
    private const uint MouseEventMiddleUp = 0x0040;
    private const uint MouseEventWheel = 0x0800;
    private const uint MouseEventHWheel = 0x01000;

    private const uint KeyEventKeyUp = 0x0002;
    private const uint KeyEventUnicode = 0x0004;

    public void MoveMouseRelative(int dx, int dy)
    {
        var input = new INPUT
        {
            type = InputMouse,
            U = new InputUnion
            {
                mi = new MOUSEINPUT
                {
                    dx = dx,
                    dy = dy,
                    dwFlags = MouseEventMove
                }
            }
        };
        SendInput(1, [input], Marshal.SizeOf<INPUT>());
    }

    public void SendMouseButton(ushort buttons, ushort flags)
    {
        bool isDown = (flags & 1) != 0;
        bool isUp = (flags & 2) != 0;
        bool isDoubleTap = (flags & 4) != 0;

        if (isDoubleTap && (buttons & 1) != 0)
        {
            SendMouseFlags(MouseEventLeftDown | MouseEventLeftUp);
            SendMouseFlags(MouseEventLeftDown | MouseEventLeftUp);
            return;
        }

        uint dwFlags = 0;
        if ((buttons & 1) != 0)
        {
            if (isDown) dwFlags |= MouseEventLeftDown;
            if (isUp) dwFlags |= MouseEventLeftUp;
        }
        if ((buttons & 2) != 0)
        {
            if (isDown) dwFlags |= MouseEventRightDown;
            if (isUp) dwFlags |= MouseEventRightUp;
        }
        if ((buttons & 4) != 0)
        {
            if (isDown) dwFlags |= MouseEventMiddleDown;
            if (isUp) dwFlags |= MouseEventMiddleUp;
        }

        if (dwFlags != 0)
        {
            SendMouseFlags(dwFlags);
        }
    }

    public void SendScroll(int wheelX, int wheelY)
    {
        if (wheelY != 0)
        {
            var input = new INPUT
            {
                type = InputMouse,
                U = new InputUnion
                {
                    mi = new MOUSEINPUT
                    {
                        mouseData = unchecked((uint)(wheelY * 120)),
                        dwFlags = MouseEventWheel
                    }
                }
            };
            SendInput(1, [input], Marshal.SizeOf<INPUT>());
        }

        if (wheelX != 0)
        {
            var input = new INPUT
            {
                type = InputMouse,
                U = new InputUnion
                {
                    mi = new MOUSEINPUT
                    {
                        mouseData = unchecked((uint)(wheelX * 120)),
                        dwFlags = MouseEventHWheel
                    }
                }
            };
            SendInput(1, [input], Marshal.SizeOf<INPUT>());
        }
    }

    public void SendText(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        var inputs = new List<INPUT>(text.Length * 2);
        foreach (char ch in text)
        {
            inputs.Add(new INPUT
            {
                type = InputKeyboard,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT { wScan = ch, dwFlags = KeyEventUnicode }
                }
            });
            inputs.Add(new INPUT
            {
                type = InputKeyboard,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT { wScan = ch, dwFlags = KeyEventUnicode | KeyEventKeyUp }
                }
            });
        }

        SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
    }

    public void SendVirtualKey(ushort vkCode, string action)
    {
        var inputs = new List<INPUT>(2);
        if (action is "down" or "press")
        {
            inputs.Add(new INPUT
            {
                type = InputKeyboard,
                U = new InputUnion { ki = new KEYBDINPUT { wVk = vkCode } }
            });
        }
        if (action is "up" or "press")
        {
            inputs.Add(new INPUT
            {
                type = InputKeyboard,
                U = new InputUnion { ki = new KEYBDINPUT { wVk = vkCode, dwFlags = KeyEventKeyUp } }
            });
        }

        if (inputs.Count > 0)
        {
            SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
        }
    }

    public static ushort? MapW3cKeyCode(string? code) => code switch
    {
        "Backspace" => 0x08,
        "Tab" => 0x09,
        "Enter" => 0x0D,
        "Escape" => 0x1B,
        "Space" => 0x20,
        "ArrowLeft" => 0x25,
        "ArrowUp" => 0x26,
        "ArrowRight" => 0x27,
        "ArrowDown" => 0x28,
        "Delete" => 0x2E,
        "MetaLeft" or "MetaRight" => 0x5B,
        _ => null
    };

    private static void SendMouseFlags(uint dwFlags)
    {
        var input = new INPUT
        {
            type = InputMouse,
            U = new InputUnion { mi = new MOUSEINPUT { dwFlags = dwFlags } }
        };
        SendInput(1, [input], Marshal.SizeOf<INPUT>());
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }
}
