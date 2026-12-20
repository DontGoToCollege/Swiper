using System.Runtime.InteropServices;

namespace Swiper;

/// <summary>
/// Watches the real keyboard (a low-level hook) so a physical Backspace right after a swipe can
/// delete the whole word, and any other key ends the swipe's word. Swiper's own keys are skipped.
/// </summary>
static class KeyHook
{
    delegate IntPtr Proc(int code, IntPtr msg, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    struct KBDLLHOOKSTRUCT { public uint vk, scan, flags, time; public IntPtr extra; }

    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, Proc proc, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr msg, IntPtr data);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string? name);

    static Proc? _proc; // kept alive: the hook calls it from native code
    static bool _swallowUp;

    /// <param name="backspace">Called on a plain Backspace press; returns true when Swiper handled it (the key is then swallowed).</param>
    /// <param name="otherKey">Called on any other key press with its key code, and whether Ctrl, Alt or Win is held (a shortcut, not typing).</param>
    public static void Start(Func<bool> backspace, Action<uint, bool> otherKey)
    {
        _proc = (code, msg, data) =>
        {
            if (code >= 0)
            {
                var k = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(data);
                bool down = msg is 0x100 or 0x104; // WM_KEYDOWN, WM_SYSKEYDOWN
                if (k.extra != Input.Mark)
                {
                    if (!down && k.vk == Input.Back && _swallowUp) { _swallowUp = false; return 1; }
                    if (down && k.vk == Input.Back && !Held(0x10) && !Held(0x11) && !Held(0x12) && !Held(0x5B) && !Held(0x5C) && backspace())
                    {
                        _swallowUp = true;
                        return 1;
                    }
                    if (down && k.vk is not (0x10 or 0xA0 or 0xA1 or 0x11 or 0xA2 or 0xA3 or 0x12 or 0xA4 or 0xA5 or 0x14))
                        otherKey(k.vk, Held(0x11) || Held(0x12) || Held(0x5B) || Held(0x5C));
                }
            }
            return CallNextHookEx(IntPtr.Zero, code, msg, data);
        };
        SetWindowsHookEx(13 /* WH_KEYBOARD_LL */, _proc, GetModuleHandle(null), 0);
    }

    static bool Held(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;
}
