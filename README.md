# Explorer2

A Windows 11 File Explorer replacement with **tabs, a side-by-side split view and two-pane file manager keyboard control** — built on the native Windows shell, so file lists, context menus, thumbnails, drag & drop, previews and sharing all behave exactly like File Explorer.

![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011-blue) ![.NET](https://img.shields.io/badge/.NET-8.0-purple) ![License](https://img.shields.io/badge/license-MIT-green) [![Latest release](https://img.shields.io/github/v/release/savilior/ExplorerSplit)](https://github.com/savilior/ExplorerSplit/releases/latest)

<!-- DEMO GIF PLACEHOLDER: record docs/demo.gif (about 15 s, under 10 MB: split mode, mark three files with
     Space, F5 copy to the other pane, rest the mouse on a Favorites group), then remove the comment markers
     around the next line.
![Explorer2 in split mode: marking files, F5 copy to the other pane, a Favorites flyout](docs/demo.gif)
-->

**[⬇ Download Explorer2 1.5.0](https://github.com/savilior/ExplorerSplit/releases/download/v1.5.0/Explorer2-v1.5.0-win-x64-standalone.zip)** (76 MB): one `Explorer2.exe` with .NET included, for Windows 10 (2004 or later) and 11, x64. Extract it to a permanent folder and run it. Other downloads and older versions are on the [Releases page](https://github.com/savilior/ExplorerSplit/releases/latest).

> **SmartScreen:** Explorer2 isn't code-signed yet, so the first run may show *"Windows protected your PC"*. Click **More info → Run anyway**. The source is all here, and each release lists the SHA-256 of its zips.
>
> **Fair warning:** I built Explorer2 for myself first, so up to now I've been the only one eating my own dog food (or should I say bunny pellets). It's my daily file manager, but it hasn't met many other PCs yet. If something breaks, please [open an issue](https://github.com/savilior/ExplorerSplit/issues).

## Why Explorer2

Explorer2 looks and works like the Windows File Explorer you already know: the same file views, menus, search and shortcuts, plus a few enhancements.

The main difference is **Split mode**: two file panes side by side in one window. Copying or moving files between two folders no longer means opening a second File Explorer window and arranging the two windows next to each other. Open both folders in one window and drag files across, or press **F5** to copy and **F6** to move to the other pane.

Split mode and its keyboard control are inspired by the dual-pane file managers of the 1980s.

## Features

- **Native file views** — each tab hosts the real Windows shell view, not a re-implementation.
- **Tabs** in the title bar, Windows 11 style; drag tabs between panes.
- **Split mode** — two panes side by side, each with its own tabs (toggle with **Ctrl+Shift+S** or the **Split** button).
- **Two-pane file manager marking in both modes**: Space/Insert to mark, Num * to invert, and the arrow keys move a visible cursor without dropping the marks.
- **Two-pane file manager function keys in split mode**: F3 viewer, F4 edit, F5 copy, F6 move, F7 new folder, F8 delete, with a function-key bar in the status bar (F3, F4, F7 and F8 also in normal mode).
- **Favorites in the navigation pane** (instead of the Quick access pins): folders and files you pin, in groups (also groups inside groups). Rest the mouse on a group and its contents open to the side; click to open in the active pane, or click the small icon at the right of a folder to open it in a new tab. Drag to add and reorder. See [Favorites](#favorites).
- **Recent folders**: the arrow at the right end of the address bar lists the folders you opened lately (newest first, kept between sessions, with **Clear history**).
- **Taskbar right-click**: like File Explorer's pinned folders, right-clicking Explorer2 on the taskbar lists your Favorites (each top-level group under its own heading) and recent folders; each opens in a new window.
- **A clear cursor in the file list**: after keyboard use, the current item gets a bold outline (black, or white in dark mode), easy to see even on a multiple selection.
- **Reorder Quick access in the navigation pane** (with Favorites turned off): drag a pinned folder to the top or bottom edge of another pinned folder; a line shows where it will go. The pane shows the new order at once and Windows' pin list is updated in the background (a few seconds for a long move). Changes made in File Explorer or other apps appear in open Explorer2 windows right away.
- **F3 quick viewer** — native previews for PDF and Office files, images, text (UTF-8 / UTF-16 / ANSI) and hex.
- **Preview pane** using the registered Windows preview handlers (PDF, Word, Excel, PowerPoint, mail, …).
- **Native Share sheet**, Sort / Group by / View menus, breadcrumb address bar.
- **See more (…) menu for the pane** — Undo / Redo, Pin to Quick access, Compress to ZIP file, Add to favorites, Copy path, selection commands and Properties; in split mode also Sync other pane to this folder. Each split pane has its own.
- **Gear menu for the window** (title bar, left of Minimize) — Connect to a media server, Add a network location, Map / Disconnect network drive, **Global Options** (File Explorer Options), Explorer2's **Preferences**, Take the tour and Open in Terminal.
- **Native search in the active pane** — the same query engine as File Explorer (names, properties, `kind:`, `date:`, `size:` ...), updated as you type, with the **Search options** menu (Current folder / All subfolders, Date modified, Kind, Size, Other properties, Advanced options) and **Close search**. Advanced options are File Explorer's own settings; File contents applies at once, System files and Zipped folders after Explorer2 restarts.
- **Open/Save dialogs from Explorer2** — press **Ctrl+E** in an app's Windows Open, Save or Select-folder dialog and your Explorer2 window comes forward, still in its folder; pick there and **OK** hands the folder (or the file to open) to the dialog. It can also come forward by itself (off by default). See [Open and Save dialogs](#open-and-save-dialogs).
- **Optional default-Explorer replacement** — open folders and **Win+E** in Explorer2.
- **Follows File Explorer's Folder Options** — new windows and tabs open to the *Open File Explorer to* location (Home, This PC or Downloads); hidden files, extensions, check boxes and the other view options come from the native views.
- **Explorer2 button on File Explorer's title bar** — click the Explorer2 icon on a native File Explorer window to open that folder in Explorer2's split view.
- **Tray app** — runs in the background, opens new windows instantly, optional start with Windows.
- Light and dark mode follow the Windows theme, or pick one in **...** → **Preferences** (**Theme**); it applies at once.
- **Guided tour** — **...** → **Take the tour** shows the main features in a demo window, with a voice and captions. See [Guided tour](#guided-tour).

## Requirements

- Windows 10 (version 2004 / build 19041) or later, x64 — Windows 11 recommended.
- The **standalone** download needs nothing else. The smaller download and building from source need .NET 8 (see below).

## Installation

### Download (recommended)

1. Go to the [latest release](https://github.com/savilior/ExplorerSplit/releases/latest) and download one of:
   - **`Explorer2-vX.Y.Z-win-x64-standalone.zip`** — a single `Explorer2.exe` with .NET included. Nothing else to install.
   - **`Explorer2-vX.Y.Z-win-x64-requires-dotnet8.zip`** — much smaller, but needs the [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) installed.
2. Extract it to a **permanent** folder, for example `%LOCALAPPDATA%\Programs\Explorer2`. Windows remembers this location for *Run at Windows Startup* and *Replace Default File Explorer*, so don't run it from the Downloads folder or a temporary location.
3. Run `Explorer2.exe`. An Explorer2 window opens and an icon appears in the notification area (system tray).

   The app isn't code-signed yet, so Windows SmartScreen may show *"Windows protected your PC"* the first time. Click **More info → Run anyway**.
4. Optional — in an Explorer2 window, open the **gear → Preferences** and turn on **Run at Windows Startup** and/or **Replace Default File Explorer** (opens folders and **Win+E** in Explorer2; **Win+Shift+E** or **Alt+Shift+E** still opens the native File Explorer). Using Explorer2 for other apps' Save As / Open dialogs is a separate option, see [Open and Save dialogs](#open-and-save-dialogs).

### Build from source

1. **Install the .NET 8 SDK** from <https://dotnet.microsoft.com/download/dotnet/8.0> (choose *SDK x64*), or with winget:

   ```powershell
   winget install Microsoft.DotNet.SDK.8
   ```

2. **Get the source:**

   ```powershell
   git clone https://github.com/savilior/ExplorerSplit.git
   cd ExplorerSplit
   ```

   (or use **Code → Download ZIP** on GitHub and extract it).

3. **Build** into a permanent folder — Windows remembers this path for *Run at Windows Startup* and *Replace Default File Explorer*, so don't use a temporary location:

   ```powershell
   dotnet publish Explorer2.csproj -c Release -r win-x64 --self-contained false -o "$env:LOCALAPPDATA\Programs\Explorer2"
   ```

4. **Run it:**

   ```powershell
   & "$env:LOCALAPPDATA\Programs\Explorer2\Explorer2.exe"
   ```

   An Explorer2 window opens and an icon appears in the notification area (system tray). Pin `Explorer2.exe` to Start or the taskbar if you like.

5. **Optional** — in an Explorer2 window, open the **gear → Preferences** and turn on:
   - **Run at Windows Startup** to keep Explorer2 ready in the background.
   - **Replace Default File Explorer** to open folders and **Win+E** in Explorer2 (**Win+Shift+E** or **Alt+Shift+E** still opens the native File Explorer).

### Updating

Exit Explorer2 (tray icon → **Exit**). If you use the download, replace the files in your install folder with the new release. If you build from source, run in the source folder:

```powershell
git pull
dotnet publish Explorer2.csproj -c Release -r win-x64 --self-contained false -o "$env:LOCALAPPDATA\Programs\Explorer2"
```

### Uninstalling

1. In an Explorer2 window, open the **gear → Preferences** and turn **off** *Replace Default File Explorer* and *Run at Windows Startup* (this restores Windows' own settings).
2. Click **Exit**.
3. Delete the install folder (`%LOCALAPPDATA%\Programs\Explorer2`) and the settings folder (`%APPDATA%\Explorer2`).

## Help

### Guided tour

The tour starts by itself the first time Explorer2 runs for a new user (only once). Later, **...** → **Take the tour** (or the tray menu → **Take the Tour**) opens it again. It opens a demo window that shows the main features in four chapters: faster selection, your work environment, Favorites and the two panes. The tour works the app by itself, points at each thing with a drawn cursor and a highlight, and reads each step aloud with captions.

It runs on sample folders in `%TEMP%\Explorer2Tour`, as a separate demo Explorer2 with its own settings and Favorites, so your files, settings and Favorites are never touched. It sends no real keys or mouse clicks, so your mouse stays yours while it plays.

| Control | What it does |
|---|---|
| Bar at the bottom right | **Back** (restart the chapter, or the one before), **Play / Pause**, **Next chapter**, **Captions** on/off, **Voice** on/off, **Close** |
| **Esc** | Ends the tour |
| Another program in front | The tour pauses and hides its drawings; it goes on when you come back |

The English voice is recorded with [Kokoro](https://github.com/hexgrad/kokoro) (Apache 2.0), an offline neural voice, and ships as small MP3 files in `Tour\voice\en-US`. A line with no recording of its current text, such as a translated or edited one, is read by a Windows voice (installed under **Settings → Time & language → Speech**). After editing lines, run `tools\render-tour-voice.py` to record them again (setup steps are at the top of the script). The tour's texts are in `Tour\tour.en.json` next to `Explorer2.exe`. To translate them, copy it to `tour.<language>.json` (for example `tour.de.json`) and translate the texts. The tour picks the file for the Windows display language and the voice for that language. Running `Explorer2.exe --take-tour` starts the tour from a shortcut or the command line.

### Windows and tabs

| Action | How |
|---|---|
| New window | Tray icon → **New Explorer2 Window**, or double-click the tray icon |
| New tab | **Ctrl+T**, or the **+** after the tabs |
| Close tab | **Ctrl+W**, the tab's **×**, or middle-click the tab |
| Next / previous tab | **Ctrl+Tab** / **Ctrl+Shift+Tab** |
| Move a tab to the other pane | Drag it across in the title bar, or right-click it → **Move tab to right/left pane** |
| Tab menu | Right-click a tab: **New tab**, **Duplicate tab**, **Close tab**, **Close other tabs**, **Close tabs to the right** |
| Window menu / About | Click the Explorer2 icon at the top-left, right-click empty title-bar space, or **Alt+Space** |
| Snap layouts | Rest the mouse on the Maximize button (or **Win+Z**) |

Closing the last tab of one pane in split mode closes that pane (the other pane's tabs stay); closing the last tab in normal mode closes the window.

### Navigation

| Action | Keys |
|---|---|
| Back / Forward | **Alt+Left** / **Alt+Right** |
| Up one folder | **Backspace** or **Alt+Up** |
| Edit the address | **Ctrl+L**, **Alt+D** (and **F4** in normal mode) |
| Address bar menu | Right-click the address bar: **Copy address as text**, **Edit address**, **Delete history** (on a folder name also **Open in new tab**) |
| Clear the selection | **Esc** in the file list |
| Search the current folder (Windows search, results in the same tab, updates as you type) | **Ctrl+F** (and **F3** in normal mode); **Esc**, the **X** or **Close search** ends it |
| Refresh | **F5** in normal mode |
| Rename | **F2** |
| New folder | **Ctrl+Shift+N** |
| Properties | **Alt+Enter** |
| Move between the navigation pane and the files (normal mode) | **Tab** / **Shift+Tab** |
| Go to the navigation pane | **Ctrl+Shift+E**; **Tab** returns to the files |

A new window starts with the keyboard in the file list.

### Favorites

The top of the navigation pane shows fixed rows: **Home**, **Gallery**, the **Recycle Bin** (drop files on it to delete them, right-click → **Empty Recycle Bin**), **Desktop**, **Downloads** and **My Documents** (it opens as My Documents, not under your user folder). They stay in place when the Favorites under them scroll. Drag them to change their order; turn each on or off with **Navigation Pane Top Section...** in **...** → **Preferences**. Under a divider come your **Favorites**, in place of File Explorer's Quick access pins. The first time it starts with a copy of your Quick access pins; after that it is Explorer2's own list (Quick access itself is never changed). It is saved in `%APPDATA%\Explorer2\favorites.json` and shared by all Explorer2 windows.

Favorites are links: adding, moving or removing them never touches the folders and files themselves. A link to a folder can hold nested links. Below the Favorites, the folder tree lists the sources (OneDrive, This PC, Network), folded.

| To | Do |
|---|---|
| Open a favorite in the active pane | Click it (a file opens with its app) |
| Open a folder in a new tab | Click the icon at the right of the row (it shows when the mouse is on the row), middle-click, or **Ctrl+Enter** |
| Open a folder in the other pane (split mode) | Right-click → **Open in other pane** |
| See a group's contents, or a link's nested links | Rest the mouse on it: they open to the side and close when the mouse leaves (each level opens right below its row, indented, like a tree). Click its arrow to open it in place instead (a group also opens on a click) |
| Add folders or files | Drag them from anywhere onto the list (a line shows where they go), or right-click them in the files or the folder tree → **Pin to Favorites** |
| Nest links in a group or a folder link | Drop onto the middle of it. Hold the drag over one that already has entries and its flyout opens, to drop at an exact place there (or in a deeper flyout) |
| Copy or move files into a favorite's folder | Drag them onto the middle of the folder's row holding **Ctrl** (copy) or **Alt** (move); the files go into the folder it points to. Also on Desktop, Downloads and My Documents at the top |
| Reorder, or move into / out of a group or link | Drag the favorite (also into and out of the side flyouts) |
| Make a group | Right-click → **New group** (or **New group inside** on a group) |
| Rename / remove | Right-click → **Rename** (**F2**) / **Unpin from Favorites** (**Del**). Removing a favorite never touches the folder or file itself |
| Use the keyboard | **Ctrl+Shift+E**, then the arrow keys (a folder opens as you move onto it), **Right** / **Left** open and close a group or a link's nested links, **Enter** opens. **Down** at the end continues into the folder tree |

A favorite whose folder or file can't be found (moved, deleted, drive not connected) is shown dimmed; clicking it offers to remove it. To go back to the native Quick access pins, turn off **Favorites in Navigation Pane** in **...** → **Preferences**.

### Split mode

Toggle with **Ctrl+Shift+S** (changeable in **...** → **Preferences**) or the **Split** button. **Tab** switches between the left and right pane; **Ctrl+Shift+E** goes to the navigation pane and **Tab** comes back to the active pane.

Each pane has its own address bar (breadcrumbs) and search box, and under them a strip with **New** | **Back**, **Forward**, **Up**, **Refresh** | **Cut**, **Copy**, **Paste**, **Rename**, **Share**, **Delete** | **Sort**, **View** | **See more** (…) for that pane (a click also makes it the active pane), so you can copy in one pane and paste in the other. In a narrow pane, Sort, View and New show just their icons. While a pane shows search results, **Search options** and **Close search** appear at the end of its strip. The window's own address row and command bar are hidden in split mode (**Split** and **Preview** are always in the title bar, next to the gear); **Ctrl+L**, **Alt+D** and **Ctrl+F** go to the active pane's address bar or search box.

| Key | Action |
|---|---|
| **Space** / **Insert** | Mark / unmark the item under the cursor and move down |
| **Up** / **Down** / **PgUp** / **PgDn** / **Home** / **End** | While items are marked, move the cursor and keep the marks |
| **Num \*** | Invert the selection |
| **F3** | View the file in the quick viewer (a folder is entered) |
| **Shift+F3** | Open with the default app |
| **F4** | Edit (the file's *Edit* command, or Notepad) |
| **F5** | Copy the selection to the other pane's folder (asks for the destination first; tick **Don't ask again** to skip that) |
| **F6** | Move the selection to the other pane's folder (asks for the destination first; tick **Don't ask again** to skip that) |
| **Shift+F6** | Rename |
| **F7** | New folder (asks for the name) |
| **F8** | Delete to the Recycle Bin |

The function keys are also buttons in the status bar. In normal mode the bar keeps **F3 View**, **F4 Edit**, **F7 New Folder** and **F8 Delete**. The **F7** and **F8** keys work there too, while **F3** and **F4** keep File Explorer's own meaning (search, address bar). Copy and move use Windows' own progress, conflict and undo (**Ctrl+Z**) handling. When you enter a folder, the cursor starts on its first item.

The marking keys (**Space**, **Insert**, **Num \*** and the cursor keys while items are marked) also work in normal mode. A plain click starts a new selection, so the next **Space** marks the clicked item.

> **Note:** some tools (for example keyboard-layout switchers such as LangOver) register **F6** system-wide. While an Explorer2 window in split mode is active, Explorer2 takes F6 first so *Move* still works; everywhere else F6 keeps its usual behaviour.

### Quick viewer (F3)

| Key | Action |
|---|---|
| **N** / **P** (or **Ctrl+PgDn** / **Ctrl+PgUp**) | Next / previous file in the folder |
| **1** / **3** / **4** | Text / Hex / Automatic view |
| **W** | Word wrap |
| **Enter** or **Shift+F3** | Open with the default app |
| **Esc** or **F3** | Close |

The automatic view uses the Windows previewer for PDF and Office files, shows images and text directly, and switches to hex for binary files. If you click inside a PDF/Office preview, the previewer takes the keyboard; click the viewer's status line to use the viewer keys again.

### Open and Save dialogs

Press **Ctrl+E** in any app's Windows **Open**, **Save As** or **Select folder** dialog, and the Explorer2 window you used last comes forward with a bar under its title bar, for example *Choose a folder to save to — Notepad*, with **OK** and **Cancel**. It stays in its folder, so if you were already in the right place you just press **OK**. Explorer2 has to be running (a window or the tray icon).

To have Explorer2 come forward by itself for every such dialog, turn on **...** → **Preferences** → **Open / Save Dialogs** → **Use Explorer2 for Open/Save Dialogs** (off by default).

| In Explorer2 | What the dialog gets |
|---|---|
| **OK** in a Save dialog | The folder you're in (or the selected folder); the file name you typed stays. With a file selected, its folder and its name, as a click on it in the dialog does |
| **OK** in an Open dialog, nothing selected | The folder you're in (or the selected folder), so you pick the file in the dialog |
| **OK** or **double-click** / **Enter** on a file, Open dialog | The file itself: the app opens it |
| **OK** in a Select-folder dialog | The folder you're in, or the selected folder |
| **Cancel** or **Esc** | Nothing: back to the dialog as it was |

"Selected" means an item you clicked or chose with the keys after opening the folder. The item Explorer2 highlights by itself when a folder opens (the first item, or the folder you came from after **Up** / **Back**) doesn't count, so **OK** right after opening a folder always gives that folder.

Then the dialog comes back to the front. **Dialog's folder** in the bar opens the folder the dialog is showing. Closing the dialog yourself ends picking.

- With the automatic mode on, **Always use the normal dialog for *App*** in the bar puts that app on a list; its dialogs then stay as they are (Ctrl+E still works). **...** → **Preferences** → **Open / Save Dialogs** has the on/off switch and the list (click an app to take it off).
- If Windows keeps the keyboard in the app that opened the dialog (it can, right after you typed in that app), Explorer2 is still shown on top: click in it once to start.
- Apps running as administrator are left alone: Windows doesn't let a normal app control their windows.
- Microsoft Office (Word, Excel, PowerPoint) first shows its own **Open** / **Save As** page with recent places. That page isn't a Windows dialog, so Explorer2 doesn't come forward until you click **Browse**. To skip the page: **F12** (Save As) or **Ctrl+F12** (Open) go straight to the Windows dialog, or in the app tick **File** → **Options** → **Save** → **Don't show the Backstage when opening or saving files with keyboard shortcuts** so Ctrl+O / Ctrl+S do too.

Explorer2 only watches which window is in front and then types the path into the dialog's file-name box and presses its button, as you would. Nothing is injected into other apps.

### Preview pane

Click **Preview** in the title bar, next to the gear. It uses the same preview handlers as File Explorer. Office does not preview files downloaded from the internet until they are unblocked (file **Properties → Unblock**).

### Preferences

Every window has the settings under **...** → **Preferences**.

| Item | What it does |
|---|---|
| **Replace Default File Explorer** | Opens folders and **Win+E** in Explorer2. **Win+Shift+E** or **Alt+Shift+E** opens the native File Explorer, which stays open. It doesn't change **Save As / Open** dialogs in other apps (Word, browsers, ...): they run inside those apps. **Open / Save Dialogs** below controls whether Explorer2 comes forward for them by itself |
| **Open / Save Dialogs** | **Use Explorer2 for Open/Save Dialogs** (off by default): Explorer2 comes forward by itself for other apps' file dialogs. Off, **Ctrl+E** in a dialog brings it. Below it, the apps that always keep the normal dialog (click one to remove it). See [Open and Save dialogs](#open-and-save-dialogs) |
| **Start in Split Mode by Default** | New windows open with two panes |
| **Always Use Details View & Group: None** | Forces Details view without grouping in every folder |
| **Enable Title Bar Toggle Button** | Shows a split button on native File Explorer windows |
| **Favorites in Navigation Pane** | On (default): the navigation pane shows Explorer2's [Favorites](#favorites). Off: File Explorer's Quick access pins. Open windows reopen in place to show it |
| **Navigation Pane Top Section...** | Turns each top row (Home, Gallery, Recycle Bin, Desktop, Downloads, My Documents) on or off. Open windows update at once; drag the rows in the pane to reorder them |
| **Ask Before F5 Copy / F6 Move** | On (default): F5/F6 ask for the destination. Off (also set by **Don't ask again** in that dialog): they copy/move straight to the other pane. Windows still asks before overwriting, and Ctrl+Z undoes |
| **Hotkey** | Changes the split-mode hotkey (default **Ctrl+Shift+S**) |
| **Default Right-Pane Path** | What the right pane opens: same folder as the left, Home, or a custom folder |
| **Theme** | **Use Windows Setting** (default), **Light** or **Dark**. Applies at once: open windows reopen in place with the same tabs and folders. Optional color themes: **Pastel Pink**, **Pastel Pistachio**, **Pastel Banana**, **Pastel Lavender**, **Pastel Mix** (pink, banana and mint bands), **Slick**, **Space**, **80's**, **Green Screen** and **Sepia** color Explorer2's title bar, tabs, address and command bars, pane strips, status bar and menus; the file list and navigation tree stay Windows' light or dark. **Customize...** opens the theme editor: start from any theme, pick six colors (title bar and tabs, address row and status bar, command bar, boxes, text, accent), a light or dark file list and a **title bar ornament** (a pattern behind the tabs: **None**, **Leaves** (an engraved vine), **Greek Key** (a meander frieze), **Floral** (a painted flowering branch with a bird) or **Stars**), watch a drawn window change as you pick, then **Apply** or **Save** under a name. Some built-in themes come with one: Space has Stars, Pastel Pistachio Leaves, Sepia Greek Key, Pastel Pink Floral. Saving under a built-in theme's name changes that theme (**Reset colors** brings the original back). **Copy code** / **Paste code** share a theme, ornament included, as one line of text |
| **Bunny Companion** | Off by default. A painted bunny lives on top of the address bar and goes about its own business. It notices you, too. Finding out everything it does is up to you. Curious who finds them all. Clicks away from it work as usual. Its pictures are in the `Bunny` folder (see `docs/bunny-art.md`) |
| **Run at Windows Startup** | Starts Explorer2 in the background when you sign in |

Settings are stored in `%APPDATA%\Explorer2\settings.json`.

### Tray menu

The tray icon is a helper: double-click it for a new window, or right-click it for these.

| Item | What it does |
|---|---|
| **New Explorer2 Window** | Opens a new window |
| **Take the Tour** | Plays the [guided tour](#guided-tour) in a demo window |
| **Close All Windows** / **Exit** | Close every window / quit Explorer2 |

## Building for development

```powershell
dotnet build Explorer2.sln -c Release
```

The executable is written to `bin\Release\net8.0-windows\Explorer2.exe`.

To try a build while your installed Explorer2 keeps running, start it with `--standalone` (optionally followed by a folder). It opens one window with no tray icon and does not hand the folder to the running Explorer2.

## License

Explorer2 is released under the [MIT License](LICENSE).

## About

Made by Savvy — <https://itailiors.github.io/portfolio-hub/>
