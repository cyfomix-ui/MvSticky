import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const root=resolve(import.meta.dirname,'../..')
const read=(p:string)=>readFileSync(resolve(root,p),'utf8')
describe('historical version test hardening',()=>{
  it('keeps v576-v578 version checks dynamic',()=>{
    for(const file of ['v576.test.ts','v577.test.ts','v578.test.ts']){
      const source=read(`mobile-pwa/tests/${file}`)
      expect(source).not.toMatch(/toBe\(['"]0\.5\.(76|77|78)['"]\)/)
    }
  })
  it('keeps active versions aligned',()=>{
    const version=(JSON.parse(read('mobile-pwa/package.json')) as {version:string}).version
    expect(version).toMatch(/^\d+\.\d+\.\d{2}$/)
    expect(read('MvSticky.csproj')).toContain(`<Version>${version}</Version>`)
    expect(read('tools/SamplePackManager/SamplePackManager.csproj')).toContain(`<Version>${version}</Version>`)
    expect(read('tools/SamplePackManager/Program.cs')).toContain(`v${version}`)
  })
})
