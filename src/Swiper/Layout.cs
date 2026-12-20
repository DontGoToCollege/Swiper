using System.Windows;
using System.Windows.Controls;

namespace Swiper;

sealed class Key(string label, ushort vk, double width, string? shifted)
{
    public readonly string Label = label;
    public readonly string? Shifted = shifted;
    public readonly ushort Vk = vk;
    public readonly double Width = width;
    public Rect Bounds;
    public Border? View;
    public TextBlock? Text;
    public char? Letter => Label.Length == 1 && Label[0] is >= 'a' and <= 'z' ? Label[0] : null;
}

/// <summary>A US keyboard, 15 key units wide and 5 rows high.</summary>
static class Layout
{
    public const double U = 60, Width = 15 * U, Height = 5 * U;

    static Key K(string label, ushort vk, double w = 1, string? shifted = null) => new(label, vk, w, shifted);
    static IEnumerable<Key> Letters(string s) => s.Select(c => K(c.ToString(), (ushort)char.ToUpperInvariant(c)));

    public static List<Key> Build()
    {
        var rows = new List<Key>[]
        {
            [K("`", 0xC0, 1, "~"), .. "1234567890".Select((c, i) => K(c.ToString(), c, 1, "!@#$%^&*()"[i].ToString())),
             K("-", 0xBD, 1, "_"), K("=", 0xBB, 1, "+"), K("Bksp", Input.Back, 2)],
            [K("Tab", 0x09, 1.5), .. Letters("qwertyuiop"), K("[", 0xDB, 1, "{"), K("]", 0xDD, 1, "}"), K("\\", 0xDC, 1.5, "|")],
            [K("Caps", Input.Caps, 1.75), .. Letters("asdfghjkl"), K(";", 0xBA, 1, ":"), K("'", 0xDE, 1, "\""), K("Enter", 0x0D, 2.25)],
            [K("Shift", Input.Shift, 2.25), .. Letters("zxcvbnm"), K(",", 0xBC, 1, "<"), K(".", 0xBE, 1, ">"), K("/", 0xBF, 1, "?"), K("Shift", Input.Shift, 2.75)],
            [K("Esc", 0x1B, 1.25), K("Ctrl", Input.Ctrl, 1.5), K("Win", Input.Win, 1.25), K("Alt", Input.Alt, 1.25), K("Space", 0x20, 5.75),
             K("←", 0x25), K("↑", 0x26), K("↓", 0x28), K("→", 0x27)],
        };
        var keys = new List<Key>();
        for (int r = 0; r < rows.Length; r++)
        {
            double x = 0;
            foreach (var k in rows[r]) { k.Bounds = new Rect(x * U, r * U, k.Width * U, U); x += k.Width; keys.Add(k); }
        }
        return keys;
    }

    public static Dictionary<char, Point> LetterCentres(IEnumerable<Key> keys) =>
        keys.Where(k => k.Letter != null).ToDictionary(k => k.Letter!.Value, k => new Point(k.Bounds.X + k.Bounds.Width / 2, k.Bounds.Y + k.Bounds.Height / 2));
}
