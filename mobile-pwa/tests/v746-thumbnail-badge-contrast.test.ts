import { expectReleaseVersionsAligned } from './releaseVersionContract'
import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

const readRoot = (path:string) => readFileSync(resolve(process.cwd(), '..', path), 'utf8')
const readPwa = (path:string) => readFileSync(resolve(process.cwd(), path), 'utf8')

describe('v0.7.46 thumbnail badge contrast and image link badges', () => {
  it('persists a dedicated image LinkUrl through local and cloud note models', () => {
    expect(readRoot('app/Models/NoteBlock.cs')).toContain('public string LinkUrl')
    expect(readRoot('app/Cloud/CloudTransferModels.cs')).toContain('public string LinkUrl')
    expect(readRoot('app/Cloud/CloudTransferSizeCalculator.cs')).toContain('LinkUrl = block.LinkUrl')
    expect(readRoot('app/AppController.cs')).toContain('LinkUrl = block.LinkUrl')
  })

  it('adds the image link menu and opens it on image double click', () => {
    const source = readRoot('app/Windows/StickyNoteWindow.cs')
    expect(source).toContain('イメージにLinkを付ける')
    expect(source).toContain('EditImageLinkUrl(block)')
    expect(source).toContain('HandleMediaDoubleClick(block)')
    expect(source).toContain('TryGetImageLinkUrl(block, out var linkUrl)')
  })

  it('renders video audio and link badges for thumbnail media', () => {
    const source = readRoot('app/Windows/StickyNoteWindow.cs')
    expect(source).toContain('return "🎬"')
    expect(source).toContain('return "🎵"')
    expect(source).toContain('return "🔗"')
    expect(source).toContain('UpdateThumbnailMediaBadge()')
  })

  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
