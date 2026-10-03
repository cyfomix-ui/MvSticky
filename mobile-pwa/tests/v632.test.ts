import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

const read = (path: string) => readFileSync(resolve(process.cwd(), path), 'utf8')

describe('v0.6.32 WebView2 user data folder', () => {
  it('sets the process-wide WebView2 folder before WPF startup', () => {
    const app = read('../app/App.xaml.cs')
    const configure = app.indexOf('WebView2EnvironmentService.ConfigureProcessUserDataFolder()')
    const baseStartup = app.indexOf('base.OnStartup(e)')
    expect(configure).toBeGreaterThan(-1)
    expect(baseStartup).toBeGreaterThan(configure)
  })

  it('keeps every WebView2 profile under roaming AppData', () => {
    const service = read('../app/Services/WebView2EnvironmentService.cs')
    expect(service).toContain('Environment.SpecialFolder.ApplicationData')
    expect(service).toContain('"WebView2UserData"')
    expect(service).toContain('"WEBVIEW2_USER_DATA_FOLDER"')
    expect(service).toContain('EnvironmentVariableTarget.Process')
    expect(service).toContain('executableName + ".WebView2"')
  })
})
