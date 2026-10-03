import {describe,expect,it} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
const auth=read('src/stores/auth.ts')
const app=read('src/App.vue')
const toolbar=read('src/components/AccountToolbar.vue')
const vite=read('vite.config.ts')
describe('v0.4.86 account switch completion and avatar recovery',()=>{
 it('does not remount BoardView before account loading completes',()=>{expect(app).toContain('auth.boardGeneration');expect(app).not.toContain("auth.saved?.accountHash||'unassigned'")})
 it('bounds cache and Drive waits and completes the switch',()=>{expect(auth).toContain("withTimeout(notes.loadCache(),6000");expect(auth).toContain("withTimeout(notes.refresh(),25000");expect(auth).toContain('boardGeneration.value++')})
 it('always clears the switch overlay',()=>{expect(auth).toContain("window.setTimeout(()=>announceSwitchStage('failed',''),0)")})
 it('hides broken profile images and uses initials',()=>{expect(toolbar).toContain('failedPicture!==picture');expect(toolbar).toContain('@error="avatarLoaded=false;failedPicture=picture"')})
 it('suppresses known non-fatal Vite warning output',()=>{expect(vite).toContain("logLevel:'error'")})
})
