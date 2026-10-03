import { expectReleaseVersionsAligned } from './releaseVersionContract'
﻿import { describe, expect, it } from 'vitest'
import fs from 'node:fs'
const read=(p:string)=>fs.readFileSync(new URL(p, import.meta.url),'utf8')
describe('v0.7.30 PC mobile drag feedback and palette wait',()=>{
  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
  it('forces move feedback for desktop drag and filters stale mobile cache',()=>{
    const w=read('../../app/Windows/NewMobileNotesWindow.cs')
    expect(w).toContain('Mouse.SetCursor(Cursors.SizeAll)')
    expect(w).toContain('var latestLocalIds = _localIds()')
    expect(w).toContain('PCへ付箋を展開中')
  })
  it('shows wait cursor while opening palette capture',()=>{
    const a=read('../../app/AppController.cs')
    expect(a).toContain('System.Windows.Input.Cursors.Wait')
    expect(a).toContain('System.Windows.Input.Mouse.OverrideCursor = previousCursor')
  })
})
