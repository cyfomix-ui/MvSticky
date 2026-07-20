# MvSticky

**MvSticky** is a tray-resident media sticky note app for Windows 11. It can place text, images, video, audio, PDFs, Markdown documents, and inline web pages directly on desktop notes.

> Current version: **v0.3.22**

[日本語 README](README.ja.md)

## Highlights

- Create notes, search, open the note map, restore deleted notes, and change settings from the tray
- Save title/body text, note color, opacity, font, text color, and font size per note
- Attach images, video, audio, PDFs, Markdown, regular files, and URLs
- Drag and drop from Explorer and paste from the clipboard
- Media carousel with a right-side thumbnail strip, reordering, and continuous playback
- Per-media fill mode, dimensions, zoom, and pan position
- Inline WebView2 browser with Home, Reload, Back/Forward, favorites, and saved URL
- Scheduled URL refresh, one-shot refresh, and refresh suppression while media is playing
- Install, enable/disable, configure, and remove WebView2 extensions
- Native WebView2 Auto / Light / Dark color schemes
- Per-site color scheme overrides for hosts such as Google, YouTube, and X
- PDF/Markdown page display and generated page thumbnails inside the note
- Tesseract OCR for image media with clipboard output
- Note capture, deleted-note history, restore, reminders, and search
- Japanese and English UI selected from the Windows display language

## Recent changes

### v0.3.22

- Added atomic `notes.json` saves, backups, corruption detection, and generation recovery
- Debounced and serialized saves, with periodic and final-exit persistence
- Added latest/history backups to an optional external drive
- Prevented duplicate media names and URLs within a note and added safer media-removal confirmation
- Fixed remaining English UI gaps and updated the READMEs for the current feature set

### v0.3.20

- Fixed the native WebView2 color-scheme build error

### v0.3.19

- Added native WebView2 Auto / Light / Dark modes
- Added default and per-site color scheme settings
- Added the effective color-scheme indicator to the URL header

See the [v0.3.22 changelog](CHANGELOG_v0.3.22.md) and [legacy changelog](CHANGELOG_legacy.md) for details.

## Requirements

- Windows 11 recommended
- .NET 8 Desktop Runtime, or a self-contained publish
- Microsoft Edge WebView2 Runtime
- For building: Visual Studio 2022 or .NET SDK 8.x
- For OCR: Tesseract OCR 5.x with `jpn.traineddata` and/or `eng.traineddata`
- For PDF page images: Poppler `pdftoppm.exe`

## Build

```powershell
# Release build
.\build.ps1

# Publish
.\build.ps1 -Publish
```

Run `MvSticky.exe` from the `publish` directory. When extracting over an older source directory, `build.ps1` removes stale root `obj` and `bin` directories before building.

## Basic controls

| Action | Result |
|---|---|
| Left-click the tray icon | Open the note map |
| Double-click the tray icon | Create a new note |
| Right-click the tray icon | New note, search, history, settings, Help, and exit |
| Double-click a note | Toggle edit/view mode |
| Drop a file or URL | Attach it to the note |
| Click a media item | Display or play it inside the note |
| Right-click a media item | Open the type-specific media menu |
| `Ctrl + V` | Paste text, images, or files |
| `F5` | Reload URL media |

## WebView2 and extensions

WebView2 installs **unpacked extension folders** containing `manifest.json`. It does not provide a direct Chrome Web Store one-click installation flow.

Use the puzzle button in the URL header to manage extensions and configure native color schemes. Chrome or Edge browser profiles and settings are not automatically shared with the MvSticky WebView2 profile.

## OCR

Run Tesseract OCR from the image-media context menu. The default language setting is `jpn+eng`.

```powershell
tesseract --version
tesseract --list-langs
```

Confirm that the required languages, such as `jpn` and `eng`, are listed.

## Data location

```text
%APPDATA%\MvSticky
```

Main data includes:

- `notes.json`: note data
- `deleted_notes.json`: deleted-note history
- `browser_favorites.json`: browser favorites
- `browser_color_schemes.json`: WebView2 color-scheme settings
- `browser_extensions.json`: extension installation records
- `ocr_settings.json`: OCR settings
- `MediaCopies`: saved copies of attached media
- `DocumentPages`: generated PDF/Markdown page images
- `NoteCaptures`: captured note images

## Source layout

```text
app/
  App.xaml
  App.xaml.cs
  AppController.cs
  Models/
  Services/
  Windows/
Assets/
Help/
```

C# source files are organized under `app`, and `App.xaml` is stored beside `App.xaml.cs`.

## Notes

- Video and audio playback depends on codecs available in Windows.
- WebView2 extensions are not fully equivalent to extensions running in Chrome or Edge.
- `PreferredColorScheme` affects sites that support native color schemes.
- Saved copies of large media files can consume significant disk space.
- MvSticky is under active development, and behavior or storage formats may change.

## Repository

- GitHub: `https://github.com/cyfomix-ui/MvSticky`

## License

No license has been selected yet. Add a `LICENSE` file before public release.

## v0.3.22 Data protection
- Writes and flushes `notes.json.tmp`, validates it by reading it back, then atomically swaps it with `File.Replace`.
- Stops automatic saving after a damaged data file is detected and offers recovery from `.bak` or local generations.
- Debounces text/position edits for 750 ms, saves remaining dirty data every two minutes, and saves structural changes immediately.
- Supports optional external-drive `latest` and `history` backups.
- Prevents duplicate media names and duplicate normalized URLs within the same note.
- Shows a preview confirmation before removing media; referenced files are never deleted.
