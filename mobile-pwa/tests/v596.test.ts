import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.96 sample copy diagnostics',()=>{it('uses archive import diagnostics',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('copySampleDiagnostics');expect(board).toContain('import-sample-pack')})})
