import { expectReleaseVersionsAligned } from './releaseVersionContract'
import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'

const readRoot=(p:string)=>readFileSync(resolve(process.cwd(),'..',p),'utf8').replace(/\s+/g,' ')
const readPwa=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')

describe('v0.7.09 PC thumbnail autocrop and no inner date overlay',()=>{
  it('captures thumbnail from body grid and autocrops visible content',()=>{
    const pc = readRoot('app/Windows/StickyNoteWindow.cs')
    expect(pc).toContain('CaptureBodyGridBitmapSource()')
    expect(pc).toContain('AutoCropThumbnailBitmap(source) ?? source')
    expect(pc).toContain('private static BitmapSource? AutoCropThumbnailBitmap(BitmapSource source)')
  })

  it('does not render CreatedAt text inside media-focused thumbnail visuals',()=>{
    const pc = readRoot('app/Windows/StickyNoteWindow.cs')
    const snippet = pc.substring(pc.indexOf('private FrameworkElement? CreateMediaFocusedThumbnailVisual'), pc.indexOf('private FrameworkElement? CreateStandaloneThumbnailMediaVisual'))
    expect(snippet).not.toContain('CreatedAt.ToString(')
    expect(snippet).not.toContain('TextBlock')
  })

  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
