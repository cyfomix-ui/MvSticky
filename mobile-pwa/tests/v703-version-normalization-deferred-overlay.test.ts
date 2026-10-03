import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
import pkg from'../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
const root=(p:string)=>readFileSync(resolve(process.cwd(),'..',p),'utf8')

describe('v0.7.03 version normalization and deferred overlay regression',()=>{
 it('keeps two-digit display patch while normalizing .NET assembly components',()=>{
  expect(pkg.version).toMatch(/^\d+\.\d+\.\d{2}$/)
  const assembly=`${pkg.version.split('.').map(Number).join('.')}.0`
  const project=root('MvSticky.csproj')
  expect(project).toContain(`<Version>${pkg.version}</Version>`)
  expect(project).toContain(`<AssemblyVersion>${assembly}</AssemblyVersion>`)
  expect(project).toContain(`<FileVersion>${assembly}</FileVersion>`)
  expect(project).toContain(`<InformationalVersion>${pkg.version}</InformationalVersion>`)
 })
 it('normalizes the SamplePackManager assembly version too',()=>{
  const assembly=`${pkg.version.split('.').map(Number).join('.')}.0`
  const project=root('tools/SamplePackManager/SamplePackManager.csproj')
  expect(project).toContain(`<Version>${pkg.version}</Version>`)
  expect(project).toContain(`<AssemblyVersion>${assembly}</AssemblyVersion>`)
  expect(project).toContain(`<FileVersion>${assembly}</FileVersion>`)
 })
 it('keeps cloud overlay edits deferred instead of requiring immediate syncExistingNote',()=>{
  const detail=read('src/views/NoteDetailView.vue')
  expect(detail).toContain('queueLocalOverlayDraft')
  expect(detail).toContain('syncOverlayDraft')
  expect(detail).not.toContain('syncExistingNote')
 })
})
