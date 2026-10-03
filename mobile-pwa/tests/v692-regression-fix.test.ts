import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')

describe('v0.6.92 v0.6.91 regression fixes',()=>{
 it('keeps capacity projection while separating browser quota from thumbnail limit',()=>{
  const s=read('src/views/CacheManagementView.vue')
  expect(s).toContain('navigator.storage?.estimate')
  expect(s).toContain('storageQuotaBytes')
  expect(s).toContain('projectedFreePercent')
  expect(s).toContain('increasedPercent')
  expect(s).toContain("t('サムネイルキャッシュ','Thumbnail cache')")
 })
 it('never downloads original media merely to fill a missing board thumbnail',()=>{
  const s=read('src/components/PreviewImage.vue')
  expect(s).toContain('notes.loadStoredMedia')
  expect(s).not.toContain('notes.loadMedia')
 })
 it('removes the obsolete CACHE_MISS refresh contract',()=>{
  expect(read('src/services/errors.ts')).not.toContain("'CACHE_MISS'")
  const notes=read('src/stores/notes.ts')
  expect(notes).not.toContain("new AppError('CACHE_MISS'")
  expect(notes).not.toContain('右上のリフレッシュ')
  expect(notes).toContain('ensureContentRootsForTarget')
 })
 it('keeps active versions aligned',()=>{
  const pkg=JSON.parse(read('package.json')) as {version:string}
  expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
  expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
 })
})
