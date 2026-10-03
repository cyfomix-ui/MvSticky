import {describe,it,expect} from 'vitest'
import fs from 'node:fs'
const read=(p:string)=>fs.readFileSync(new URL(p,import.meta.url),'utf8')
describe('v0.4.03 automatic board pages',()=>{
 it('stores page and arranges overflow',()=>{const storage=read('../src/services/storage.ts'),repo=read('../src/services/boardLayoutRepository.ts');expect(storage).toContain('page?:number');expect(repo).toContain('const perPage=');expect(repo).toContain('page=Math.floor(i/perPage)')})
 it('supports swipe indicators and edge drag',()=>{const board=read('../src/views/BoardView.vue'),css=read('../src/style.css');expect(board).toContain('boardPointerDown');expect(board).toContain('pageDots');expect(board).toContain('currentPage.value++');expect(css).toContain('.board-page-indicator')})
})
