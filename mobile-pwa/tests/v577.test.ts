import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.77 cache miss regression updated by v0.6.91',()=>{
  it('does not convert a missing device copy into the obsolete CACHE_MISS refresh flow',()=>{
    const errors=read('src/services/errors.ts')
    const notes=read('src/stores/notes.ts')
    expect(errors).not.toContain("'CACHE_MISS'")
    expect(notes).not.toContain("new AppError('CACHE_MISS'")
    expect(notes).toContain('ensureContentRootsForTarget')
    expect(notes).toContain('reader.resolveMedia')
    expect(notes).not.toContain('右上のリフレッシュ')
  })
  it('keeps active versions aligned without pinning the historical release',()=>{
    const version=(JSON.parse(read('package.json')) as {version:string}).version
    expect(read('../MvSticky.csproj')).toContain(`<Version>${version}</Version>`)
    expect(read('../tools/SamplePackManager/SamplePackManager.csproj')).toContain(`<Version>${version}</Version>`)
    expect(read('../tools/SamplePackManager/Program.cs')).toContain(`v${version}`)
  })
})
