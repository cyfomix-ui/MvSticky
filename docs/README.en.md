# MvSticky

**MvSticky** is a tray-resident media sticky note app for Windows 11. It can place text, images, video, audio, PDFs, Markdown documents, and inline web pages directly on desktop notes.

> Current version: **v0.5.26**


### v0.5.08

- Updated three legacy PWA tests for the v0.5.06 background Drive reconnect flow.
- No application runtime behavior was changed.

### v0.5.06

- Fixed the Windows build error in the quick-geometry missing-data dialog by fully qualifying the WPF message-box enum types.

### v0.5.00

- Changed Tile Notes so each note remains on its current monitor and is arranged only within that monitor.
- Replaced the desktop triple-click Tile Notes command with Quick Save and Quick Arrange.
- Quick Save stores the current geometry immediately; Quick Arrange restores it.
- Named geometry save/load remains available from the tray menu.

### v0.4.91
- Restored the v0.4.76 selected-file type badges while retaining the v0.4.77 measured Drive transfer-speed feature.

[日本語 README](README.ja.md)
### v0.5.26
- Fixed the Windows Vitest path resolution in `v518.test.ts` by using `process.cwd()` and `node:path`.

### v0.5.19
- New notes downloaded from Drive are appended after the current last note without moving existing placements.
- Local videos recorded on Android and iPhone generate an on-device JPEG thumbnail and update the sticky before cloud upload finishes.

### v0.5.14

- Updated the legacy v510 paging test to validate the current capture-phase Android swipe implementation.
- No application runtime behavior changes.

### v0.5.12
- Fixed Android board paging so horizontal swipes starting on a note can change pages.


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

### v0.4.69

- Opens the device file picker directly for music, movie, and attachment additions when supported.
- Supports appending multiple files, previewing the latest addition, and managing the selected file list.
- Enlarges the Home and Add buttons and adds compact labels to the Add menu.

### v0.4.66

- Fixed the Drive Manager dark context-menu template build error caused by the `Border` brush field hiding the WPF `Border` control type.
- No Drive, synchronization, PWA, or local-note behavior was changed.

### v0.4.59
- Updated the v0.3.75 compatibility test to read `CloudManagerSyncState` from the current Drive Manager model file.
- No production synchronization behavior or PC-local data handling was changed.

### v0.4.40

- Updated legacy synchronization tests that conflicted with the v0.4.34 PC-authoritative, canonical-Drive-root and account-scoped PWA cache design. The replacements exercise real functions instead of source-string checks.
- Tests now verify canonical duplicate-root selection by manifest Drive modifiedTime, manifest UpdatedAtUtc and stable root ID without automatically merging recovery roots.
- Added recentUploads protection so a just-uploaded PWA note remains visible until Drive confirms the same NoteId.
- Replaced the fixed IndexedDB DB_VERSION assertion with a forward-migration contract that preserves existing stores.

### v0.4.02

- Updated the `v072.test.ts` Drive Manager regression test to validate the current “Move to trash” behavior and trash-manager window contract instead of the obsolete delete wording.
- Aligned Windows, PWA, and local-note versions to 0.4.02.

### v0.3.98
- Adds a Drive trash target above the PWA main drawer for drag-and-drop note removal.
- Opens the trash lid on hover and animates the dropped note into the bin.
- Removes the extra iPhone drawer gap and reduces the speech body editor to about three quarters of its previous height.
- Adds a trash icon and a separate Drive Trash window to the Windows Drive Manager.
- Automatically purges Drive trash items older than 30 days when the PWA or Windows app accesses Drive, and supports immediate permanent deletion.
- Updates two legacy PWA regression tests for the localized player label and generalized media-cache implementation.

### v0.3.97
- Settings and Board Search now open as framed floating panels above the persistent main drawer.
- PWA device caching now covers audio, video, still images, note thumbnails, artwork and SRT subtitles.
- The audio panel shows the active note, track artwork and the current SRT line when available.
- Windows cloud transfer includes matching `.srt` files from the media folder or its `srt` subfolder.

### v0.3.96

- Updated the PWA Drive-sync regression test to verify operation order instead of an exact implementation string
- Preserved the v0.3.95 completion-state icon handling while continuing to verify navigation back to Home after sync
- Made the v0.3.95 version-alignment test follow the active version so later releases do not fail unnecessarily

### v0.3.95

- Shows the stopped PWA speech-recognition control in gray
- Automatically closes the expanded add fan after ten seconds
- Replaces Save and Discard text with Drive-save and trash icons
- Adds animated state icons for connection, sync, update, copy, and cache actions
- Returns Settings to Home after twenty seconds without interaction

### v0.3.27

- Fixed remaining English UI gaps in dynamic tooltips and WebView2 color-scheme status text
- Rewrote the GitHub READMEs to match the current feature set

### v0.3.20

- Fixed the native WebView2 color-scheme build error

### v0.3.19

- Added native WebView2 Auto / Light / Dark modes
- Added default and per-site color scheme settings
- Added the effective color-scheme indicator to the URL header

See [CHANGELOG_legacy.md](CHANGELOG_legacy.md) and the work log for older development history.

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

