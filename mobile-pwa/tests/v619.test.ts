import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.6.19 extraction ETA and local text handling',()=>{
 it('shows extraction wording and an estimated completion time',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('メディアを展開しています');expect(board).toContain('予想展開時刻：');expect(board).toContain('sampleEstimatedTime')})
 it('opens local text in the local editor without routing it through Drive detail loading',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain("(kind==='image'||kind==='text')&&n.localOnly");expect(board).toContain('router.push(`/local-edit/');expect(board).toContain('localTextNote')})
})
