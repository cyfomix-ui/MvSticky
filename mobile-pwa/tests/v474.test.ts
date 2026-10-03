import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.4.75 board page render cache and text previews',()=>{
 it('keeps recently displayed pages mounted with a bounded cache',()=>{const view=read('src/views/BoardView.vue');expect(view).toContain('cachedPages');expect(view).toContain('cachedVisible');expect(view).toContain('slice(-5)');expect(view).toContain('board-note-page-hidden')})
 it('preloads neighboring pages and only hides inactive pages',()=>{const view=read('src/views/BoardView.vue');expect(view).toContain('[target-1,target+1]');expect(view).toContain('isCurrentBoardNote')})
 it('shows title and body excerpt for text notes',()=>{const view=read('src/views/BoardView.vue');const css=read('src/style.css');expect(view).toContain('text-note-excerpt');expect(view).toContain("slice(0,90)");expect(css).toContain('.text-note-excerpt')})
})
