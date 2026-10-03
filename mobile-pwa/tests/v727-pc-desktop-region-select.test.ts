import { expectReleaseVersionsAligned } from './releaseVersionContract'
﻿import { describe, expect, it } from 'vitest'
import fs from 'node:fs'
import path from 'node:path'
const read=(p:string)=>fs.readFileSync(path.resolve(__dirname,p),'utf8')

describe('v0.7.30 desktop region multi-select',()=>{
  it('replaces region recording with region selection',()=>{
    const source=read('../../app/AppController.cs')
    expect(source).toContain('付箋を矩形で選択')
    expect(source).toContain('SelectDesktopNotesByRegion')
    expect(source).not.toContain('矩  形  録  画')
    expect(source).not.toContain('LaunchWindowsRegionCapture')
  })
  it('uses native window rectangles and existing desktop selection state',()=>{
    const source=read('../../app/AppController.cs')
    expect(source).toContain('GetWindowRect(hwnd, out var rect)')
    expect(source).toContain('selectedIds.Add(pair.Key)'); expect(source).toContain('_desktopSelectedNoteIds.Add(id)')
    expect(source).toContain('UpdateDesktopSelectionVisuals()')
  })
  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
