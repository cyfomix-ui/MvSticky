import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.5.82 local attachment timestamp type fix',()=>{
  it('uses LocalAttachment.updatedAt when recreating Files for Drive upload',()=>{
    const source=read('src/views/LocalSavedListView.vue')
    expect(source).toContain('lastModified:Date.parse(a.updatedAt)||Date.now()')
    expect(source).not.toContain('lastModified:a.lastModified')
  })
  it('keeps active versions aligned',()=>{
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
    expect(read('../tools/SamplePackManager/SamplePackManager.csproj')).toContain(`<Version>${pkg.version}</Version>`)
  })
})
