import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

const read = (path: string) => readFileSync(resolve(process.cwd(), path), 'utf8')

describe('v0.5.46 Windows canonical root creation compile fix', () => {
  it('uses the existing EnsureFolderAsync helper instead of an undefined CreateFolderAsync call', () => {
    const source = read('../app/Cloud/GoogleDriveCloudService.cs')
    expect(source).toContain('EnsureFolderAsync("MvSticky", "appDataFolder", accessToken, ct)')
    expect(source).not.toContain('CreateFolderAsync("MvSticky", "appDataFolder"')
  })

  it('keeps package and project versions aligned dynamically', () => {
    const pkg = JSON.parse(read('package.json')) as { version: string }
    const project = read('../MvSticky.csproj')
    expect(project).toContain(`<Version>${pkg.version}</Version>`)
    expect(project).toContain(`<InformationalVersion>${pkg.version}</InformationalVersion>`)
  })
})
