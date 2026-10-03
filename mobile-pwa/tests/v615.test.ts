import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.6.18 archive flow regression',()=>{it('keeps versions aligned',()=>{const v=JSON.parse(read('package.json')).version;expect(read('../MvSticky.csproj')).toContain(`<Version>${v}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${v}'`)});it('uses valid storage free-space arithmetic',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('(estimate.quota - estimate.usage)<500*1024*1024');expect(board).not.toContain('estimate.quota-estimate.usage')})})
