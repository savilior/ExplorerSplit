# Show HN

## Title (77 characters; HN allows 80)

Show HN: Explorer2 – Split-pane Windows File Explorer on native shell views

## URL

https://github.com/savilior/ExplorerSplit

## First comment (post it right after submitting)

Hi HN. I built Explorer2 (.NET 8 WinForms, MIT) because I wanted the ergonomics of the old dual-pane file managers (two panes, Space/Insert marking, F5 copy and F6 move to the other pane) without giving up File Explorer's own file views.

Some technical details:

- Every tab hosts the real Windows shell view through IExplorerBrowser rather than a custom list, so context menus, thumbnails, preview handlers, drag and drop and Windows Search syntax (kind:, date:, size:) behave the same as in Explorer. Copy and move go through Windows' own file operations, so you get its progress dialog, conflict handling and Ctrl+Z undo.
- Open/Save dialog handoff without injection: a WinEvent foreground hook notices when another app brings up a standard file dialog (#32770). Press Ctrl+E in it (or opt in to having it happen by itself) and your last Explorer2 window comes forward with an OK/Cancel bar; on OK, Explorer2 types the path into the dialog's file-name box and sends the dialog its OK command, the same as a user would. Limits: apps running as administrator are left alone, and Office's Backstage page isn't a Windows dialog until you click Browse.
- The guided tour drives a separate demo instance with its own settings, on sample folders under %TEMP%. It draws its own cursor and sends no real input, so your mouse stays yours while it plays. The narration is pre-recorded offline with Kokoro (an open neural TTS model) and ships as small MP3s; edited or translated lines fall back to a Windows voice.
- "Replace default File Explorer" is opt-in: it sets the Folder/Directory open command under HKCU and catches new File Explorer windows, so Win+E opens Explorer2. Win+Shift+E still opens the native one.

Beyond the two panes, I wanted it to be pleasant to live in:
- Favorites replace the pinned folders: nested groups that open to the side on hover, and Ctrl/Alt-dropping files on a favorite copies or moves them into its folder.
- Themes carry an ornament drawn in GDI+ behind the tabs: a vine, a Greek-key frieze, a flowering branch with a bird, or stars. A theme editor shares themes as one line of text.
- An optional bunny lives on the address bar. It runs a small behavior loop with more in it than it first shows. Finding everything it does is up to you; I'm curious who finds them all. It's not useful at all, and it was the most fun part to make.

Release zips (one standalone exe with .NET included) are on the GitHub releases page. It isn't code-signed yet, so SmartScreen will warn on first run. And a fair warning: I built it for myself first, so until today I've been the only one eating my own dog food (or should I say bunny pellets). It's my daily driver, but it hasn't met many other machines yet. Happy to answer questions about hosting the shell views, or to hear what's missing.
