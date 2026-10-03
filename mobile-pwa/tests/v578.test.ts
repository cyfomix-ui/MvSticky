import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const root=resolve(import.meta.dirname,'../..')
const read=(p:string)=>readFileSync(resolve(root,p),'utf8')
describe('v0.5.78 historical version regression',()=>{
  it('does not pin v576 or v577 to historical active versions',()=>{
    expect(read('mobile-pwa/tests/v576.test.ts')).toContain('without pinning a historical release number')
    expect(read('mobile-pwa/tests/v577.test.ts')).toContain('without pinning the historical release')
  })
  it('keeps active versions aligned dynamically',()=>{
    const version=(JSON.parse(read('mobile-pwa/package.json')) as {version:string}).version
    expect(read('MvSticky.csproj')).toContain(`<Version>${version}</Version>`)
    expect(read('tools/SamplePackManager/SamplePackManager.csproj')).toContain(`<Version>${version}</Version>`)
    expect(read('tools/SamplePackManager/Program.cs')).toContain(`v${version}`)
  })
})
