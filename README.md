# Swiper

An on-screen keyboard for the Windows desktop that you can **swipe** like the keyboard on a phone.

- **Click a key** and it types into whatever window you were typing in. The keyboard never takes the focus away from that window.
- **Swipe a word:** hold the mouse button down on the first letter, slide across the letters of the word, and let go. Swiper works out the word and types it, followed by a space. If you'd just typed a letter (say "i"), it puts a space before the word too, so you get "i remember", not "iremember".
- **Mouseless mode** (the **⤳** button on the top bar): no holding the button down. Click the first letter, glide across the word, click the last letter. Clicking a letter twice without moving types just that letter; other keys type with one click. Moving off the keys drops a half-done swipe.
- **Not the word you meant?** The bar along the top shows up to four guesses. Click another one and it replaces the word that was typed.
- **Backspace** right after a swipe deletes the whole word, whether you click Swiper's key or press the one on your real keyboard. A comma or full stop right after a swipe goes where you'd expect ("word," not "word ,").
- **Shift, Ctrl, Alt and Win** stay pressed for the next key (click them again to let go). Shift before a swipe capitalises the word. Caps makes letters and swiped words capitals until you click it again.
- Drag **⠿ Swiper** at the top left to move the keyboard, drag **⤡** to resize it, and click **✕** to close it.

## Download

Get `Swiper.exe` from the [Releases page](https://github.com/DontGoToCollege/Swiper/releases) and run it. Nothing needs installing.

## Building it yourself

You need the .NET 8 SDK (or later). Run `.\publish.ps1`, which builds `Swiper.exe` (a single file that doesn't need .NET installed).

- `Swiper.exe --selftest [file]` swipes 500 common words along simulated paths and writes how often the right word came first, and how often it was among the four suggestions.
- `Swiper.exe --test <file> ["steps"]` opens the keyboard off-screen and writes what it would type to the file instead of typing it. The steps (separated by `;`) click keys or swipe through points given as `column,row` in key widths, for example `"7.25,2 4,1 10.25,2 10,1"` swipes "hello".

## Word list

The English word list (`src/Swiper/words.txt`, the 30,000 most common words) comes from [FrequencyWords](https://github.com/hermitdave/FrequencyWords) by Hermit Dave, made from OpenSubtitles. It is licensed under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/); only lowercase a–z words were kept.

## License

MIT: free for anyone to use, change and share. See [LICENSE](LICENSE).
