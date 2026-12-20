using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Swiper;

/// <summary>
/// The keyboard. It never takes the focus (WS_EX_NOACTIVATE), so keys go to the window you were
/// typing in. Click a key to type it; hold the button down and slide across letters to type a word.
/// </summary>
sealed class KeyboardWindow : Window
{
    const double BarH = 44, TotalH = Layout.Height + BarH;
    static readonly Brush KeyBg = Hex("#2D2D30"), KeyPressed = Hex("#55555E"), KeyLatched = Hex("#2F6FB0"),
                          Dim = Hex("#9A9AA0"), Back = Hex("#1B1B1E");

    readonly List<Key> _keys = Layout.Build();
    readonly SwipeDecoder _decoder;
    readonly Canvas _canvas = new() { Width = Layout.Width, Height = Layout.Height, Background = Brushes.Transparent };
    readonly Polyline _trail = new()
    {
        Stroke = Hex("#994FA3FF"), StrokeThickness = 12, StrokeLineJoin = PenLineJoin.Round,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false,
    };
    readonly TextBlock[] _sugg = new TextBlock[4];
    readonly HashSet<ushort> _latched = []; // one-shot Shift/Ctrl/Alt/Win, cleared by the next key
    bool _caps;

    Key? _down;
    bool _swiping;
    readonly List<Point> _trace = [];
    List<string> _shown = [];
    string? _lastSwipe; // what the last swipe typed (word + space), until anything else is typed
    IntPtr _typedWindow; // the window Swiper or the real keyboard last typed into
    bool _afterChar;     // what was typed there last ends in a character, not a space: a swipe then starts with a space
    bool _lead;          // the last swipe started with that space

    public KeyboardWindow()
    {
        Title = "Swiper";
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/swiper.ico")); // taskbar button
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        ShowActivated = false;
        Background = Back;
        Width = Layout.Width;
        Height = TotalH;
        var wa = SystemParameters.WorkArea;
        Left = wa.Left + (wa.Width - Width) / 2;
        Top = wa.Bottom - Height - 8;

        _decoder = new SwipeDecoder(SwipeDecoder.LoadWords(), Layout.LetterCentres(_keys), Layout.U);

        foreach (var k in _keys)
        {
            k.Text = new TextBlock
            {
                Foreground = Brushes.White, FontSize = k.Label.Length > 1 ? 15 : 21,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            k.View = new Border { CornerRadius = new CornerRadius(6), Child = k.Text, IsHitTestVisible = false,
                                  Width = k.Bounds.Width - 6, Height = k.Bounds.Height - 6 };
            Canvas.SetLeft(k.View, k.Bounds.X + 3);
            Canvas.SetTop(k.View, k.Bounds.Y + 3);
            _canvas.Children.Add(k.View);
        }
        _canvas.Children.Add(_trail);
        _canvas.MouseLeftButtonDown += CanvasDown;
        _canvas.MouseMove += CanvasMove;
        _canvas.MouseLeftButtonUp += CanvasUp;
        _canvas.LostMouseCapture += (_, _) => CancelPress();
        _canvas.MouseLeave += (_, _) =>
        {
            if (!_mouseless) return;
            _armed = _skipUp = false; // leaving the keys drops a mouseless swipe
            CancelPress();
        };

        var root = new Grid { Width = Layout.Width, Height = TotalH };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(BarH) });
        root.RowDefinitions.Add(new RowDefinition());
        root.Children.Add(Bar());
        Grid.SetRow(_canvas, 1);
        root.Children.Add(_canvas);
        Content = new Viewbox { Child = root }; // resizing the window scales everything

