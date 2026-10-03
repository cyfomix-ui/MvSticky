import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.5.52 PC orphan JSON recovery and clean version display',()=>{
  it('hides source revision metadata from PC version captions',()=>{
    const project=read('../MvSticky.csproj')
    const manager=read('../app/Windows/CloudDriveManagerWindow.cs')
    expect(project).toContain('<IncludeSourceRevisionInInformationalVersion>false</IncludeSourceRevisionInInformationalVersion>')
    expect(manager).toContain("version.IndexOf('+')")
    expect(manager).toContain('version[..plus]')
  })
  it('offers an explicit bulk orphan JSON recovery operation without deleting Drive files',()=>{
    const iface=read('../app/Cloud/ICloudTransferService.cs')
    const manager=read('../app/Windows/CloudDriveManagerWindow.cs')
    const service=read('../app/Cloud/GoogleDriveCloudService.cs')
    expect(iface).toContain('RestoreAllOrphanNotesToManifestAsync')
    expect(manager).toContain('孤立JSONを一括復旧')
    expect(service).toContain('RestoreAllOrphanNotesToManifestAsync')
    expect(service).toContain('entries.Add(CreateManifestEntry(note, file))')
    expect(service).toContain('UpsertBytesAsync("manifest.json"')
  })
  it('preserves the current Drive manifest during PC transfer so orphan JSON does not reappear from a reduced local manifest',()=>{
    const service=read('../app/Cloud/GoogleDriveCloudService.cs')
    expect(service).toContain('TryDownloadCurrentManifestJsonAsync')
    expect(service).toContain('currentManifestJson ?? package.ManifestJson')
    expect(service).toContain('BuildCommittedManifestJson(currentManifestJson ?? package.ManifestJson')
  })
})
