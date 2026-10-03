import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.92 first-use test boundary fix',()=>{
 it('keeps the first-use window inside the complete empty-state section',()=>{
  const board=read('src/views/BoardView.vue')
  const start=board.indexOf('first-use-window')
  const end=board.indexOf('</section><section v-else class="board-loading"',start)
  expect(start).toBeGreaterThanOrEqual(0)
  expect(end).toBeGreaterThan(start)
  const card=board.slice(start,end)
  expect(card).toContain('サンプルパックをダウンロード')
  expect(card).toContain('ダウンロード済みパックを取り込む')
 })
 it('keeps versions aligned',()=>{
  const version=(JSON.parse(read('package.json')) as {version:string}).version
  expect(read('../MvSticky.csproj')).toContain(`<Version>${version}</Version>`)
  expect(read('../tools/SamplePackManager/SamplePackManager.csproj')).toContain(`<Version>${version}</Version>`)
  expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${version}'`)
 })
})
