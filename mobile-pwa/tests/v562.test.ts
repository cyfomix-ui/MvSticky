import { validatePublicSamplePack } from '../src/services/samplePackArchive'
import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.62+ sample pack import',()=>{it('aligns the historical sample contract with the archive flow',()=>{const board=read('src/views/BoardView.vue')
  const svc=read('src/services/samplePackArchive.ts')
  expect(board).toContain('サンプルパックをダウンロード')
  expect(board).toContain('ダウンロード済みパックを取り込む')
  expect(board).toContain('importDownloadedSamplePack')
  expect(svc).toContain("anchor.target='_blank'")
  expect(svc).toContain("anchor.rel='noopener noreferrer'")
  expect(svc).not.toContain('fetch(')
  expect(board).not.toContain('fetchGithubReleaseAssetFallback')
  const pack=JSON.parse(read('public/samples/mvsticky-demo-music-pack-001/sample-pack.json')); expect(validatePublicSamplePack(pack)).toBe(pack)
 })})
