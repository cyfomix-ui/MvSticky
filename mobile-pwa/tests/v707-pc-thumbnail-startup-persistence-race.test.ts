import { expectReleaseVersionsAligned } from './releaseVersionContract'
import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'

const root=(p:string)=>readFileSync(resolve(process.cwd(),'..',p),'utf8')

describe('v0.7.07 PC thumbnail startup persistence race',()=>{
  it('snapshots the loaded display mode before WPF startup events can flush the model',()=>{
    const w=root('app/Windows/StickyNoteWindow.cs')
    expect(w).toContain('private readonly StickyDisplayCycleMode _startupDisplayCycleMode;')
    expect(w).toContain('_startupDisplayCycleMode = ParseDisplayCycleMode(note.DisplayCycleMode);')
    expect(w).toContain('var saved = HasBrowserFrame() ? StickyDisplayCycleMode.Normal : _startupDisplayCycleMode;')
  })

  it('does not let startup FlushToModel downgrade Thumbnail to Normal before deferred restore',()=>{
    const w=root('app/Windows/StickyNoteWindow.cs')
    expect(w).toContain('!_displayCycleRestoreApplied && _startupDisplayCycleMode != StickyDisplayCycleMode.Normal')
    expect(w).toContain('? _startupDisplayCycleMode.ToString()')
    expect(w).toContain(': _displayCycleMode.ToString();')
  })

  it('marks a real user display-cycle change as authoritative',()=>{
    const w=root('app/Windows/StickyNoteWindow.cs')
    const start=w.indexOf('private void ApplyDisplayCycleMode')
    const end=w.indexOf('private void ApplyTransientWindowBounds',start)
    expect(w.slice(start,end)).toContain('_displayCycleRestoreApplied = true;')
  })

  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
