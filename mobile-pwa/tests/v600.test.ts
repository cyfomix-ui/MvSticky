import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.6.00 IndexedDB sample import repair',()=>{it('clamps archive progress and declares mobile capability',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('Math.max(0,Math.min(100,p.percent))');expect(read('vite.config.ts')).toContain("display:'standalone'")})})
