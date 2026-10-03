import { expectReleaseVersionsAligned } from './releaseVersionContract'
import { describe, expect, it } from 'vitest'
import fs from 'node:fs'
import path from 'node:path'

const root = path.resolve(__dirname, '../..')
const sticky = fs.readFileSync(path.join(root, 'app/Windows/StickyNoteWindow.cs'), 'utf8')
const csproj = fs.readFileSync(path.join(root, 'MvSticky.csproj'), 'utf8')
const pkg = JSON.parse(fs.readFileSync(path.join(root, 'mobile-pwa/package.json'), 'utf8'))

describe('v0.7.54 linked-image thumbnail double click', () => {
  it('routes a thumbnail double-click on a linked image to the media double-click handler', () => {
    expect(sticky).toContain('private void OnThumbnailLeftButtonDown')
    expect(sticky).toContain('if (e.ClickCount >= 2)')
    expect(sticky).toContain('TryGetImageLinkUrl(currentBlock, out _)')
    expect(sticky).toContain('HideThumbnailHoverPreview();')
    expect(sticky).toContain('HandleMediaDoubleClick(currentBlock);')
  })

  it('keeps linked image browser opening in the shared double-click handler', () => {
    expect(sticky).toContain('if (block.Type == NoteBlockType.Image && TryGetImageLinkUrl(block, out var linkUrl))')
    expect(sticky).toContain('OpenSource(linkUrl);')
  })

  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
