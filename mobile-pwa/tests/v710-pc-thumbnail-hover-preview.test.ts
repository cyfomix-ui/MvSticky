import { expectReleaseVersionsAligned } from './releaseVersionContract'
import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'

const root=(p:string)=>readFileSync(resolve(process.cwd(),'..',p),'utf8').replace(/\s+/g,' ')
const pwa=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')

describe('v0.7.10 PC thumbnail hover preview',()=>{
  it('persists a configurable thumbnail hover scale with a 1.0 default',()=>{
    expect(root('app/Models/AppSettings.cs')).toContain('public double ThumbnailHoverScale { get; set; } = 1.0;')
    expect(root('app/Windows/SettingsWindow.cs')).toContain('サムネイル ホーバー倍率')
    expect(root('app/Windows/SettingsWindow.cs')).toContain('0.25, 4.0')
  })

  it('shows a non-activating preview only from thumbnail mouse hover',()=>{
    const pc=root('app/Windows/StickyNoteWindow.cs')
    expect(pc).toContain('_thumbnailImage.MouseEnter += OnThumbnailMouseEnter;')
    expect(pc).toContain('_thumbnailImage.MouseLeave += OnThumbnailMouseLeave;')
    expect(pc).toContain('_displayCycleMode != StickyDisplayCycleMode.Thumbnail')
    expect(pc).toContain('new ThumbnailHoverPreviewWindow(_thumbnailHoverSnapshot, scale, noteBackground)')
  })

  it('captures the normal body before shrinking and positions preview around the pointer',()=>{
    const pc=root('app/Windows/StickyNoteWindow.cs')
    expect(pc).toContain('_thumbnailHoverSnapshot = CaptureBodyGridBitmapSource();')
    expect(pc).toContain('WinFormsCursor.Position')
    expect(pc).toContain('System.Windows.Forms.Screen.FromPoint(cursor)')
  })

  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
