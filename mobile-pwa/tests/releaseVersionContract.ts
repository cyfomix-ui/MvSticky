import { expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

// Release tests check one current version across products, never a historical literal.
export function expectReleaseVersionsAligned() {
  const read = (p: string) => readFileSync(resolve(process.cwd(), '..', p), 'utf8')
  const version = JSON.parse(read('mobile-pwa/package.json')).version as string
  expect(version).toMatch(/^\d+\.\d+\.\d+$/)
  const assembly = `${version.split('.').map(Number).join('.')}.0`
  for (const project of ['MvSticky.csproj', 'tools/SamplePackManager/SamplePackManager.csproj']) {
    const text = read(project)
    expect(text).toContain(`<Version>${version}</Version>`)
    expect(text).toContain(`<AssemblyVersion>${assembly}</AssemblyVersion>`)
    expect(text).toContain(`<FileVersion>${assembly}</FileVersion>`)
  }
  expect(read('MvSticky.csproj')).toContain(`<InformationalVersion>${version}</InformationalVersion>`)
  expect(read('mobile-pwa/src/views/BoardView.vue')).toContain(`ApplicationVersion:'${version}'`)
  expect(read('tools/SamplePackManager/Program.cs')).toContain(`v${version}`)
}
