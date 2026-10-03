import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.7.30 PC palette thumbnail toggle and mobile drag',()=>{
  it('toggles thumbnail from palette',()=>{
    expect(read('../app/Windows/StickyNoteWindow.cs')).toContain('ToggleThumbnailDisplayFromPalette')
    expect(read('../app/Windows/NotePaletteWindow.cs')).toContain('_toggleThumbnailDisplay(clickedNoteId)')
  })
  it('uses drag feedback and outside-only placement for mobile drag',()=>{
    const s=read('../app/Windows/NewMobileNotesWindow.cs')
    expect(s).toContain('Mouse.SetCursor(Cursors.SizeAll)')
    expect(s).toContain('if (!IsScreenPointInsideWindow(px.X, px.Y))')
    expect(s).toContain('Cursor = Cursors.Wait')
  })
})
