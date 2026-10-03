import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.6.18 manual GitHub sample pack flow',()=>{it('uses browser download and file import without fetching GitHub assets',()=>{const board=read('src/views/BoardView.vue')
  const svc=read('src/services/samplePackArchive.ts')
  expect(board).toContain('サンプルパックをダウンロード')
  expect(board).toContain('ダウンロード済みパックを取り込む')
  expect(board).toContain('importDownloadedSamplePack')
  expect(svc).toContain("anchor.target='_blank'")
  expect(svc).toContain("anchor.rel='noopener noreferrer'")
  expect(svc).not.toContain('fetch(')
  expect(board).not.toContain('fetchGithubReleaseAssetFallback')});it('keeps payload out of Firebase and validates archives',()=>{const deploy=read('Deploy-PWA.ps1'),svc=read('src/services/samplePackArchive.ts');expect(deploy).toContain('mvstickypack');expect(svc).toContain('archiveMaxBytes:300*1024*1024');expect(svc).toContain('expandedMaxBytes:350*1024*1024');expect(svc).toContain('maxEntries:50');expect(svc).toContain('SHA-256が一致しません')})})
