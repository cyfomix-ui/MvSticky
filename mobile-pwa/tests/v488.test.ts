import {describe,expect,it} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
const board=read('src/views/BoardView.vue')
const toolbar=read('src/components/AccountToolbar.vue')
const firebase=read('firebase.json')
describe('v0.4.88 empty account and profile avatar',()=>{
 it('shows a clear empty board instead of placement reset',()=>{expect(board).toContain('付箋がありません');expect(board).toContain('「＋」で付箋を追加してください');expect(board).toContain("allNotes.length&&(phase==='error'||phase==='ready')")})
 it('allows Google profile image hosts in CSP',()=>{expect(firebase).toContain('https://*.googleusercontent.com');expect(firebase).toContain('https://*.ggpht.com')})
 it('uses userinfo picture with initial fallback',()=>{expect(toolbar).toContain('profile.value?.picture');expect(toolbar).toContain('@error="avatarLoaded=false;failedPicture=picture"');expect(toolbar).toContain('v-if="!avatarLoaded"')})
})