        Refresh();
    }

    static SolidColorBrush Hex(string s) => (SolidColorBrush)new BrushConverter().ConvertFromString(s)!;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        const int GWL_EXSTYLE = -20, WS_EX_NOACTIVATE = 0x08000000, WS_EX_APPWINDOW = 0x40000;
        SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_APPWINDOW);
        HwndSource.FromHwnd(hwnd).AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
        {
            const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
            if (msg != WM_MOUSEACTIVATE) return IntPtr.Zero;
            handled = true;
            return MA_NOACTIVATE;
        });
        if (Input.TestLog == null) KeyHook.Start(RealBackspace, (vk, shortcut) =>
        {
            if (_lastSwipe != null) EndWord();
            if (!shortcut) Typed(vk);
        });
    }

    void Typed(uint vk)
    {
        _typedWindow = GetForegroundWindow();
        // Backspace usually leaves a character before the caret ("i " → "i").
        _afterChar = vk is Input.Back or >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A or >= 0x60 and <= 0x6F
                         or >= 0xBA and <= 0xC0 or >= 0xDB and <= 0xDE;
    }

    /// <summary>The real keyboard's Backspace right after a swipe deletes the whole word, like Swiper's own.</summary>
    bool RealBackspace()
    {
        if (_lastSwipe == null || GetForegroundWindow() != _typedWindow) return false;
        int n = _lastSwipe.Length;
        EndWord();
        _afterChar = _lead;
        Dispatcher.BeginInvoke(() => Input.Backspace(n)); // after the hook returns
        return true;
    }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    // ---- top bar: move handle, suggestions, size handle, close ----

    UIElement Bar()
    {
        var bar = new Grid();
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        for (int i = 0; i < _sugg.Length; i++) bar.ColumnDefinitions.Add(new ColumnDefinition());
        for (int i = 0; i < 3; i++) bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(BarH) });

        var ver = typeof(KeyboardWindow).Assembly.GetName().Version!;
        var title = Cell($"⠿ Swiper {ver.Major}.{ver.Minor}.{ver.Build}", 0, bar, 14);
        title.Cursor = Cursors.SizeAll;
        title.ToolTip = "Drag to move";
        Drag(title, (start, p) => { Left += p.X - start.X; Top += p.Y - start.Y; });

        for (int i = 0; i < _sugg.Length; i++)
        {
            int n = i;
            var cell = Cell("", i + 1, bar, 19);
            _sugg[i] = (TextBlock)cell.Child;
            cell.MouseLeftButtonUp += (_, _) => Pick(n);
        }

        _modeCell = Cell("⤳", _sugg.Length + 1, bar, 20);
        _modeCell.ToolTip = "Mouseless swiping: click the first letter, glide without holding the button, click the last letter";
        _modeCell.MouseLeftButtonUp += (_, _) => SetMouseless(!_mouseless);

        var size = Cell("⤡", _sugg.Length + 2, bar, 20);
        size.Cursor = Cursors.SizeNWSE;
        size.ToolTip = "Drag to resize";
        double startW = 0;
        Drag(size, (start, p) =>
        {
            if (startW == 0) startW = Width - start.X;
            Width = Math.Max(400, p.X + startW);
            Height = Width * TotalH / Layout.Width;
        }, () => startW = 0);

        var close = Cell("✕", _sugg.Length + 3, bar, 18);
        close.ToolTip = "Close Swiper";
        close.MouseLeftButtonUp += (_, _) => Close();
        return bar;
    }

    static Border Cell(string text, int col, Grid bar, double fontSize)
    {
        var b = new Border
        {
            Background = Brushes.Transparent,
            Child = new TextBlock { Text = text, Foreground = Dim, FontSize = fontSize,
                                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        Grid.SetColumn(b, col);
        bar.Children.Add(b);
        return b;
    }

    /// <summary>Drags with the mouse captured; positions are in window coordinates.</summary>
    void Drag(UIElement handle, Action<Point, Point> moved, Action? done = null)
    {
        Point? start = null;
        handle.MouseLeftButtonDown += (_, e) => { start = e.GetPosition(this); handle.CaptureMouse(); e.Handled = true; };
        handle.MouseMove += (_, e) => { if (start is { } s) moved(s, e.GetPosition(this)); };
        handle.MouseLeftButtonUp += (_, _) => { start = null; handle.ReleaseMouseCapture(); done?.Invoke(); };
    }

    // ---- keys and swipes ----

    Key? KeyAt(Point p) => _keys.FirstOrDefault(k => k.Bounds.Contains(p));

    void CanvasDown(object sender, MouseButtonEventArgs e) => ButtonDown(e.GetPosition(_canvas));
    void CanvasMove(object sender, MouseEventArgs e) => Move(e.GetPosition(_canvas));
    void CanvasUp(object sender, MouseButtonEventArgs e) => ButtonUp(e.GetPosition(_canvas));

    // Mouseless mode: click the first letter, glide with the button up, click the last letter.
    bool _mouseless;
    bool _armed;  // a mouseless swipe has started and waits for its ending click
    bool _skipUp; // the button-up of a mouseless start or end click
    Border? _modeCell;

    void SetMouseless(bool on)
    {
        _mouseless = on;
        _armed = _skipUp = false;
        CancelPress();
        _modeCell!.Background = on ? KeyLatched : Brushes.Transparent;
        ((TextBlock)_modeCell.Child).Foreground = on ? Brushes.White : Dim;
    }

    void ButtonDown(Point p)
    {
        if (_armed) { _armed = false; _skipUp = true; Move(p); Up(p); return; } // the ending click
        Down(p);
        if (_mouseless && _down?.Letter != null) _armed = _skipUp = true;
    }

    void ButtonUp(Point p)
    {
        if (_skipUp) { _skipUp = false; return; }
        Up(p);
    }

    void Down(Point p)
    {
        _down = KeyAt(p);
        if (_down == null) return;
        _swiping = false;
        _trace.Clear();
        _trace.Add(p);
        // No capture in mouseless mode (it would keep it after the button is up and take clicks on
        // other windows), nor when scripted (a capture with no button down takes the real mouse).
        if (!_scripted && !_mouseless) _canvas.CaptureMouse();
        Paint(_down, pressed: true);
    }

    void Move(Point p)
    {
        if (_down == null) return;
        _trace.Add(p);
        if (!_swiping && _down.Letter != null && !_down.Bounds.Contains(p))
        {
            _swiping = true; // left the first letter with the button held: it's a swipe
            Paint(_down, pressed: false);
            _trail.Points = new PointCollection(_trace);
        }
        else if (_swiping) _trail.Points.Add(p);
    }

    void Up(Point p)
    {
        if (_down == null) return;
        var key = _down;
        bool swiped = _swiping;
        _down = null;
        _canvas.ReleaseMouseCapture();
        _trail.Points = [];
        Paint(key, pressed: false);
        if (swiped) Swiped();
        else if (KeyAt(p) == key) Press(key);
    }

    void CancelPress()
    {
        if (_down == null) return;
        Paint(_down, pressed: false);
        _down = null;
        _trail.Points = [];
    }

    void Press(Key k)
    {
        switch (k.Vk)
        {
            case Input.Shift or Input.Ctrl or Input.Alt or Input.Win:
                if (!_latched.Add(k.Vk)) _latched.Remove(k.Vk);
                Refresh();
                return;
            case Input.Caps: // Swiper's own caps lock: Windows' key state isn't readable from an unfocused window
                _caps = !_caps;
                Refresh();
                return;
        }
        bool plain = _latched.Count == 0;
        if (_lastSwipe != null && plain && k.Vk == Input.Back)
        {
            Input.Backspace(_lastSwipe.Length); // like a phone: backspace after a swipe takes the whole word
            EndWord();
            _afterChar = _lead;
            return;
        }
        if (_lastSwipe != null && plain && k.Vk is 0xBC or 0xBE) Input.Backspace(1); // "word ," → "word,"

        var mods = _latched.ToList();
        if (k.Letter != null && _caps && !mods.Remove(Input.Shift)) mods.Add(Input.Shift);
        Input.Key(k.Vk, mods);
        if (!mods.Any(m => m is Input.Ctrl or Input.Alt or Input.Win)) Typed(k.Vk); // a shortcut types nothing
        _latched.Clear();
        EndWord();
        Refresh();
    }

    void Swiped()
    {
        var words = _decoder.Decode(_trace, _sugg.Length);
        if (words.Count == 0) return;
        bool cap = _latched.Contains(Input.Shift);
        _shown = words.Select(w => _caps ? w.ToUpperInvariant() : cap ? char.ToUpperInvariant(w[0]) + w[1..] : w).ToList();
        _latched.Clear();
        Refresh();
        _lastSwipe = null;
        _lead = _afterChar && GetForegroundWindow() == _typedWindow; // "i" + swipe → "i remember"
        Put(0);
    }

    void Pick(int n) { if (_lastSwipe != null && n < _shown.Count) Put(n); }

    /// <summary>
    /// Test mode (`--test log "steps"`), steps split by ";": "7.25,2" clicks the key at that
    /// column,row in key units, "7.25,2 4,1 10,1" swipes through those points, "pick1" picks suggestion 1,
    /// "mouseless" flips that mode (then a swipe is click, glide, click, and a lone point is one click).
    /// </summary>
    bool _scripted;

    public void RunSteps(string steps)
    {
        _scripted = true;
        foreach (var step in steps.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (step.StartsWith("pick")) { Pick(int.Parse(step[4..])); continue; }
            if (step == "mouseless") { SetMouseless(!_mouseless); continue; }
            var pts = step.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Split(','))
                .Select(a => new Point(double.Parse(a[0], CultureInfo.InvariantCulture) * Layout.U,
                                       (double.Parse(a[1], CultureInfo.InvariantCulture) + 0.5) * Layout.U)).ToList();
            ButtonDown(pts[0]);
            if (_mouseless) ButtonUp(pts[0]); // mouseless: a click, then glide with the button up
            for (int i = 1; i < pts.Count; i++)
                for (int s = 1; s <= 8; s++) Move(pts[i - 1] + (pts[i] - pts[i - 1]) * (s / 8.0));
            if (_mouseless && pts.Count == 1) continue;
            if (_mouseless) ButtonDown(pts[^1]);
            ButtonUp(pts[^1]);
        }
    }

    /// <summary>Types suggestion i, replacing what the last swipe typed.</summary>
    void Put(int i)
    {
        if (_lastSwipe != null) Input.Backspace(_lastSwipe.Length);
        _lastSwipe = (_lead ? " " : "") + _shown[i] + " ";
        _typedWindow = GetForegroundWindow();
        _afterChar = false;
        Input.Text(_lastSwipe);
        for (int j = 0; j < _sugg.Length; j++)
        {
            _sugg[j].Text = j < _shown.Count ? _shown[j] : "";
            _sugg[j].Foreground = j == i ? Brushes.White : Dim;
            _sugg[j].FontWeight = j == i ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }

    void EndWord()
    {
        _lastSwipe = null;
        _shown = [];
        foreach (var s in _sugg) s.Text = "";
    }

    void Refresh()
    {
        bool shift = _latched.Contains(Input.Shift);
        foreach (var k in _keys)
        {
            k.Text!.Text = k.Letter != null ? (shift ^ _caps ? k.Label.ToUpperInvariant() : k.Label)
                         : shift && k.Shifted != null ? k.Shifted : k.Label;
            Paint(k, pressed: false);
        }
    }

    void Paint(Key k, bool pressed) =>
        k.View!.Background = pressed ? KeyPressed : _latched.Contains(k.Vk) || (k.Vk == Input.Caps && _caps) ? KeyLatched : KeyBg;
}
