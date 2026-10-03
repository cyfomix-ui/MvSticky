import { expectReleaseVersionsAligned } from './releaseVersionContract'
import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const root=(p:string)=>readFileSync(resolve(process.cwd(),'..',p),'utf8').replace(/\s+/g,' ')
const pwa=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')
describe('v0.7.08 PC double-size media scaling',()=>{
 it('scales effective media dimensions only while double-size mode is active',()=>{
  const pc=root('app/Windows/StickyNoteWindow.cs')
  expect(pc).toContain('GetDisplayCycleMediaScale()')
  expect(pc).toContain('StickyDisplayCycleMode.DoubleSize ? 2.0 : 1.0')
  expect(pc).toContain('block.MediaWidth * GetDisplayCycleMediaScale()')
  expect(pc).toContain('block.MediaHeight * scale')
 })
 it('rerenders media after display-cycle window bounds change',()=>{
  const pc=root('app/Windows/StickyNoteWindow.cs')
  expect(pc).toContain('RefreshDisplayCycleMediaLayout();')
  expect(pc).toContain('Dispatcher.BeginInvoke(DispatcherPriority.Loaded')
  expect(pc).toContain('RenderCards();')
 })
 it('uses native image dimensions to expand image height when room is available',()=>{
  const pc=root('app/Windows/StickyNoteWindow.cs')
  expect(pc).toContain('TryGetBitmapPixelSize(block.Source)')
  expect(pc).toContain('Math.Min(nativeSize.Height, GetAvailableMediaHeight())')
 })
 it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
