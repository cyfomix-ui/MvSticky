import { describe,it,expect } from 'vitest'
import { readFileSync, existsSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.6.31 Snipping Tool launch contract',()=>{
 it('removes ScreenRecorderLib and the internal recorder service',()=>{expect(read('../MvSticky.csproj')).not.toContain('ScreenRecorderLib');expect(existsSync(resolve(process.cwd(),'../app/Services/ScreenRegionRecordingService.cs'))).toBe(false);expect(existsSync(resolve(process.cwd(),'../app/Windows/QuickVideoRecordingWindow.cs'))).toBe(false)})
 it('uses native region capture and selection without the retired recorder',()=>{const s=read('../app/AppController.cs');expect(s).toContain('クリックボードから新規付箋');expect(s).toContain('矩形指定で新規付箋');expect(s).toContain('付箋を矩形で選択');expect(s).toContain('CreateWindowCaptureNote');expect(s).toContain('new ScreenRegionSelectorForm()');expect(s).not.toContain('CreateQuickVideoNoteAsync')})
})
