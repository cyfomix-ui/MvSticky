# MvSticky

**MvSticky** is a tray-resident media sticky note app for Windows 11. In addition to regular text notes, it can place images, videos, audio files, PDFs, Markdown files, and inline WebView2 browser panels directly on desktop sticky notes.

> Current version: **v0.2.97**

[日本語 README](README.ja.md)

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


## v0.2.86 media carousel

- When multiple images, videos, or audio files are attached, MvSticky now groups them into one media carousel card. Browser URL cards are excluded.
- The carousel header shows `◀`, `n/N`, `▶`, and `☰` controls for previous/next navigation and the current media menu.
- Images advance after about 3 seconds while playback mode is active.
- Videos and audio tracks advance when playback reaches the end.
- Video/audio playback now shows a bottom `00:00/xx:xx` position/duration label.
- The current media item still supports Fill note display / frame display and media size controls.

## v0.2.86 note capture / media carousel list

- Added `Capture this note` to the note context menu.
  - Captures the visible note window as a PNG under `%APPDATA%\MvSticky\NoteCaptures`.
  - This uses a screen-region capture so WebView2 content is easier to include than with a pure WPF visual capture.
- Added a `☷` list button to the multi-media carousel card.
  - Opens a popup list of stored image / video / audio items.
  - Selecting an item jumps to it and starts display/playback.

## v0.2.86 media frame stretch / carousel thumbnails / delete current media

- Multiple image/video/audio media in a note now stretch with the note frame more naturally.
- When multiple media items are stored, a vertical thumbnail list is shown inside the media frame.
- Clicking a thumbnail moves to that media and starts display/playback.
- Right-clicking the media frame or a thumbnail opens the selected media menu.
- `Delete this media` removes the selected media from the note's stored media list.


## v0.2.88 media carousel stability fix

- Fixed an issue where the outer ScrollViewer in the multi-media carousel could scroll by itself and hide the top control bar.
- In multi-media carousel mode, the outer scroll is disabled and only the right-side thumbnail strip scrolls internally.
- The media frame height now follows the actual media display row instead of over-estimating from the whole note height.
- Inline media stop now clears `_inlinePreviewBlockId` reliably, fixing cases where a second click did not stop playback or the media still looked active after redraw.
- On window close, MvSticky now stops timers and WebView2 quietly without forcing a heavy redraw, making shutdown more reliable.
- Version XML updated to `0.2.88` / `0.2.88.0`.


## 2026-07-08 v0.2.88 media carousel play-all

- Added `Play all media` under `Preview / Open` when right-clicking items in the media carousel thumbnail list.
- `Play all media` creates a `.m3u8` playlist in `%APPDATA%\MvSticky\Playlists` and opens it with the Windows default player.
- If `.m3u8` is not associated with a player, MvSticky falls back to opening each media item with its default app.

## 2026-07-08 v0.2.89 empty body text area minimize

- Notes with media but no body text now minimize the body text area instead of reusing an old saved text/media split.
- Edit mode also keeps the empty body editor to about one line so the media carousel moves upward naturally.
- Split persistence was adjusted so large empty-body text areas are not saved again.
- Version XML updated to `0.2.89` / `0.2.89.0`.


## 2026-07-08 v0.2.90 film strip density adjustment

- Adjusted the film-strip hole density on both sides of video cards.
- Tall video/audio-artwork previews now fill the vertical film-strip area more naturally.
- `CreateFilmStrip()` now uses `UniformGrid` instead of a fixed-margin `StackPanel`, showing roughly two additional holes depending on card height.
- Version XML updated to `0.2.90` / `0.2.90.0`.


## 2026-07-08 v0.2.92 media carousel thumbnail reorder

- Added drag-and-drop reordering for thumbnails in the right-side media carousel list.
- Dropping on the upper half places the dragged media before the target; dropping on the lower half places it after the target.
- The reordered sequence is saved with the note and is preserved after restart.
- Browser URL cards are excluded; this applies only to image, video, and audio media.
- Version XML updated to `0.2.92` / `0.2.92.0`.

## 2026-07-08 v0.2.92 media carousel internal D&D fix

- Fixed an issue where drag-and-drop reordering in the right-side media thumbnail list was treated as an external file drop and duplicated the media item.
- Internal carousel drag data is now detected before the general file/text drop handler at the window level.
- Starting a thumbnail reorder drag clears the normal external media drag candidate, keeping reorder and file-copy drag operations separate.

### v0.2.94

- Added item numbers to the note palette list.
- Added drag-and-drop movement for note rectangles on the note map.
- The actual note position is updated and saved when the drag is dropped.


### v0.2.94

- Stabilized drag-and-drop movement on the note map.
- During drag, only the map marker moves; the real note window and saved position are updated only when dropping.
- Prevented duplicate commit/save from `LostMouseCapture`, reducing freezes or exits after the second drag.


### v0.2.95

- Fixed a build error in `NotePaletteWindow.cs`.
- The code was using the named argument `commit:` when invoking an `Action<Guid, double, double, bool>` delegate, which caused `CS1746`.
- Changed that delegate call to positional arguments while preserving the note-map drag stability fix.
- Updated version XML to `0.2.95` / `0.2.95.0`.


## v0.2.96 note palette title / click-only highlight

- The note palette window title now includes `MvSticky Ver 0.2.96`.
- Moving the mouse over the palette list or map no longer highlights the real note window.
- Clicking a list item or a map marker highlights the real note with an orange frame.
- This reduces expensive real-window redraws during mouse movement and improves palette stability.

## v0.2.97 tray menu stick all notes behind

- Added `Stick all notes behind` under `Show all notes` in the tray context menu.
- The command sends all currently shown sticky note windows behind normal application windows.
- It also clears `Always on top` for those notes so they behave more like desktop-attached notes.
