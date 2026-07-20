# MvSticky v0.3.22

## Main changes
- Atomic notes.json replacement with validated temporary file, disk flush and notes.json.bak.
- Corruption lockout: damaged data no longer falls through to an automatically saved empty list.
- Recovery candidates from notes.json.bak and the 20 latest local generations.
- 750 ms debounced saves, two-minute dirty save, serialized save requests and final exit save.
- Optional external-drive latest/history backup with atomic destination-side replacement.
- Duplicate media-name/URL prevention within each note before copying files.
- Safe media-removal confirmation with preview and stable NoteBlock ID.

## Important limitations
- Generated-media payload copying and SHA-256 manifest-based media search are not yet implemented.
- Recovery UI currently selects the newest valid candidate rather than showing a full candidate list.
- The source was verified with `build.ps1` on Windows and builds successfully; one existing unused-variable warning remains.
