# Claims check: Gemini's drafts vs. Explorer2 1.5.0

Checked on 2026-12-14 against the code and the README. The rewritten drafts in this folder use only the "Correct" column.

| Claim in the drafts | Verdict | What's actually true (source) |
|---|---|---|
| Split mode toggles with **Ctrl+Shift+S** | Correct | Default hotkey, changeable in Preferences (`AppSettings.HotkeyModifiers/HotkeyKey`, README "Split mode") |
| Each pane has its own tabs, address bar and search box; drag and drop between panes | Correct | New in 1.5.0 (`AddressSearchRow`). Tabs can also be dragged between panes |
| Mark with **Space/Insert** "without losing your cursor" | Imprecise | Space/Insert mark the item and move down; the arrow keys then move a visible cursor **without dropping the marks**. Num * inverts. Works in normal mode too (`DualPaneExplorerForm.Commander.cs:428`) |
| **F5** copy / **F6** move to the other pane | Correct, with details | Split mode only. By default they ask for the destination first (Preferences → *Ask Before F5 Copy / F6 Move*). Windows' own copy engine: progress, conflicts, Ctrl+Z undo |
| F3 quick viewer for "PDF/Office/images/hex" | Mostly correct | Images, text (UTF-8/UTF-16/ANSI) and hex are built in. PDF and Office use **the Windows preview handlers installed on the PC**, so they need e.g. Office or a PDF previewer (`QuickViewerForm.ShowAuto`) |
| **F7** new folder, **F8** delete | Correct | F8 deletes to the Recycle Bin. F7/F8 also work in normal mode; F5/F6 don't |
| Open/Save dialog: Explorer2 "pops forward in your current folder" | Correct, opt-in since 1.5.1 | Ctrl+E in the dialog brings the Explorer2 window you used last, in its folder, with an OK/Cancel bar. Also works for Select-folder dialogs. Coming forward by itself is off by default (Preferences → *Open / Save Dialogs*) |
| "Detects the foreground dialog" | Correct | A WinEvent foreground hook watches for standard `#32770` file dialogs (`DialogPicker.cs`) |
| Path is passed "via the dialog's file-name box", no injection | Correct | It types the path into the file-name box and presses OK with window messages, as a user would (`FileDialogTarget.cs`). Nothing is injected. Apps running as administrator are left alone. Office's Backstage page isn't a Windows dialog (click Browse, or F12 / Ctrl+F12) |
| Nested Favorites with hover flyouts | Correct | Groups, groups inside groups, and links holding nested links; resting the mouse opens them to the side |
| Favorites "replace Quick Access" | Imprecise | They are shown **in place of** the Quick access pins in the navigation pane; Quick access itself is never changed, and a Preferences switch brings it back |
| Takes over **Win+E** and folder opens | Correct, opt-in | Preferences → *Replace Default File Explorer* (HKCU Folder/Directory open command + catching new File Explorer windows). Off by default. Win+Shift+E / Alt+Shift+E still open the native File Explorer |
| Tour runs in an isolated demo window on temp folders | Correct | Sample folders in `%TEMP%\Explorer2Tour`, a separate demo instance with its own settings and Favorites |
| Tour lets users "test features without touching their real files" | Wrong | The tour **plays itself** (drawn cursor, highlights, captions); the viewer watches, with Play/Pause/Next. It never touches real files, but it isn't a sandbox to try things in |
| Tour voice is offline Kokoro neural TTS | Correct | Pre-recorded with Kokoro (Apache 2.0) and shipped as MP3s; edited or translated lines fall back to a Windows voice |
| "See it in action in 60 seconds" | Wrong | Four chapters; the recorded voice alone is about 2.5 minutes, so the tour takes a few minutes |
| Custom themes | Correct | Ten color themes plus a theme editor with title-bar ornaments; the file list itself stays Windows light/dark |
| Optional bunny companion | Correct | Off by default (Preferences → Bunny Companion) |
| Free, MIT | Correct | `LICENSE` |
| Standalone .exe, no .NET install | Correct | `Explorer2-vX.Y.Z-win-x64-standalone.zip` |
| SmartScreen: More info → Run anyway | Correct | Not code-signed |
| "Windows 11" | Incomplete | Runs on Windows 10 version 2004 (build 19041) or later, x64; Windows 11 recommended |
| "Most third-party file managers re-implement the file list" | Opinion | A claim about other products; the drafts now state only what Explorer2 does |
| "15-second demo GIF" | Not made yet | Placeholder; record it before posting (see `docs/marketing/README.md`) |
| HN title | Too long | 87 characters; HN allows 80. The new one is 77 |

## Worth knowing before posting

- **F6 and keyboard-layout tools:** apps like LangOver register F6 system-wide. Explorer2 takes F6 first while a split window is active, so Move still works, but someone may ask.
- **Admin apps and Office:** the Open/Save handoff doesn't work for apps running as administrator, and Office shows its own Backstage page first. Say so if asked rather than overselling.
