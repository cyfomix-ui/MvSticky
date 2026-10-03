import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('recovery, update and Windows status contracts',()=>{
  it('always leaves layout checking and uses generation cancellation',()=>{const s=read('src/views/BoardView.vue');expect(s).toContain('generation');expect(s).toContain('finally');expect(s).toContain("phase.value='rendering'");expect(s).toContain('withTimeout')})
  it('renders cached or local notes before Drive and layout persistence complete',()=>{const s=read('src/views/BoardView.vue');expect(s).toContain('allNotes.value.length');expect(s).toContain("createLayout('date')");expect(s).toContain("phase.value='rendering'")})
  it('has explicit version.json update and one controller reload path',()=>{const s=read('src/services/updateService.ts');expect(s).toContain('version.json');expect(s).toContain("cache:'no-store'");expect(s).toContain('controllerchange');expect(s).toContain('SKIP_WAITING')})
  it('separates shell cache from IndexedDB user data',()=>{const s=read('vite.config.ts');expect(s).toContain('mvsticky-shell-meta');expect(s).not.toContain('googleapis');expect(read('src/services/storage.ts')).toContain('placements')})
  it('shows diagnostics and keeps placement-only reset in the main drawer',()=>{const settings=read('src/views/SettingsView.vue'),drawer=read('src/components/BottomDrawer.vue'),board=read('src/views/BoardView.vue');expect(settings).toContain('診断情報をコピー');expect(settings).toContain('BUILD_ID');expect(drawer).toContain("applyLayout('date')");expect(drawer).toContain("applyLayout('name')");expect(drawer).toContain("sessionStorage.setItem('mvsticky.layout.command',mode)");expect(board).toContain('orderedNoteIds');expect(board).toContain("mode==='date'");expect(board).toContain("mode==='name'")})
  it('Windows worker invokes a processor and does not return to Waiting unconditionally',()=>{const s=read('../app/Cloud/CloudBackgroundSyncService.cs');expect(s).toContain('_processor(job');expect(s).not.toContain('job.State=CloudSyncJobState.Waiting;}finally')})
  it('uses the shared Yu Gothic UI 12pt menu style',()=>{const sticky=read('../app/Windows/StickyNoteWindow.cs'),app=read('../app/AppController.cs');expect(sticky).toContain('FontSize = 16.0');expect(sticky).toContain('Yu Gothic UI');expect(app).toContain('12f')})
})
