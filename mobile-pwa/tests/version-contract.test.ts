import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { APP_VERSION } from '../src/version'
import pkg from '../package.json'

const read = (path: string) => readFileSync(resolve(process.cwd(), path), 'utf8')

describe('version contract', () => {
  it('keeps the PWA package and displayed version aligned', () => {
    expect(APP_VERSION).toBe(pkg.version)
  })

  it('keeps the Windows project version aligned with the PWA', () => {
    const project = read('../MvSticky.csproj')
    const assemblyVersion = `${pkg.version.split('.').map(Number).join('.')}.0`
    expect(project).toContain(`<Version>${pkg.version}</Version>`)
    expect(project).toContain(`<AssemblyVersion>${assemblyVersion}</AssemblyVersion>`)
    expect(project).toContain(`<FileVersion>${assemblyVersion}</FileVersion>`)
    expect(project).toContain(`<InformationalVersion>${pkg.version}</InformationalVersion>`)
  })

  it('shows the current PWA version in settings and login', () => {
    expect(read('src/views/SettingsView.vue')).toContain('APP_DISPLAY_NAME')
    expect(read('src/views/LoginView.vue')).toContain('APP_DISPLAY_NAME')
  })
})
