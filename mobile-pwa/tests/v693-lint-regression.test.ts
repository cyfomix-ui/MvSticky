import{describe,expect,it}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
import pkg from'../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.6.93 PWA lint regression fixes',()=>{
 it('declares the non-blocking device storage notice used by MediaGestureViewer',()=>{const s=read('src/components/MediaGestureViewer.vue');expect(s).toContain("storageNotice=ref('')");expect(s).toContain('result.storageWarning')})
 it('uses the MediaStorageClass thumbnail-cache discriminator',()=>{const s=read('src/services/mediaCache.ts');expect(s).toContain("storageClass==='thumbnail-cache'||await canPersist(expected)");expect(s).not.toContain("storageClass==='thumbnail'||await canPersist(expected)")})
 it('imports the shared cloud visual function in BoardView with a typed media callback',()=>{const s=read('src/views/BoardView.vue');expect(s).toContain('shareCloudNoteVisual');expect(s).toContain('(path:string)=>notes.loadMedia(path')})
 it('keeps active versions aligned',()=>{expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)})
})
