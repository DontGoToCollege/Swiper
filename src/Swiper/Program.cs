using System.Windows;

namespace Swiper;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--selftest")
            return SwipeDecoder.SelfTest(args.Length > 1 ? args[1] : "swiper-selftest.txt");
        // --test <file>: off-screen, not on top, and typing goes to the file (background tests).
        var app = new Application();
        var window = new KeyboardWindow();
        if (args.Length > 1 && args[0] == "--test")
        {
            Input.TestLog = args[1];
            window.Left = window.Top = -32000;
            window.Topmost = false;
            if (args.Length > 2) window.ContentRendered += (_, _) => { window.RunSteps(args[2]); window.Close(); };
        }
        return app.Run(window);
    }
}
