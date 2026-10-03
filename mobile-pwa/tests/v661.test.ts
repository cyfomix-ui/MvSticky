import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.6.61 desktop Ctrl-click preview routing regression',()=>{
  const sticky=read('../app/Windows/StickyNoteWindow.cs')

  it('handles Ctrl-left-click in the top-level PreviewMouseDown route before header drag',()=>{
    expect(sticky).toContain('PreviewMouseDown += OnWindowPreviewMouseDown')
    const start=sticky.indexOf('private void OnWindowPreviewMouseDown')
    const end=sticky.indexOf('private bool IsMouseInsideInlineCard', start)
    const handler=sticky.slice(start,end)
    expect(handler).toContain('(Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control')
    expect(handler).toContain('DesktopSelectionToggleRequested?.Invoke(this, EventArgs.Empty)')
    expect(handler).toContain('e.Handled = true')
    expect(handler.indexOf('DesktopSelectionToggleRequested?.Invoke')).toBeLessThan(handler.indexOf('TryBeginHeaderDrag(e)'))
  })

  it('keeps normal-click clearing on the preview mouse-up route even when children consume bubbling clicks',()=>{
    expect(sticky).toContain('PreviewMouseLeftButtonUp += OnStickyPreviewMouseLeftButtonUp')
    expect(sticky).toContain('if (_desktopSelectionClearPending && !_dragMoved)')
    expect(sticky).toContain('DesktopSelectionClearRequested?.Invoke(this, EventArgs.Empty)')
  })
})
