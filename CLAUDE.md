# Swiper: notes for Claude

On-screen keyboard for Windows with phone-style swipe typing. Started 2026-12-19 (spun off from a FileHub chat; unrelated to FileHub).

- C# .NET 8 WPF, code only (no XAML): `src\Swiper`. `KeyboardWindow` (UI, presses, swipes, suggestions), `Layout` (US keys, 15×5 units of 60 DIPs), `SwipeDecoder` (word ranking + `--selftest`), `Input` (SendInput).
- **Build with `C:\Program Files\dotnet\dotnet.exe`:** the x86 `dotnet` first on PATH has no SDK ("No .NET SDKs were found"). `publish.ps1` already does; `-Test` builds into `dist\test` without archiving.
- Version: `<Version>` in `Swiper.csproj` (shown on the keyboard's bar). `publish.ps1` refuses an archived version, then keeps `Swiper.exe` at the root and `Versions\Archive\Swiper-<ver>.exe`; release with `gh release create v<ver> Swiper.exe`.
- Never takes focus: `WS_EX_NOACTIVATE` + `WM_MOUSEACTIVATE` → `MA_NOACTIVATE`, `ShowActivated=false`, and no focusable WPF controls (a `Focus()` call activates the window). Moving and resizing are its own capture drags for the same reason.
- Caps is Swiper's own latch, not Windows' Caps Lock: an unfocused thread can't read the real key state. Swiped words are typed as Unicode (`KEYEVENTF_UNICODE`), keys as VK codes with the latched modifiers held.
- Decoder: words whose first/last letter key is within 1.25 key widths of the swipe's ends, both paths resampled to 32 points, score = mean distance / key width + 0.08·ln(rank). `--selftest` on 2026-12-19: right word first 88.8%, in the 4 suggestions 99.4%, ~1-3.5 ms a swipe (synthetic swipes, not a person's).
- **Background testing:** `Swiper.exe --test <log> "<steps>"` (off-screen, not topmost, writes what it would type to the log, runs the steps and closes). Posted `WM_LBUTTONDOWN`/`WM_MOUSEMOVE` to the window did nothing in WPF, hence the steps. In scripted mode it must not `CaptureMouse`: a capture with no button down took the owner's real mouse moves (they swiped words into the test log).
- Word list: FrequencyWords en_50k (CC BY-SA 4.0, attributed in README), lowercase a-z only, top 30,000, embedded as `words.txt`.
