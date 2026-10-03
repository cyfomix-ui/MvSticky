import { expectReleaseVersionsAligned } from './releaseVersionContract'
﻿import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')

describe('v0.7.30 PC mobile tab and drop refresh',()=>{
  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
  it('uses softer tabs and explicit selected styling',()=>{
    const s=read('../app/Windows/NewMobileNotesWindow.cs')
    expect(s).toContain('new CornerRadius(5, 5, 0, 0)')
    expect(s).toContain('HeaderPresenter')
    expect(s).toContain('Color.FromRgb(255, 194, 82)')
  })
  it('uses full-card drag cursor and exact drop position',()=>{
    const mobile=read('../app/Windows/NewMobileNotesWindow.cs')
    const app=read('../app/AppController.cs')
    expect(mobile).toContain('Cursors.SizeAll')
    expect(mobile).toContain('GiveFeedback')
    expect(mobile).not.toContain('付箋全体を掴んで D&D')
    expect(app).toContain('ClampToVirtualDesktop(dip.X, dip.Y, width, height)')
  })
  it('refreshes map on import and F5',()=>{
    const app=read('../app/AppController.cs')
    const palette=read('../app/Windows/NotePaletteWindow.cs')
    expect(app).toContain('_notePaletteWindow?.RefreshFromLiveNotes()')
    expect(palette).toContain('e.Key != Key.F5')
    expect(palette).toContain('public void RefreshFromLiveNotes()')
  })
})
