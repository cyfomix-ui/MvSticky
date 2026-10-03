import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

const read = (path: string) => readFileSync(resolve(process.cwd(), path), 'utf8')

describe('v0.4.69 PWA icon sizing and filtered local pickers', () => {
  it('enlarges home glyph and add menu circles/labels', () => {
    const css = read('src/style.css')
    expect(css).toContain('.drawer-actions .dock-home>span')
    expect(css).toContain('transform:scale(1.2)')
    expect(css).toContain('.add-fan button{width:64px;height:64px')
    expect(css).toContain('.add-fan button small{font-size:12px}')
  })

  it('keeps the cache management action inside the existing card width', () => {
    const css = read('src/style.css')
    expect(css).toContain('grid-template-columns:minmax(0,1fr) minmax(0,1fr) minmax(0,.82fr)')
    expect(css).toContain('.settings-card .cache-management-button{width:100%;min-width:0')
  })

  it('filters music and movie pickers while allowing any local attachment', () => {const policy=read('src/services/mediaSelection.ts'),add=read('src/views/MobileAddView.vue');expect(policy).toContain("'.m4a'");expect(policy).toContain("'.mov'");expect(policy).toContain("kind === 'file'");expect(add).toContain('mediaPickerOptions(kind.value)');expect(add).toContain('mediaAccept(kind.value)');expect(add).toContain('acceptsMedia(kind.value, file)')})
})
