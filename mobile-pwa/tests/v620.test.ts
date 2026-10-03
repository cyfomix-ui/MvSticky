import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.6.20 extraction label regression alignment',()=>{it('uses the current extraction title and keeps ETA/local text handling',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('メディアを展開しています');expect(board).toContain('予想展開時刻：');expect(board).toContain("(kind==='image'||kind==='text')&&n.localOnly");expect(board).toContain('router.push(`/local-edit/')})})
