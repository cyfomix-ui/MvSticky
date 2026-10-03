import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.86 Android speech transcription repaint',()=>{
 it('uses Android one-shot recognition and applies every result to the Vue model and textarea',()=>{
  const source=read('src/views/MobileAddView.vue')
  expect(source).toContain("recognition.continuous = !/Android/i.test(navigator.userAgent)")
  expect(source).toContain('result[0] ?? result.item?.(0)')
  expect(source).toContain('body.value = next')
  expect(source).toContain('bodyInput.value.value = next')
  expect(source).toContain('applyRecognizedText(speechLatestDraft)')
 })
 it('keeps versions aligned',()=>{
  const version=JSON.parse(read('package.json')).version
  expect(read('../MvSticky.csproj')).toContain(`<Version>${version}</Version>`)
  expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${version}'`)
 })
})
