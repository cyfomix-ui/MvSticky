import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
import pkg from '../package.json'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.5.63 SamplePackManager project isolation',()=>{
 it('keeps helper tool sources out of the main MvSticky project compile',()=>{const project=read('../MvSticky.csproj');expect(project).toContain('tools\\**');expect(project).toContain('<DefaultItemExcludes>');expect(project).toContain('mobile-pwa\\**')})
 it('keeps the separate SamplePackManager project version aligned',()=>{const managerProject=read('../tools/SamplePackManager/SamplePackManager.csproj'),managerSource=read('../tools/SamplePackManager/Program.cs');const parts=pkg.version.split('.').map(Number),assemblyVersion=`${parts[0]}.${parts[1]}.${parts[2]}.0`;expect(managerProject).toContain(`<Version>${pkg.version}</Version>`);expect(managerProject).toContain(`<AssemblyVersion>${assemblyVersion}</AssemblyVersion>`);expect(managerProject).toContain(`<FileVersion>${assemblyVersion}</FileVersion>`);expect(managerSource).toContain(`MvSticky SamplePack Manager v${pkg.version}`)})
})
