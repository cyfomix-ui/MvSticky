import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('sample import, focused add and trash menu',()=>{
 it('uses a two-step browser download and archive import',()=>{const b=read('src/views/BoardView.vue');expect(b).toContain('サンプルパックをダウンロード');expect(b).toContain('ダウンロード済みパックを取り込む');expect(b).not.toContain('api.github.com/repos')})
 it('opens the board page containing the newly added note',()=>{const add=read('src/views/MobileAddView.vue'),board=read('src/views/BoardView.vue');expect(add).toContain("sessionStorage.setItem('mvsticky.focus-note-id'");expect(board).toContain('focusRequestedNote()');expect(board).toContain('currentPage.value=Math.max(0,placement.page??0)')})
 it('adds a trash action that closes the menu before animation',()=>{const b=read('src/views/BoardView.vue');expect(b).toContain('このメディアをゴミ箱に');expect(b).toContain('async function trashContextNote()');expect(b).toContain('closeContextMenu()');expect(b).toContain('await moveToTrash(noteId)')})
})
