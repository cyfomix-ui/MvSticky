import pkg from '../package.json'
import{describe,it,expect}from'vitest';import{readFileSync}from'node:fs';import{resolve}from'node:path';const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8');
describe('v0.3.64 settings labels and drawer sizing',()=>{
 it('reduces only the main drawer circles to about eighty percent',()=>{const s=read('src/style.css');expect(s).toContain('.drawer-actions button{width:clamp(59px,18.4vw,70px)');expect(s).toContain('.add-fan button{width:clamp(74px,23vw,88px)')});
 it('uses concise settings and main panel labels',()=>{const settings=read('src/views/SettingsView.vue'),drawer=read('src/components/BottomDrawer.vue');for(const label of ['ドライブ同期','ドライブ接続','キャッシュクリア','接続状態','アプリ更新','コピー','端末保存状態'])expect(settings).toContain(label);for(const label of ['検索','付箋配置','Date','Name','Random','Custom'])expect(drawer).toContain(label);expect(settings).not.toContain('<button @click="refreshDiagnostics">再試行</button>')});
 it('returns to the board after a successful Drive sync',()=>{
  const s=read('src/views/SettingsView.vue')
  const start=s.indexOf('async function refreshDrive()')
  const end=s.indexOf('async function disconnectGoogle()',start)
  expect(start).toBeGreaterThanOrEqual(0)
  expect(end).toBeGreaterThan(start)
  const sync=s.slice(start,end)
  const refreshNotes=sync.indexOf('await notes.refresh()')
  const refreshDiagnostics=sync.indexOf('await refreshDiagnostics()')
  const returnBoard=sync.indexOf("await router.push('/board')")
  expect(refreshNotes).toBeGreaterThanOrEqual(0)
  expect(refreshDiagnostics).toBeGreaterThan(refreshNotes)
  expect(returnBoard).toBeGreaterThan(refreshDiagnostics)
 });
 it('uses the current application version for local notes',()=>expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`));
});