## v0.3.27 Data protection
- Writes and flushes `notes.json.tmp`, validates it by reading it back, then atomically swaps it with `File.Replace`.
- Stops automatic saving after a damaged data file is detected and offers recovery from `.bak` or local generations.
- Debounces text/position edits for 750 ms, saves remaining dirty data every two minutes, and saves structural changes immediately.
- External-drive `latest` and `history` backups run only when explicitly requested from the tray menu. Startup and normal note saves do not access the external drive.
- Prevents duplicate media names and duplicate normalized URLs within the same note.
- Shows a preview confirmation before removing media; referenced files are never deleted.

## Google Drive Cloud Transfer (v0.3.36)

Use the note context menu to manually send only the selected note to the Google Drive `appDataFolder`. The official Google sign-in page opens in the default browser only on the first transfer or when the user explicitly presses **Sign in to Google** in Settings. Opening MvSticky or Settings does not start sign-in.

- The default per-note transfer limit is 256 MB. If the package exceeds the limit by even one byte, neither JSON nor media is uploaded.
- Images, PDF/documents, audio, video, and other attachments can be enabled separately. Images, documents, and other attachments are enabled by default; audio and video are disabled by default.
- MvSticky never asks for or stores the Google password. OAuth tokens are kept outside settings.json and encrypted with Windows DPAPI CurrentUser.
- Cloud Transfer is a note-by-note export for smartphone/PWA viewing. It is separate from local persistence and the recovery-oriented ExternalBackupService.
- OneDrive support is planned for a future release.

Official Releases receive the Google Desktop OAuth client ID only at build time, so end users do not enter a Client ID or configure Google Cloud. Normal builds from public source disable only Cloud transfer; local notes, saving, and backup remain available. Maintainers should use the GitHub Actions secret `MVSTICKY_GOOGLE_DESKTOP_CLIENT_ID`; no Client Secret is used. See `docs/GoogleCloudReleaseBuild.ja.md`.


## Official Releases and Google Drive

Official Releases include Google Drive integration; users only choose an account through “Sign in to Google.” MvSticky never stores Google passwords. A normal build from public source disables only Cloud transfer while retaining all local features. The production Desktop Client ID is injected from the GitHub Actions secret `MVSTICKY_GOOGLE_DESKTOP_CLIENT_ID` and is never committed. A PWA Web Client ID must be managed separately.


### OAuth diagnostics (v0.3.36)
Token exchange and refresh failures now show Google `error` and `error_description` after redacting credentials. Only an `invalid_grant` refresh failure clears the stored token; network failures and Google 5xx responses keep it. No client secret is used.


### Desktop OAuth Client Secret for official releases (v0.3.36)
MvSticky now supports Desktop OAuth clients that require a client secret during token exchange. The client ID and secret are injected only into official release builds through GitHub Actions Secrets; they are not committed to the public source. PKCE, state validation, and the identical redirect URI remain enabled, and end users do not enter these values.


Official releases use the repository secrets `MVSTICKY_GOOGLE_DESKTOP_CLIENT_ID` and `MVSTICKY_GOOGLE_DESKTOP_CLIENT_SECRET` only at build time. Normal source builds include neither value.

### Google Drive API error diagnostics (v0.3.39)

MvSticky now performs a lightweight `appDataFolder` connectivity check before uploading any note data. If the Drive API is disabled, the granted scope is insufficient, a rate limit is reached, or storage is unavailable, MvSticky displays the Google Drive API `reason` and a safely sanitized detail message without starting media or note JSON uploads.

Google Drive API must be enabled in the same Google Cloud project that owns the OAuth Client ID embedded in the official MvSticky release. Activation may take several minutes to propagate. Files in `appDataFolder` are not visible in the normal Google Drive UI. A Cloud transfer failure does not roll back local note data or existing backups.


## MvSticky Mobile PWA

`mobile-pwa/` contains an independent Vue 3 PWA that reads transferred notes from Google Drive `appDataFolder`. It uses a separate Web OAuth Client ID and Firebase Hosting. See `mobile-pwa/README.ja.md` and `mobile-pwa/docs/FirebaseHostingSetup.ja.md`.

### v0.4.02

- Moved the Drive trash target to the lower-left at the same height and hide it outside the home board.
- Automatically attempts to reconnect to Google Drive at iPhone startup when a saved account is available.

## External sample media (v0.5.70+)

Sample MP3/MP4 files are GitHub Release assets under a fixed tag and are not included in Firebase Hosting. `SamplePack.ps1` generates only the small schemaVersion 2 `sample-pack.json` under `mobile-pwa/public/samples/`.

```powershell
.\SamplePack.ps1 -Clean
.\SamplePack.ps1 -Clean -UploadReleaseAssets
.\build.ps1 -Publish -OfficialRelease -DeployPwa
```

The PWA assigns the GitHub Release URL to the video/audio element only after the user presses Watch. Normal playback and adding sample reference notes do not copy media to Google Drive. Large mobile Drive copies are disabled to protect device memory.


## Sample Release workflow

```powershell
.\SamplePack.ps1 -Clean
.\UploadSampleRelease.ps1
.\build.ps1 -Publish -OfficialRelease -DeployPwa
```

`UploadSampleRelease.ps1` runs `SamplePack.ps1 -Clean` automatically unless `-SkipGenerate` is specified. Firebase Hosting receives only the PWA and the small sample-pack.json; media assets are uploaded to the fixed GitHub Release tag.
