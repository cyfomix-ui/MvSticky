import { expectReleaseVersionsAligned } from './releaseVersionContract'
import { describe, expect, it } from 'vitest'
import fs from 'node:fs'
import path from 'node:path'

const root = path.resolve(__dirname, '../..')
const sticky = fs.readFileSync(path.join(root, 'app/Windows/StickyNoteWindow.cs'), 'utf8')
const preview = fs.readFileSync(path.join(root, 'app/Windows/PreviewWindow.cs'), 'utf8')

describe('v0.7.60 PC thumbnail video preview', () => {
  it('opens video thumbnails in the separate transient preview on one click', () => {
    expect(sticky).toContain('if (currentBlock?.Type == NoteBlockType.Video)')
    expect(sticky).toContain('if (e.ClickCount == 1)')
    expect(sticky).toContain('PreviewWindow.ToggleThumbnailVideo(currentBlock, videoPath)')
    expect(preview).toContain('public static bool ToggleThumbnailVideo(NoteBlock block, string resolvedPath)')
    expect(preview).toContain('thumbnailVideoMode: true')
  })

  it('stops and closes the transient video preview when another window is activated', () => {
    expect(preview).toContain('Deactivated += OnThumbnailVideoDeactivated;')
    expect(preview).toContain('_media?.Stop();')
    expect(preview).toContain('if (_media is not null) _media.Source = null;')
    expect(preview).toContain('Close();')
  })

  it('suppresses immediate reopen when the owning thumbnail click caused deactivation', () => {
    expect(preview).toContain('_recentlyDeactivatedThumbnailVideoBlockId == block.Id')
    expect(preview).toContain('TimeSpan.FromMilliseconds(650)')
  })

  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
