# Reddit post

For r/Windows11, r/software, r/productivity and similar. Check each subreddit's self-promotion rules and flair first (`where-to-post.md`), and post to one subreddit at a time, a few days apart. Don't cross-post the same text everywhere on the same day.

**Attach:** a 15-second GIF or short video. Split mode on, mark three files with Space, press F5 and confirm the copy to the other pane, then rest the mouse on a Favorites group so its flyout opens.

## Title

I wanted Windows File Explorer with two panes side by side and Total Commander-style keys, without giving up the native file views, so I built Explorer2 (free, open source)

## Body

Copying files between two folders in File Explorer usually means two windows arranged side by side. I wanted one window with two panes, but I didn't want to give up Explorer's own file list, context menus, thumbnails and search. So Explorer2 hosts the real Windows shell view in every tab and adds things around it.

What it adds:

- **Split mode (Ctrl+Shift+S):** two panes side by side, each with its own tabs, address bar and search box. Drag files or whole tabs between them.
- **Dual-pane keys:** Space or Insert marks a file, and the arrow keys move the cursor without dropping the marks. In split mode, F5 copies and F6 moves the selection to the other pane, using Windows' own copy dialog (conflicts and Ctrl+Z undo included). F3 opens a quick viewer for images, text, hex, and PDF/Office files through the Windows previewers. F7 makes a new folder, F8 deletes to the Recycle Bin.
- **Open/Save dialogs:** when an app shows a Windows Open or Save dialog, your last Explorer2 window comes forward in the folder you were in. Press OK and the dialog gets that folder, or the file you picked. It types the path into the dialog's file-name box like you would; nothing is injected into the other app.
- **Favorites instead of Quick access pins:** groups, and groups inside groups, that open to the side when you rest the mouse on them. Ctrl-drop or Alt-drop files onto a favorite folder to copy or move them into it.
- **Optional:** open folders and Win+E in Explorer2 (Win+Shift+E still opens the regular Explorer), color themes with a theme editor, and a built-in guided tour with a voice that plays in a separate demo window, so your files aren't touched.

And for no practical reason there's an optional bunny that lives on the address bar. It hops around, naps, dives into the search box, and lies down if you pat its head.

It's free and MIT-licensed. The standalone download is a single exe with .NET included; it runs on Windows 10 (2004 or later) and Windows 11, x64.

Download: https://github.com/savilior/ExplorerSplit/releases/latest
Source: https://github.com/savilior/ExplorerSplit

It isn't code-signed yet, so SmartScreen will say "Windows protected your PC" the first time. Click More info, then Run anyway.

I'd love feedback, especially on what's missing for your daily file work.
