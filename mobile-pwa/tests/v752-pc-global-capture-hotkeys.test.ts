import { expectReleaseVersionsAligned } from './releaseVersionContract'
import { describe, expect, it } from 'vitest'
import fs from 'node:fs'
import path from 'node:path'

const root=path.resolve(__dirname,'../..')
const app=fs.readFileSync(path.join(root,'app/AppController.cs'),'utf8')
const csproj=fs.readFileSync(path.join(root,'MvSticky.csproj'),'utf8')

describe('v0.7.54 PC global capture hotkeys',()=>{
  it('registers Win+Ctrl+X and Win+Ctrl+W',()=>{
    expect(app).toContain('HotKeyRegionCapture')
    expect(app).toContain('HotKeyWindowCapture')
    expect(app).toContain('ModWin | ModControl')
    expect(app).toContain('System.Windows.Forms.Keys.X')
    expect(app).toContain('System.Windows.Forms.Keys.W')
  })
  it('keeps capture images on the clipboard',()=>{
    expect(app).toContain('TrySetPngFileToClipboard(path)')
    expect(app).toContain('data.SetData(System.Windows.DataFormats.Bitmap, clipboardBitmap)'); expect(app).toContain('data.SetData("PNG", pngStream)'); expect(app).toContain('System.Windows.Clipboard.SetDataObject(data, copy: true)')
    expect(app).toContain('copyToClipboard: true')
  })
  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
