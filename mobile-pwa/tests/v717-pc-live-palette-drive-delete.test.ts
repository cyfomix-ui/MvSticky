import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')

describe('v0.7.30 live palette and mobile Drive delete',()=>{
  it('uses visible live windows and refreshes captures',()=>{
    const app=read('../app/AppController.cs')
    const palette=read('../app/Windows/NotePaletteWindow.cs')
    expect(app).toContain('GetVisiblePaletteNotes')
    expect(app).toContain('SyncPaletteVisualStateToModel')
    expect(palette).toContain('_liveNotesProvider')
    expect(palette).toContain('_captureProvider')
  })
  it('refreshes the palette after ordinary note deletion',()=>{
    expect(read('../app/AppController.cs')).toContain('_notePaletteWindow?.RefreshFromLiveNotes();')
  })
  it('supports Drive-only deletion from mobile cards and a visible drag cursor',()=>{
    const mobile=read('../app/Windows/NewMobileNotesWindow.cs')
    expect(mobile).toContain('ドライブ上から削除')
    expect(mobile).toContain('Mouse.SetCursor(Cursors.SizeAll)')
    expect(mobile).toContain('DeleteManagedNoteAsync')
  })
})
