import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.97 historical test alignment',()=>{it('uses concise two-step sample text',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('GitHubから保存');expect(board).toContain('保存したファイルを選択')})})
