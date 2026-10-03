import { expectReleaseVersionsAligned } from './releaseVersionContract'
import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'

const readRoot=(p:string)=>readFileSync(resolve(process.cwd(),'..',p),'utf8').replace(/\s+/g,' ')
const readPwa=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')

describe('v0.7.06 PC thumbnail media-focused rendering and restore timing',()=>{
  it('restores persisted display cycle mode after load and content render',()=>{
    const pc = readRoot('app/Windows/StickyNoteWindow.cs')
    expect(pc).toContain('EnsurePersistedDisplayCycleModeRestored')
    expect(pc).toContain('ContentRendered += (_, _) => EnsurePersistedDisplayCycleModeRestored();')
    expect(pc).toContain('Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(InitializeDeferredStartupContent));')
  })

  it('builds a media-focused 128x128 thumbnail instead of only shrinking the full note',()=>{
    const pc = readRoot('app/Windows/StickyNoteWindow.cs')
    expect(pc).toContain('CaptureMediaFocusedThumbnailSnapshot')
    expect(pc).toContain('CreateMediaFocusedThumbnailVisual')
    expect(pc).toContain('CreateStandaloneThumbnailMediaVisual')
    expect(pc).not.toContain('Text = _note.CreatedAt.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture)')
  })

  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
