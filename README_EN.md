# MvSticky for Windows

[日本語 README](README.md)

<p align="center">
  <img src="docs/Title01.png" alt="MvSticky desktop notes overview" width="100%">
</p>

**MvSticky** is a Windows media-sticky-note application for placing text, images, video, audio and URLs directly on the desktop. It also includes a multi-monitor Note Map, thumbnail mode, multi/region selection, and Google Drive / PWA exchange features.

> Current source version: **v0.7.68**

### v0.7.61

- PC: Added Dark mode (this site) and Dark mode (default), with On/Off options, to the browser sticky’s top-right ☰ menu. New settings default to On; saved preferences are preserved. Use default setting clears a site override.
- Changes apply immediately to open browser notes and persist across restarts. Different sites and thumbnail captures no longer interfere with each other’s color scheme. Website support for dark color schemes is required.

### v0.7.60

- PC: MP4 playback from thumbnail mode now uses a borderless hover-style video-only preview with no transport controls. It opens near the cursor and stops/closes when the same sticky is clicked again or another window is activated.
- Reduced PC idle overhead: per-note reminder and browser-refresh timers now stay stopped when the note has no corresponding scheduled work.
- Moved reminder, browser-refresh, autosave and Sticky Saver DispatcherTimers to Background priority so normal input and rendering run first.
- The 1-second Sticky Saver idle watcher now runs only while Sticky Saver is enabled. UI, persistence format and PWA exchange remain compatible.

### v0.7.56
- Display device-saved PWA media quietly; show progress only for downloads and avoid remote thumbnail requests for hidden pages.
- Coalesce Drive refreshes, fetch note JSON with a concurrency limit of four, verify uploads in their destination folder, and retain uploaded source media on the device.
- Unify the add flow around review and Save to device, share audio/video file filters, and show selected filenames and a photo-library option.

### v0.7.55
- Cache unchanged text and formatting, and move autosave disk operations to a background worker while preserving shutdown saves and recovery.
- Prevent overlapping browser refresh checks. Preserve the PC/PWA exchange format.

### v0.7.54
- `Win + Ctrl + X / W` captures keep the note PNG at full resolution while limiting only the compatibility bitmap placed on the Windows clipboard to a 1920px long edge, reducing `Win + V` clipboard-history cost. The original PNG format is also kept on the clipboard.
- Warms the shared WebView2 environment before note creation and staggers first navigation of browser notes two at a time to reduce renderer/profile/page-load contention.
- Uses an existing browser thumbnail underneath WebView2 while it initializes, reducing the visible empty-frame period at startup.
- Caches saved browser-extension profile preparation once per run until extension settings change, avoiding repeated disk reads/checks for every browser note.

### v0.7.53
- Added global `Win + Ctrl + X` region capture: the image remains on the clipboard while a new image note is created.
- Added global `Win + Ctrl + W` window capture: the image remains on the clipboard while a new image note is created; detected browser URLs are retained as image links.

- Renamed the desktop action for region-selecting notes to “Select notes by region”.
- Added “New note from selected window”: hover/click a top-level window to capture it as an image note; supported browsers also attach the current tab URL when the address bar can be resolved.


- Keeps progressive startup expansion while automatically restoring saved WebView2 URL notes after note shells appear

### v0.7.43

- Expands startup note windows progressively at an input-friendly dispatcher priority
- Defers rich text, attachment cards and context menus, and removes duplicate attachment-card construction
- Creates WebView2 only when a URL card is clicked instead of creating every browser at startup

### v0.7.42

- Removed the startup backup-folder prompt and detached external/network-drive backup from normal note saves
- Made external backup an explicit tray-menu action that runs in the background without blocking the UI

## Highlights

- Text notes with per-note color, opacity, font, text size and text color
- Images / video / audio / documents / URL attachments
- WebView2 browser-frame notes
- Normal → 2× → Thumbnail display cycle and enlarged preview
- Multi-monitor **Note Map**
- Multi-selection with `Ctrl + click` or desktop **Region select**
- Group move, edge alignment, width/height matching and even distribution
- Create or add to a group tray from the multi-selection menu. Drag the tray title to move its notes together, or drag a note into its frame to add it.
- Note search, deleted-note history and position presets
- PC / PWA exchange through Google Drive appDataFolder
- Drag new **mobile notes** from the PWA inbox onto the PC desktop
- Japanese UI with automatic English fallback on non-Japanese Windows UI
- Dark management UI

## Requirements

- Windows 11 / Windows 10 (64-bit)
- .NET 8
- Publish target: `win-x64`
- Microsoft Edge WebView2 Runtime for embedded web features

