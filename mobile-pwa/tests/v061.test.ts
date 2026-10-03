import pkg from '../package.json'
import {describe,it,expect} from 'vitest';
import {readFileSync} from 'node:fs';
import {resolve} from 'node:path';
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8');
describe('v0.3.61 historical UI contracts',()=>{
  it('keeps the current persistent drawer and icon-only add fan',()=>{const s=read('src/components/BottomDrawer.vue');expect(s).toContain('const open=ref(true)');expect(s).not.toMatch(/setTimeout\(close,\d+\)/);expect(s).not.toContain('function arm()');expect(s).toContain('class="add-fan"');expect(s).toContain("t('テキストを追加','Add text')");expect(s).not.toContain('class="add-subdrawer"')});
  it('keeps cached notes visible during Drive refresh',()=>{const s=read('src/views/BoardView.vue');expect(s).toContain('drive-status-chip');expect(s).toContain('visible.length');expect(s).toContain('refreshDriveWithDiff')});
  it('keeps the legacy official build routed through both independent scripts',()=>{const s=read('../build.ps1');expect(s).toContain('$runPc');expect(s).toContain('$runPwa')});
  it('uses the current application version for local notes',()=>expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`));
});
