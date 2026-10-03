import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.12 Android board page swipe capture',()=>{
 it('captures horizontal gestures before note pointer capture',()=>{const s=read('src/views/BoardView.vue');expect(s).toContain('@pointerdown.capture="boardPointerDown"');expect(s).toContain('@pointermove.capture="boardPointerMove"');expect(s).toContain('start.consumed=true');expect(s).toContain('cacheBoardPage(currentPage.value)')})
 it('keeps controls out of page gestures',()=>{const s=read('src/views/BoardView.vue');expect(s).toContain("closest('button,a,input,textarea,select,[role=button],.note-longpress-menu')")})
})
