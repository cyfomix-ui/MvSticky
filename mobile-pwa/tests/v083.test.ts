import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
import pkg from'../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.3.83 offscreen preview regression contract',()=>{
 it('verifies behavior instead of an exact comment sentence',()=>{const s=read('tests/v082.test.ts');expect(s).toContain('It never captures pixels from the desktop');expect(s).toContain('CopyFromScreen|BitBlt|PrintWindow|NoteWindowCaptureService')})
 it('keeps original media rendering paths',()=>{const s=read('../app/Cloud/CloudNotePreviewRenderer.cs');expect(s).toContain('CloudAudioTagImageExtractor.TryExtract');expect(s).toContain('CloudVideoFrameExtractor.TryExtract');expect(s).toContain('CloneImage(path)')})
 it('keeps all active versions aligned',()=>{expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)})
})
