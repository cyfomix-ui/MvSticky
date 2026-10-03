import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.6.02 normalized assembly version tests',()=>{
  it('normalizes display version components for Windows assembly versions',()=>{
    const pkg=JSON.parse(read('package.json')) as {version:string}
    const assemblyVersion=`${pkg.version.split('.').map(Number).join('.')}.0`
    expect(read('../MvSticky.csproj')).toContain(`<AssemblyVersion>${assemblyVersion}</AssemblyVersion>`)
    expect(read('../tools/SamplePackManager/SamplePackManager.csproj')).toContain(`<AssemblyVersion>${assemblyVersion}</AssemblyVersion>`)
  })
  it('keeps historical tests from appending .0 to the display version directly',()=>{
    expect(read('tests/v528.test.ts')).toContain("split('.').map(Number).join('.')")
    const v563=read('tests/v563.test.ts')
    expect(v563).toContain("pkg.version.split('.').map(Number)")
    expect(v563).toContain('`${parts[0]}.${parts[1]}.${parts[2]}.0`')
    expect(read('tests/v528.test.ts')).not.toContain('`${pkg.version}.0`')
    expect(read('tests/v563.test.ts')).not.toContain('`${pkg.version}.0`')
  })
})
