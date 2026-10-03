import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
import pkg from '../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')
describe('v0.7.02 deferred cloud overlay editing',()=>{
 it('stores cloud overlay edits locally instead of uploading every shape',()=>{const d=read('src/views/NoteDetailView.vue'),s=read('src/services/storage.ts');expect(d).toContain('saveCloudOverlayDraft');expect(d).toContain('queueLocalOverlayDraft');expect(d).not.toContain('function saveCloudOverlays');expect(s).toContain('CloudOverlayDraft')})
 it('syncs once when shape editing is finished and preserves offline drafts',()=>{const d=read('src/views/NoteDetailView.vue');expect(d).toContain('flushOverlayDraft');expect(d).toContain('await flushOverlayDraft()');expect(d).toContain('オフラインのため図形編集は端末に保存したままです')})
 it('prevents selecting existing overlays while a drawing tool is active',()=>{const d=read('src/views/NoteDetailView.vue'),c=read('src/components/OverlayLayer.vue'),css=read('src/style.css');expect(d).toContain(':selection-disabled="Boolean(pendingShape)"');expect(c).toContain('props.selectionDisabled');expect(css).toContain('.pwa-overlay-layer.selection-disabled .pwa-overlay-object')})
 it('creates a new Drive note instead of overwriting when remote changed',()=>{const w=read('src/services/mobileCloudWriter.ts');expect(w).toContain('syncOverlayDraft');expect(w).toContain('remoteTime>baseTime');expect(w).toContain('PWAOverlayConflictCopy');expect(w).toContain('conflictCopy:true')})
 it('keeps two-digit patch version contract',()=>{expect(pkg.version).toMatch(/^\d+\.\d+\.\d{2}$/);expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)})
})
