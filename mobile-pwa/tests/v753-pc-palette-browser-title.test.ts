import { expectReleaseVersionsAligned } from './releaseVersionContract'
import { describe, expect, it } from 'vitest'
import fs from 'node:fs'
import path from 'node:path'

const root=path.resolve(__dirname,'../..')
const read=(p:string)=>fs.readFileSync(path.join(root,p),'utf8')

describe('v0.7.54 PC note map browser titles',()=>{
  it('prefers browser page/window titles in the palette list',()=>{
    const src=read('app/Windows/NotePaletteWindow.cs')
    expect(src).toContain('GetBrowserDisplayTitle(note)')
    expect(src).toContain('x.Type == NoteBlockType.Url')
    expect(src).toContain('x.Type == NoteBlockType.Image && !string.IsNullOrWhiteSpace(x.LinkUrl)')
  })
  it('captures WebView2 DocumentTitle after navigation',()=>{
    const src=read('app/Windows/StickyNoteWindow.cs')
    expect(src).toContain('CaptureCurrentBrowserPageTitle(block, browser)')
    expect(src).toContain('DocumentTitle?.Trim()')
  })
  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
