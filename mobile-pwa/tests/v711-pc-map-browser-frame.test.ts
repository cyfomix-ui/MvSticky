import { expectReleaseVersionsAligned } from './releaseVersionContract'
import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'

const root=(p:string)=>readFileSync(resolve(process.cwd(),'..',p),'utf8').replace(/\s+/g,' ')
const pwa=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')

describe('v0.7.11 PC map preview and browser frame',()=>{
  it('draws thumbnail notes at their real 128x128 desktop display size',()=>{
    const map=root('app/Windows/NotePaletteWindow.cs')
    expect(map).toContain('GetDisplayedNoteWidth(note)')
    expect(map).toContain('GetDisplayedNoteHeight(note)')
    expect(map).toContain('string.Equals(mode, "Thumbnail", StringComparison.OrdinalIgnoreCase)')
    expect(map).toContain('return 128.0;')
  })

  it('shows a bordered note-content preview on a map marker click and clears it elsewhere',()=>{
    const map=root('app/Windows/NotePaletteWindow.cs')
    expect(map).toContain('ShowMapNotePreview(clickedNoteId')
    expect(map).toContain('BorderBrush = OrangeAccent')
    expect(map).toContain('HideMapNotePreview();')
    expect(root('app/AppController.cs')).toContain('GetPaletteThumbnailContentSnapshot()')
  })

  it('adds a separator plus shape image and browser frame commands',()=>{
    const pc=root('app/Windows/StickyNoteWindow.cs')
    expect(pc).toContain('new WinFormsToolStripMenuItem(UiText.T("付箋のフォント", "Note font"))')
    expect(pc).toContain('CreateWinFormsMenuItem(UiText.T("ブラウザ枠を追加", "Add browser frame"), AddBrowserFrame)')
    expect(pc).toContain('BrowserInlineMode = true')
    expect(pc).toContain('const string initialUrl = "https://www.google.com/";')
  })

  it('keeps browser notes out of the double-size/thumbnail cycle',()=>{
    const pc=root('app/Windows/StickyNoteWindow.cs')
    expect(pc).toContain('if (HasBrowserFrame())')
    expect(pc).toContain('WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;')
    expect(pc).toContain('var saved = HasBrowserFrame() ? StickyDisplayCycleMode.Normal : _startupDisplayCycleMode;')
  })

  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
