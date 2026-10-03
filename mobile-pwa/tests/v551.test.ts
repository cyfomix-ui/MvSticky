import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.5.51 PC Drive orphan action UI contract',()=>{
  it('keeps PC orphan recovery strings and version aligned',()=>{
    const project=read('../MvSticky.csproj')
    const pkg=JSON.parse(read('package.json'))
    const manager=read('../app/Windows/CloudDriveManagerWindow.cs')
    const service=read('../app/Cloud/GoogleDriveCloudService.cs')
    expect(project).toContain(`<Version>${pkg.version}</Version>`)
    expect(project).toContain(`<InformationalVersion>${pkg.version}</InformationalVersion>`)
    expect(manager).toContain('manifestへ復旧')
    expect(manager).toContain('Drive確認')
    expect(service).toContain('RestoreOrphanNoteToManifestAsync')
    expect(service).toContain('IsOrphanJson = !inManifest')
  })
})
