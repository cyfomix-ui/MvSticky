import { expectReleaseVersionsAligned } from './releaseVersionContract'
﻿import { describe, expect, it } from 'vitest'
import fs from 'node:fs'
const read=(p:string)=>fs.readFileSync(new URL(p, import.meta.url),'utf8')

describe('v0.7.30 PC selected-note alignment preserves display mode',()=>{
  it('uses display-mode-aware arrangement instead of direct window sizing',()=>{
    const app=read('../../app/AppController.cs')
    const win=read('../../app/Windows/StickyNoteWindow.cs')
    expect(app).toContain('window.ApplyArrangedNormalBounds(note.Left, note.Top, note.Width, note.Height)')
    expect(app).toContain('window.ApplyArrangedNormalBounds(left, top, width, height)')
    expect(app).toContain('window.GetCurrentDesktopDisplayBounds()')
    expect(win).toContain('public void ApplyArrangedNormalBounds')
    expect(win).toContain('case StickyDisplayCycleMode.Thumbnail:')
    expect(win).toContain('ApplyTransientWindowBounds(left, top, 128.0, 128.0)')
  })
  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
