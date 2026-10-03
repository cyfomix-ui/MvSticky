import pkg from '../package.json'
import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.3.62 board overlay and drawer UI',()=>{
  it('keeps cached notes visible without an idle Drive probe',()=>{const s=read('src/views/BoardView.vue');expect(s).toContain("backgroundDriveStatus=ref('')");expect(s).toContain('v-if="backgroundDriveStatus&&visible.length"');expect(s).not.toContain('Drive件数を確認中…');expect(s).not.toContain('scheduleIdleDriveProbe');expect(s).not.toContain('probeDriveCountsAfterIdle')})
  it('keeps drawer actions icon-only with accessible labels and optional tooltips',()=>{const s=read('src/components/BottomDrawer.vue');expect(s).toContain("t('設定','Settings')");expect(s).toContain('class="add-fan"');expect(s).toContain('aria-label');expect(s).toContain('note-tool-strip');expect(s).toContain('<svg viewBox="0 0 24 24"')})
  it('uses enlarged circular drawer buttons in the shared stylesheet',()=>{const s=read('src/style.css');expect(s).toContain('drawer-actions{display:flex');expect(s).toContain('border-radius:50%');expect(s).toContain('font-size:34px');expect(s).toContain('board-loading-card')})
  it('uses the current application version for local notes',()=>expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`))
})
