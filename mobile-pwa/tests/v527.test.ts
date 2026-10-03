import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(file:string)=>readFileSync(resolve(process.cwd(),file),'utf8').replace(/\s+/g,' ')
describe('v0.5.27 Operator top-left placement',()=>{
  it('places Operator inside the always-visible page status row before counters',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('<div class="board-page-status" aria-label="ページ情報とOperator"><SampleMediaLauncher compact/><div v-if="renderable&&pageRangeLabel"');expect(board.indexOf('<SampleMediaLauncher compact/>')).toBeLessThan(board.indexOf('class="board-page-range"'))})
  it('anchors the row to the safe-area left edge and keeps the launcher in normal row flow',()=>{const css=read('src/style.css');expect(css).toContain('left:calc(env(safe-area-inset-left) + 8px)');expect(css).toContain('.sample-media-launcher.compact{position:static')})
})
