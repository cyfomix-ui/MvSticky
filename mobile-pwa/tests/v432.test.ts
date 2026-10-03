import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.4.32 board range chip and name sort toggle',()=>{
  it('shows the page range chip next to the page indicator',()=>{const board=read('src/views/BoardView.vue'),css=read('src/style.css');expect(board).toContain('board-page-status');expect(board).toContain('board-page-range');expect(board).toContain('pageRangeLabel');expect(css).toContain('.board-page-range')})
  it('toggles name sorting and persists the descending flag',()=>{const board=read('src/views/BoardView.vue'),storage=read('src/services/storage.ts');expect(board).toContain('nameDescending');expect(board).toContain("if(mode==='name')");expect(storage).toContain('saveBoardNameDescending');expect(storage).toContain('loadBoardNameDescending')})
  it('keeps versions aligned',()=>{expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)})
})
