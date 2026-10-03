import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')

describe('v0.5.47 version and Drive regression alignment',()=>{
  it('keeps local PWA note ApplicationVersion aligned with package version',()=>{
    const pkg=JSON.parse(readFileSync(resolve(process.cwd(),'package.json'),'utf8')) as {version:string}
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
    const project=read('../MvSticky.csproj')
    expect(project).toContain(`<Version>${pkg.version}</Version>`)
    expect(project).toContain(`<InformationalVersion>${pkg.version}</InformationalVersion>`)
  })
  it('keeps manifest signature and missing JSON safeguards visible to regression tests',()=>{
    const drive=read('src/services/drive.ts')
    expect(drive).toContain('cachedSignature!==remoteSignature')
    expect(drive).toContain('Drive付箋ファイルが見つかりません')
    expect(drive).not.toContain('if(!file){processedNotes++')
  })
})
