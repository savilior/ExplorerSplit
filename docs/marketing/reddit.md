# Reddit post

For r/Windows11, r/software and similar. Check each subreddit's self-promotion rules and flair first (`where-to-post.md`), and post to one subreddit at a time, a few days apart.

**Attach:** a short video or a 4-image gallery (see the shot list in `README.md`): split mode with F5, a Favorites flyout, a theme with its ornament, and the bunny being patted.

## Title

I made a two-pane File Explorer for Windows, with nested Favorites, custom themes with drawn ornaments, and a bunny that lives on the address bar

## Body

I wanted File Explorer with two folders side by side in one window, so copying files doesn't mean juggling two windows. While building it, I also wanted it to be nice to spend a day in. So Explorer2 is a serious file manager that doesn't take itself too seriously.

It hosts the real Windows shell view in every tab, so the file list, right-click menus, thumbnails, previews and search are Explorer's own. Here's what it adds.

**Two panes, one window.** Ctrl+Shift+S splits the window, and each pane gets its own tabs, address bar and search box. Drag files or whole tabs across. Mark files with Space, then F5 copies and F6 moves them to the other pane through Windows' own copy dialog, with undo. F3 is a quick viewer, F7 makes a new folder, F8 deletes to the Recycle Bin.

**Workflows that save steps.**
- Press Ctrl+E in another app's Open or Save dialog and your Explorer2 window comes forward in the folder you're already in. Press OK and the dialog gets it. There's a setting to make it come forward by itself.
- A recent-folders list sits on the address bar, and a right-click on the taskbar icon lists your Favorites.
- "Sync other pane" sends the other pane to the folder you're in.
- Optionally, folders and Win+E open in Explorer2.

**Favorites instead of pinned folders.**
- Make groups, and groups inside groups. Rest the mouse on one and it opens to the side.
- Drag anything onto the list to add it.
- Hold Ctrl or Alt while dropping files on a favorite folder to copy or move them into it.
- Favorites are just links: removing one never touches the folder.

**Themes with ornaments.** Ten color themes, from pastels to Space, 80's and Green Screen. Some come with a drawn ornament behind the tabs: a star field, a leafy vine, a Greek-key frieze, or a flowering branch with a little bird. The theme editor lets you pick your own colors and ornament and watch a preview change as you go. You can share a theme as one line of text.

**And a bunny.** It's optional (Preferences → Bunny Companion) and lives on top of the address bar. It goes about its own business, and it notices you. Finding out everything it does is up to you. I'm curious who finds them all.

It's free and open source (MIT). The download is a single exe with .NET included, for Windows 10 (2004 or later) and Windows 11. A built-in guided tour shows everything in a few minutes, in a demo window that doesn't touch your files.

Download: https://github.com/savilior/ExplorerSplit/releases/latest

It isn't code-signed yet, so SmartScreen will say "Windows protected your PC" the first time. Click More info, then Run anyway.

A fair warning: I built it for myself first, so until today I've been the only one eating my own dog food (or should I say bunny pellets). It's my daily file manager, but it hasn't met many other PCs yet. Expect a rough edge or two, and please tell me what breaks.

I'd love to hear what you'd want in it, and theme codes are very welcome.
