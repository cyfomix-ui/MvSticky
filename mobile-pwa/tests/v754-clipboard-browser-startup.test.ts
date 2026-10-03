import {describe,it,expect} from 'vitest'
import fs from 'node:fs'
import path from 'node:path'
const root=path.resolve(process.cwd(),'..')
const read=(p:string)=>fs.readFileSync(path.join(root,p),'utf8')

describe('v0.7.54 clipboard and browser startup performance',()=>{
  const app=read('app/AppController.cs')
  const sticky=read('app/Windows/StickyNoteWindow.cs')
  const extensions=read('app/Services/BrowserExtensionRuntimeService.cs')
  it('bounds compatibility clipboard bitmap while retaining PNG data',()=>{
    expect(app).toContain('ClipboardBitmapMaxLongEdge = 1920')
    expect(app).toContain('data.SetData("PNG", pngStream)')
    expect(app).toContain('Clipboard.SetDataObject(data, copy: true)')
  })
  it('warms and throttles initial WebView2 navigation',()=>{
    expect(app).toContain('_ = WebView2EnvironmentService.GetEnvironmentAsync()')
    expect(sticky).toContain('BrowserInitialNavigationGate = new(2, 2)')
    expect(sticky).toContain('BrowserInitialNavigationStagger')
    expect(sticky).toContain('startupPreview')
  })
  it('prepares saved extensions once until reset',()=>{
    expect(extensions).toContain('_profilePreparationCompleted')
    expect(extensions).toContain('_profilePreparationCompleted = false')
  })
})
