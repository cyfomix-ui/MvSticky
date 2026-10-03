import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.88 first-use regression alignment',()=>{
 it('keeps the first-use sample gate compatible with the cached-board and Android empty-state contracts',()=>{
  const board=read('src/views/BoardView.vue')
  expect(board).toContain('!samplePromptAvailable')
  expect(board).toContain('first-use-window')
  expect(board).toContain('メディアを展開しています')
  expect(board).toContain('キャンセル')
 })
 it('keeps Android speech transcript assignment through the current helper',()=>{
  const add=read('src/views/MobileAddView.vue')
  expect(add).toContain('const applyRecognizedText = (recognizedText: string) =>')
  expect(add).toContain('body.value = next')
  expect(add).toContain('applyRecognizedText(speechLatestDraft)')
 })
 it('keeps active versions aligned without pinning an older historical test version',()=>{
  const version=(JSON.parse(read('package.json')) as {version:string}).version
  expect(read('../MvSticky.csproj')).toContain(`<Version>${version}</Version>`)
  expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${version}'`)
 })
})
