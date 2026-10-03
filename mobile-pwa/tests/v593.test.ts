import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.93 sample diagnostics',()=>{it('keeps concise archive import diagnostics',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('診断情報');expect(board).toContain('パックを開けませんでした');expect(board).toContain('もう一度ファイルを選んでください')})})
