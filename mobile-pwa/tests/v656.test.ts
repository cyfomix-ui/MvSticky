import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.6.56 note map mobile window and multi-select contracts',()=>{
  const palette=read('../app/Windows/NotePaletteWindow.cs')
  const mobileWindow=read('../app/Windows/NewMobileNotesWindow.cs')
  const appController=read('../app/AppController.cs')

  it('moves the mobile notes entry point to a dedicated popup button and window',()=>{
    expect(palette).toContain('CreateSmartphoneNotesButton()')
    expect(palette).toContain('OpenMobileNotesWindow()')
    expect(palette).toContain('new NewMobileNotesWindow(_mobileInboxService, _mobileInboxLocalIds, PlaceAndRefreshAsync, _assignLocalNoteToDevice)')
    expect(mobileWindow).toContain('ShowInTaskbar = false;')
    expect(mobileWindow).toContain('Topmost = true;')
  })

  it('supports ctrl multi-select, ctrl+shift rubber-band select, and grouped marker dragging',()=>{
    expect(palette).toContain('ToggleSelection(note.Id)')
    expect(palette).toContain('MapCanvas_PreviewMouseLeftButtonDown')
    expect(palette).toContain('CompleteSelectionRectangle(end, additive: true)')
    expect(palette).toContain('GetNotesToDrag(StickyNote clickedNote)')
    expect(palette).toContain('foreach (var state in _draggedNotes)')
  })

  it('adds monitor context menu commands for selection and geometry alignment',()=>{
    expect(palette).toContain('ShowMonitorContextMenu(ScreenDipRect screen)')
    expect(palette).toContain('"モニター内全付箋選択"')
    expect(palette).toContain('"選択付箋を上端合わせ"')
    expect(palette).toContain('"選択付箋幅合わせ"')
    expect(palette).toContain('"左上から順にタイル貼り"')
    expect(palette).toContain('AlignOperation.Tile')
  })

  it('routes palette layout changes through the new bounds updater and single save commit',()=>{
    expect(appController).toContain('UpdateNoteLayoutFromPalette')
    expect(appController).toContain('CommitNoteLayoutChangesFromPalette')
    expect(palette).toContain('Action<Guid, double, double, double, double, bool> updateNoteLayout')
  })
})
