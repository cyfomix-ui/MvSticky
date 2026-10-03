import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.67 sample import overlay',()=>{it('shows progress for archive import',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('sample-busy-overlay');expect(board).toContain('sampleBusy');expect(board).toContain('importDownloadedSamplePack')})})
