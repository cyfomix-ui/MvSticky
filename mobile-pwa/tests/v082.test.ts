import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
import pkg from'../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.3.82 source preview and mobile Drive creation',()=>{
 it('renders PWA previews from original note media without desktop capture',()=>{const coordinator=read('../app/Cloud/CloudTransferCoordinator.cs'),renderer=read('../app/Cloud/CloudNotePreviewRenderer.cs');expect(coordinator).toContain('CloudNotePreviewRenderer.TryRender');expect(coordinator).not.toContain('NoteWindowCaptureService.TryCapturePngNoUpscale');expect(renderer).toContain('It never captures pixels from the desktop');expect(renderer).not.toMatch(/CopyFromScreen|BitBlt|PrintWindow|NoteWindowCaptureService/);expect(renderer).toContain('CloudAudioTagImageExtractor.TryExtract');expect(renderer).toContain('CloudVideoFrameExtractor.TryExtract')})
 it('uploads notes and selected native files into the MvSticky Drive structure',()=>{const writer=read('src/services/mobileCloudWriter.ts');for(const value of ["ensureFolder('notes'","ensureFolder('media'","ensureFolder('previews'",'uploadResumable','manifest.json','ApplicationVersion:APP_VERSION'])expect(writer).toContain(value)})
 it('opens device-native pickers and supports local or explicit Drive save',()=>{const view=read('src/views/MobileAddView.vue'),drawer=read('src/components/BottomDrawer.vue');expect(view).toContain('captureMode');expect(view).toContain('chooseDeviceFiles');expect(view).toContain("t('端末に保存','Save to device')");expect(view).toContain("t('キャンセル','Cancel')");expect(drawer).toContain('go(buildAddRoute(kind))');expect(view).not.toContain('quickAutoSaved')})
 it('replaces the drawing add shortcut with direct video capture',()=>{const drawer=read('src/components/BottomDrawer.vue'),view=read('src/views/MobileAddView.vue');expect(drawer).toContain("openNative('video')");expect(view).toContain(':capture="captureMode"');expect(drawer).not.toContain('/add?kind=paint')})
 it('keeps active versions aligned',()=>{expect(pkg.version).toMatch(/^\d+\.\d+\.\d{2}$/);expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)})
})
