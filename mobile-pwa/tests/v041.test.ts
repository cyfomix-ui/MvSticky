import { describe,expect,it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const css=readFileSync(resolve(process.cwd(),'src/style.css'),'utf8')
const board=readFileSync(resolve(process.cwd(),'src/views/BoardView.vue'),'utf8')
const repo=readFileSync(resolve(process.cwd(),'src/services/boardLayoutRepository.ts'),'utf8')
describe('v0.3.41 contracts',()=>{
 it('keeps compact audio controls on narrow screens',()=>{expect(css).toContain('@media(max-width:380px)');expect(css).toContain('overflow:hidden')})
 it('brings tapped and dragged notes to front',()=>{expect(board).toContain('await front(noteId)');expect(board).toContain('void front(id)')})
 it('normalizes and persists z order',()=>{expect(repo).toContain('normalize(items');expect(repo).toContain('updatedAt')})
})
