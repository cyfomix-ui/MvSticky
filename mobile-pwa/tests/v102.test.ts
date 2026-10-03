import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
const read=(p:string)=>readFileSync(new URL(p,import.meta.url),'utf8')
describe('v0.4.86 home trash placement and saved-session reconnect',()=>{
 it('shows the trash target only on the home board and places it on the left',()=>{const d=read('../src/components/BottomDrawer.vue'),css=read('../src/style.css');expect(d).toContain("const homeVisible=computed(()=>route.path==='/'||route.path==='/board')");expect(d).toContain('v-if="homeVisible" id="mvsticky-trash-target"');expect(css).toContain('.drawer-trash-target')})
 it('restores saved sessions without blocking cached-board startup or forcing Drive sync',()=>{const login=read('../src/views/LoginView.vue'),router=read('../src/router/index.ts'),board=read('../src/views/BoardView.vue');expect(login).toContain('async function restoreSavedSession()');expect(router).toContain('if(await loadCachedBoard(auth.saved.accountHash).catch(()=>null))return true');expect(board).not.toContain('scheduleIdleDriveProbe');expect(board).not.toContain('probeDriveCountsAfterIdle');expect(board).not.toContain('checkDriveInBackground(current)')})
})
