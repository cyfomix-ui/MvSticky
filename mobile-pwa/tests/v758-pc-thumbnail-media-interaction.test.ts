import { expectReleaseVersionsAligned } from './releaseVersionContract'
import { describe, expect, it } from 'vitest'
import fs from 'node:fs'
import path from 'node:path'

const root = path.resolve(__dirname, '../..')
const sticky = fs.readFileSync(path.join(root, 'app/Windows/StickyNoteWindow.cs'), 'utf8')
const player = fs.readFileSync(path.join(root, 'app/Windows/StickyNoteWindow.MediaPlayer.cs'), 'utf8')

describe('v0.7.60 PC thumbnail media interaction', () => {
  it('toggles audio playback from a single thumbnail click without leaving thumbnail mode', () => {
    expect(sticky).toContain('if (currentBlock?.Type == NoteBlockType.Audio)')
    expect(sticky).toContain('if (e.ClickCount == 1)')
    expect(sticky).toContain('StartOrToggleStickyMediaPlayback(currentBlock, continuous: false, preserveThumbnailDisplay: true);')
    expect(player).toContain('bool preserveThumbnailDisplay = false')
    expect(player).toContain('if (!preserveThumbnailDisplay)')
    expect(player).toContain('RestoreNormalDisplayForInlineMediaPlayback();')
  })

  it('opens a plain image thumbnail in the inline preview on double click', () => {
    expect(sticky).toContain('if (e.ClickCount >= 2 && currentBlock?.Type == NoteBlockType.Image)')
    expect(sticky).toContain('if (TryGetImageLinkUrl(currentBlock, out _))')
    expect(sticky).toContain('ApplyDisplayCycleMode(StickyDisplayCycleMode.Normal, persist: true);')
    expect(sticky).toContain('TryOpenPreview(currentBlock);')
  })

  it('keeps linked-image double-click browser behavior intact', () => {
    expect(sticky).toContain('HandleMediaDoubleClick(currentBlock);')
    expect(sticky).toContain('if (block.Type == NoteBlockType.Image && TryGetImageLinkUrl(block, out var linkUrl))')
  })

  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
