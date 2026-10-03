import {describe,expect,it} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.4.07 add screen labels and discard behavior',()=>{
 it('keeps distinct Japanese and English labels for the expanded add screens',()=>{const add=read('src/views/MobileAddView.vue');for(const x of ["text: { icon: '📝'","audio: { icon: '🎙️'","camera: { icon: '📷'","video: { icon: '🎦'"])expect(add).toContain(x)})
 it('removes the device capture description from every add screen',()=>expect(read('src/views/MobileAddView.vue')).not.toContain('端末で取得した内容をMvStickyのドライブへ保存します。'))
 it('returns from discard without forcing Drive synchronization or probing',()=>{const add=read('src/views/MobileAddView.vue'),board=read('src/views/BoardView.vue');expect(add).toContain("sessionStorage.setItem('mvsticky.skip-next-board-sync', '1')");expect(board).toContain("sessionStorage.getItem('mvsticky.skip-next-board-sync')==='1'");expect(board).not.toContain('scheduleIdleDriveProbe');expect(board).not.toContain('if(!skipDriveSync)void checkDriveInBackground(current)')})
})
