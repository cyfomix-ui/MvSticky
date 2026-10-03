import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.6.60 desktop multi-select and group layout contracts',()=>{
  const sticky=read('../app/Windows/StickyNoteWindow.cs')
  const controller=read('../app/AppController.cs')

  it('supports Ctrl-click toggle selection and persistent orange desktop selection frame',()=>{
    expect(sticky).toContain('DesktopSelectionToggleRequested')
    expect(sticky).toContain('Keyboard.Modifiers & ModifierKeys.Control')
    expect(sticky).toContain('SetDesktopMultiSelection(bool selected)')
    expect(sticky).toContain('WpfColor.FromArgb(245, 255, 156, 32)')
    expect(controller).toContain('ToggleDesktopNoteSelection(note.Id)')
  })

  it('clears selection on a normal click but preserves it when dragging a selected note',()=>{
    expect(sticky).toContain('_desktopSelectionClearPending')
    expect(sticky).toContain('if (_desktopSelectionClearPending && !_desktopMultiSelected)')
    expect(sticky).toContain('if (_desktopSelectionClearPending && !_dragMoved)')
  })

  it('moves selected desktop notes together while the leader window is being dragged',()=>{
    expect(sticky).toContain('DesktopGroupDragStarted')
    expect(sticky).toContain('DesktopGroupDragCompleted')
    expect(controller).toContain('HandleDesktopGroupDragLocationChanged(note.Id)')
    expect(controller).toContain('_desktopGroupDragStartPositions')
    expect(controller).toContain('window.Left = pair.Value.Left + dx')
    expect(controller).toContain('window.Top = pair.Value.Top + dy')
  })

  it('replaces the note context menu with selected-note alignment actions when a selection exists',()=>{
    expect(sticky).toContain('SelectedNotesCountProvider')
    expect(sticky).toContain('ShowSelectedNotesContextMenuWinForms()')
    expect(sticky).toContain('"選択付箋を上端合わせ"')
    expect(sticky).toContain('"選択付箋を左端合わせ"')
    expect(sticky).toContain('"選択付箋を右端合わせ"')
    expect(sticky).toContain('"選択付箋を下端合わせ"')
    expect(sticky).toContain('"選択付箋幅合わせ"')
    expect(sticky).toContain('"選択付箋高さ合わせ"')
    expect(sticky).toContain('"均等割"')
    expect(controller).toContain('ExecuteDesktopSelectedNotesCommand(command)')
  })
})
