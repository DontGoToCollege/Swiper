using System.Runtime.InteropServices;

namespace Swiper;

/// <summary>Types into whatever window has the keyboard focus, through SendInput.</summary>
static class Input
{
    public const ushort Back = 0x08, Shift = 0x10, Ctrl = 0x11, Alt = 0x12, Caps = 0x14, Win = 0x5B;

    /// <summary>Tags Swiper's own key events so KeyHook can tell them from the real keyboard.</summary>
    public static readonly IntPtr Mark = 0x53575052;

    // shortcut: INPUT laid out for 64-bit only (40 bytes, union at 8); the publish is win-x64.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public KEYBDINPUT ki; }

    [StructLayout(LayoutKind.Sequential)]
    struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

    const uint KEYUP = 0x2, UNICODE = 0x4, EXTENDED = 0x1;

    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);

    static INPUT Vk(ushort vk, bool up)
    {
        // Arrows, Delete, Insert, Home/End/PgUp/PgDn and Win are extended keys.
        bool ext = vk is >= 0x21 and <= 0x2E or Win;
        return new INPUT { type = 1, ki = new KEYBDINPUT { wVk = vk, wScan = (ushort)MapVirtualKey(vk, 0), dwFlags = (up ? KEYUP : 0) | (ext ? EXTENDED : 0), dwExtraInfo = Mark } };
    }

    /// <summary>Set by `--test &lt;file&gt;`: what would be typed is written here instead of sent.</summary>
    public static string? TestLog;

    static void Send(List<INPUT> list)
    {
        if (TestLog != null)
        {
            var parts = list.Where(i => (i.ki.dwFlags & KEYUP) == 0)
                            .Select(i => (i.ki.dwFlags & UNICODE) != 0 ? ((char)i.ki.wScan).ToString() : $"<{i.ki.wVk:X2}>");
            System.IO.File.AppendAllText(TestLog, string.Concat(parts) + "\n");
            return;
        }
        SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf<INPUT>());
    }

    /// <summary>Presses one key with the given modifiers held.</summary>
    public static void Key(ushort vk, IReadOnlyList<ushort> mods)
    {
        var list = new List<INPUT>();
        foreach (var m in mods) list.Add(Vk(m, false));
        list.Add(Vk(vk, false));
        list.Add(Vk(vk, true));
        for (int i = mods.Count - 1; i >= 0; i--) list.Add(Vk(mods[i], true));
        Send(list);
    }

    public static void Backspace(int times)
    {
        var list = new List<INPUT>();
        for (int i = 0; i < times; i++) { list.Add(Vk(Back, false)); list.Add(Vk(Back, true)); }
        Send(list);
    }

    /// <summary>Types text as Unicode characters, whatever the keyboard layout or Caps Lock.</summary>
    public static void Text(string s)
    {
        var list = new List<INPUT>();
        foreach (var c in s)
        {
            list.Add(new INPUT { type = 1, ki = new KEYBDINPUT { wScan = c, dwFlags = UNICODE, dwExtraInfo = Mark } });
            list.Add(new INPUT { type = 1, ki = new KEYBDINPUT { wScan = c, dwFlags = UNICODE | KEYUP, dwExtraInfo = Mark } });
        }
        Send(list);
    }
}
