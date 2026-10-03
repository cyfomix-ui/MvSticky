import { expectReleaseVersionsAligned } from './releaseVersionContract'
import { describe, expect, it } from 'vitest'
import fs from 'node:fs'
import path from 'node:path'

const root = path.resolve(__dirname, '../..')
const preview = fs.readFileSync(path.join(root, 'app/Windows/PreviewWindow.cs'), 'utf8')

describe('v0.7.60 PC thumbnail video hover-style preview', () => {
  it('uses a compact borderless video-only preview without transport buttons', () => {
    expect(preview).toContain('WindowStyle = WpfWindowStyle.None;')
    expect(preview).toContain('ResizeMode = thumbnailVideoMode ? WpfResizeMode.NoResize')
    expect(preview).toContain('if (!thumbnailVideoMode)')
    expect(preview).toContain('CreateMediaPreview(source, block.Type, thumbnailVideoMode)')
  })

  it('positions the transient preview near the cursor and keeps close-on-deactivate behavior', () => {
    expect(preview).toContain('Loaded += (_, _) => PositionNearCursor();')
    expect(preview).toContain('System.Windows.Forms.Cursor.Position')
    expect(preview).toContain('Deactivated += OnThumbnailVideoDeactivated;')
    expect(preview).toContain('_media?.Stop();')
  })

  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
