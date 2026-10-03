import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8').replace(/\s+/g,' ')
describe('Operator sample launcher',()=>{
  it('is always mounted independently from Drive notes',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('<SampleMediaLauncher compact/>');expect(board).not.toContain('SampleMediaLauncher v-if=\"allNotes.length\"')})
  it('uses a small fixed top-left Operator button on iPhone and Android',()=>{const board=read('src/views/BoardView.vue');const component=read('src/components/SampleMediaLauncher.vue');const css=read('src/style.css');expect(component).toContain('>Operator</button>');expect(board).toContain('<div class="board-page-status" aria-label="ページ情報とOperator"><SampleMediaLauncher compact/>');expect(css).toContain('.board-page-status{position:fixed;z-index:1460');expect(css).toContain('left:calc(env(safe-area-inset-left) + 8px)');expect(css).toContain('.sample-media-launcher.compact{position:static');expect(css).toContain('height:22px')})
})
