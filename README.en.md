# MvSticky

[日本語](README.md) | **English**

**MvSticky** is a tray-resident media sticky note app for Windows 11. In addition to regular text notes, it can place images, videos, audio files, PDFs, Markdown files, and inline WebView2 browser panels directly on desktop sticky notes.

> Current version: **v0.2.82**

## Features

- Tray-resident sticky note app for Windows
- Text notes with title and body
- Per-note color, opacity, font, text color, and font size
- Attach images, video, audio, PDFs, Markdown, and regular files
- Drag-and-drop from Explorer and clipboard paste
- Inline WebView2 browser inside notes
- Browser favorites, Home, Refresh, Back/Forward, and Set displayed URL
- URL thumbnails and recapture using the current frame size
- Browser auto-refresh, timer display, and loop display
- Per-media width, height, internal zoom, and pan position
- Editable split between the text area and media area
- One-time, daily, hourly-minute, and timer reminders
- Note search, tray note palette, deleted-note history, and restore
- WebView2 extension management and Install Help
- English UI fallback when the OS display language is not Japanese

## Screenshots and assets

Splash and icon assets are included in the `Assets` folder.

- `Assets/MvSticky.ico`
- `Assets/MvStickyIcon.png`
- `Assets/MvStickyLogo.png`
- `Assets/MvStickySplash.png`

## Requirements

- Windows 11 recommended
- .NET 8 Desktop Runtime, or self-contained publish
- Microsoft Edge WebView2 Runtime
- Visual Studio 2022 or .NET SDK 8.x

WebView2 Runtime is often already installed on Windows 11, but some environments may require a separate installation.

## Build

Open `MvSticky.sln` with Visual Studio 2022, or use PowerShell:

```powershell
# Normal build
dotnet build -c Release

# Publish for single-exe style distribution
.\build.ps1 -Publish
```

After publishing, run `MvSticky.exe` from the `publish` folder. If MvSticky is already running, exit it from the tray menu before replacing the executable.

## Basic usage

| Action | Result |
|---|---|
| Right-click tray icon | Search notes, create notes, show all notes, settings, Help, exit, and more |
| Left-click tray icon | Show the note palette |
| Double-click tray icon | Create a new note |
| Double-click a note | Toggle edit/view mode |
| Drag a note | Move the note |
| Right-click a note | Copy, paste, color, font, opacity, delete, and more |
| Drop files / URLs | Attach media to the note |
| Single-click a media card | Preview/play/show it inside the note |
| Double-click a media card | Open with the default app or browser |
| `Ctrl + mouse wheel` | Change font size for the item under the mouse |
| `Ctrl + Shift + mouse wheel` | Change text color for the item under the mouse |
| `Alt + mouse wheel` | Cycle note colors |
| `F5` | Refresh the inline browser or URL thumbnail |

For details, use `Help` → `How to Use MvSticky` inside the app.

## About WebView2 extensions

The WebView2 API can install **unpacked extension folders** that contain `manifest.json`. It does not provide a simple Chrome Web Store one-click install flow into WebView2.

Use `Extension Manager` → `InstallHelp` in MvSticky to find Chrome / Edge profile candidates, extension IDs, and the folder path to select for installation.

## Data location

Most data is stored under:

```text
%APPDATA%\MvSticky
```

Examples:

- `notes.json` : note data
- `deleted_notes.json` : deleted note history
- `browser_favorites.json` : browser favorites
- `MediaCopies` : saved copies of attached media
- `DeletedNoteCaptures` : deleted-note history thumbnails

## Notes

- WPF `MediaElement` playback depends on Windows codecs.
- WebView2 extensions are subject to WebView2 Runtime / SDK limitations.
- Large videos or audio files may consume significant storage when copied.
- This app is still under active development, so behavior and storage formats may change.

## License

No license has been set yet. Add a `LICENSE` file before public release.
