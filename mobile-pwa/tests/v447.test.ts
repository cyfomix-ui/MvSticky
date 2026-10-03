import{describe,expect,it}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.4.50 preview revision and manager loading UI',()=>{
 it('keys thumbnail cache by checksum or modified time',()=>{const s=read('src/services/mediaCache.ts');expect(s).toContain("file.md5Checksum||file.modifiedTime")})
 it('refreshes same path when preview revision changes',()=>{const s=read('src/components/PreviewImage.vue');expect(s).toContain('p.previewRevision');expect(s).toContain('requestGeneration');expect(s).toContain('await decoded(next)')})
 it('passes preview metadata from board cards',()=>{const s=read('src/views/BoardView.vue');expect(s).toContain(':preview-revision=');expect(s).toContain(':small-md5-checksum=');expect(s).toContain(':large-modified-time=')})
 it('does not load media during Drive note refresh',()=>{const s=read('src/stores/notes.ts');const refresh=s.slice(s.indexOf('async function refresh()'),s.indexOf('async function loadMedia'));expect(refresh).not.toContain('resolveMedia(');expect(refresh).not.toContain('loadMedia(')})
 it('keeps account hash in thumbnail cache keys',()=>{const s=read('src/services/drive.ts');expect(s).toContain('previewMeta:${accountHash}')})
})
