import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.6.01 metadata and version normalization',()=>{
  it('declares standard mobile web app capability',()=>{
    expect(read('index.html')).toContain('<meta name="mobile-web-app-capable" content="yes">')
  })
  it('keeps semantic display version and normalized assembly version aligned',()=>{
    const version=JSON.parse(read('package.json')).version
    const assembly=`${version.split('.').map(Number).join('.')}.0`
    const project=read('../MvSticky.csproj')
    expect(project).toContain(`<Version>${version}</Version>`)
    expect(project).toContain(`<AssemblyVersion>${assembly}</AssemblyVersion>`)
    expect(project).toContain(`<FileVersion>${assembly}</FileVersion>`)
  })
})