Building from source requires the **.NET 8 SDK**.

## Build

PC build:

```powershell
.\build.ps1 -PCOnly
```

PC publish:

```powershell
.\build.ps1 -PCOnly -Publish
```

Official Cloud-enabled PC release publish:

```powershell
.\build.ps1 -PCOnly -Publish -OfficialRelease
```

`-OfficialRelease` requires `%APPDATA%\MvSticky\BuildConfiguration.json`. Never commit credentials. See `BuildConfiguration.example.json` for the expected shape.

### Output

Publish output is generated under:

```text
bin\x64\Release\net8.0-windows\win-x64\publish\
```

## Basic operations

| Action | Result |
| --- | --- |
| Left-click tray icon | Open Note Map |
| Double-click tray icon | Create a new note |
| Drag note title | Move note |
| Double-click note title | Normal → 2× → Thumbnail → Normal |
| `Ctrl + click` a note | Add/remove multi-selection |
| Plain-click an unselected note | Clear multi-selection |
| Triple-click desktop → Region select | Select notes inside a rectangle |
| `F5` in Note Map | Reacquire and refresh real desktop placement |

Selected notes use an orange outline and can be moved or arranged together (top/left/right/bottom alignment, width/height matching, even distribution).

With two or more notes selected, right-click and choose Group tray (new) or Group tray (add). Select notes with Ctrl+click and choose Remove from group to detach them, even when only one note is selected. Removing the last member also removes the frame; the notes are kept. Ctrl+click, double-click, or right-click a tray title to rename it. Hover over the title and use the wheel to adjust its font size (8–86), or Shift+wheel to cycle its text color. The name, size, and color are saved. Its context menu can remove the frame without deleting notes. Moving a note into the frame adds it; moving it out removes it.

## Thumbnail mode

Thumbnail mode reduces desktop footprint while preserving a visual snapshot of the note. Settings can enable/disable preview and adjust hover-preview scale. Clicking/hovering a thumbnail can show an enlarged preview.

Double-clicking a note in Note Map toggles Normal ↔ Thumbnail and synchronizes the real desktop note.

## Mobile notes / PWA

Open **Mobile notes** from the tray menu to review new notes created on the PWA/mobile side.

- All + device-category tabs
- Drag the entire card onto the desktop or Note Map to create a PC note
- Successfully placed notes are removed from the mobile-note list
- Right-click an unplaced card → **Delete from Drive** to remove its Drive data
- Placed notes inherit the device-category color

## Google Drive model

MvSticky treats **PC-local note data as the primary copy**. Google Drive `appDataFolder` is an exchange/published-snapshot layer used between the PC and PWA.

- Do not silently overwrite the PC original from Drive/PWA
- Import mobile notes to PC explicitly
- Do not include OAuth secrets in source packages
- Authentication state, queues and logs live in the user-data directory

## User data

Main location:

```text
%APPDATA%\MvSticky
```

Typical contents:

```text
notes.json
settings.json
CloudAuth\
Cloud\
Logs\
Playlists\
WebView2UserData\
ClipboardMedia\
MediaCopies\
BrowserThumbnails\
NoteCaptures\
```

User data is normally kept out of the application directory.

## Help

Tray menu → **Help** opens the packaged HTML documentation:

- `Help/MvStickyFeatures.ja.html` — Japanese feature overview
- `Help/MvStickyUsage.ja.html` — Japanese user guide
- `Help/MvStickyFeatures.en.html` — English feature overview
- `Help/MvStickyUsage.en.html` — English user guide

The application selects Japanese/English from the Windows UI language, and each Help page also provides a manual language switch.

## Repository layout

```text
app/                 Windows application
Assets/              icons / logo / splash
Help/                Japanese/English HTML Help
mobile-pwa/          Vue/Vite PWA
Tools / tools/       helper tools
BuildPC.ps1          PC build script
BuildPWA.ps1         PWA build script
build.ps1            compatibility wrapper
```

PC and PWA builds are separated. Their Cloud exchange model is shared, so preserve compatibility when changing Cloud models or schemas.

## Before publishing to GitHub

Do **not** commit:

- `%APPDATA%\MvSticky\BuildConfiguration.json`
- Google OAuth client secrets or tokens
- `bin/`, `obj/`, `node_modules/`
- personal `notes.json`, `settings.json`, CloudAuth data or logs
- large sample video/audio binaries

Keep large sample media outside the source ZIP/repository (for example, GitHub Releases) when possible.

## License

If the repository does not yet contain a license, choose the intended terms and add a `LICENSE` file before public distribution.

---

MvSticky v0.7.61

Repository: https://github.com/cyfomix-ui/MvSticky
