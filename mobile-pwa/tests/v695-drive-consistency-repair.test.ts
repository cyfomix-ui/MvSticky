import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
import pkg from'../package.json'
const readPwa=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
const readRoot=(p:string)=>readFileSync(resolve(process.cwd(),'..',p),'utf8')
describe('v0.6.95 Drive manifest/JSON consistency repair',()=>{
 it('keeps missing manifest entries visible and exposes repair action',()=>{
  const service=readRoot('app/Cloud/GoogleDriveCloudService.cs'),window=readRoot('app/Windows/CloudDriveManagerWindow.cs')
  expect(service).toContain('SyncStatus = "MissingJson"')
  expect(window).toContain('Drive整合性を修復')
  expect(window).toContain('CloudManagerSyncState.MissingJson')
 })
 it('backs up manifest and rebuilds it only from valid JSON without deleting media',()=>{
  const service=readRoot('app/Cloud/GoogleDriveCloudService.cs')
  expect(service).toContain('RepairManifestConsistencyAsync')
  expect(service).toContain('manifest-repair-backup-')
  expect(service).toContain('Notes = valid.Values.Select')
  expect(service).toContain('No note/media/preview files are deleted')
 })
 it('commits manifest deletion before moving note files so interrupted deletes cannot create missing JSON references',()=>{
  const service=readRoot('app/Cloud/GoogleDriveCloudService.cs')
  const method=service.slice(service.indexOf('DeleteManagedNoteAsync'),service.indexOf('ListTrashAsync'))
  expect(method.indexOf('RemoveFromManifestAsync')).toBeGreaterThan(-1)
  expect(method.indexOf('MoveByNameAsync')).toBeGreaterThan(-1)
  expect(method.indexOf('RemoveFromManifestAsync')).toBeLessThan(method.indexOf('MoveByNameAsync'))
 })
 it('keeps PWA incomplete-snapshot protection but gives repair guidance',()=>{
  const notes=readPwa('src/stores/notes.ts')
  expect(notes).toContain('DRIVE_SNAPSHOT_INCOMPLETE')
  expect(notes).toContain('repairIncompleteSnapshot')
 })
 it('keeps active versions aligned without pinning the historical release',()=>{
  expect(readRoot('MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
  expect(readPwa('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
 })
})
