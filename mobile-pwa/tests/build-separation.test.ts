import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

const read = (path: string) => readFileSync(resolve(process.cwd(), path), 'utf8')

describe('PC and PWA build separation', () => {
  it('keeps BuildPC independent from Node, pnpm, Firebase, and PWA environment files', () => {
    const script = read('../BuildPC.ps1')
    expect(script).toContain("Join-Path $root 'MvSticky.csproj'")
    expect(script).toContain('GoogleDesktopClientId')
    expect(script).toContain('GoogleDesktopClientSecret')
    expect(script).not.toContain('mobile-pwa')
    expect(script).not.toMatch(/\b(node|pnpm|npm|firebase)\b/i)
    expect(script).not.toContain('.env.local')
    expect(script).not.toContain('GoogleWebClientId')
    expect(script).not.toContain('FirebaseProjectId')
  })

  it('keeps BuildPWA independent from dotnet and PC output directories', () => {
    const script = read('../BuildPWA.ps1')
    expect(script).toContain("Join-Path $root 'mobile-pwa'")
    expect(script).toContain("'install', '--frozen-lockfile'")
    expect(script).toContain("'test'")
    expect(script).toContain("'lint'")
    expect(script).toContain("'build'")
    expect(script).not.toContain('MvSticky.csproj')
    expect(script).not.toMatch(/Invoke-Checked[^\n]+dotnet/i)
    expect(script).not.toMatch(/Remove-Item[^\n]+(?:\\|')bin(?:\\|')/i)
    expect(script).not.toMatch(/Remove-Item[^\n]+(?:\\|')obj(?:\\|')/i)
  })

  it('keeps deployment separate from PWA compilation', () => {
    const deploy = read('Deploy-PWA.ps1')
    expect(deploy).toContain('Assert-RequiredDistFiles')
    expect(deploy).toContain("'firebase' -Arguments @('login:list')")
    expect(deploy).toContain("'firebase' -Arguments @('deploy', '--only', 'hosting'")
    expect(deploy).not.toContain("'pnpm'")
    expect(deploy).not.toContain("'dotnet'")
  })

  it('retains the legacy wrapper and deployment guard', () => {
    const wrapper = read('../build.ps1')
    expect(wrapper).toContain('BuildPC.ps1')
    expect(wrapper).toContain('BuildPWA.ps1')
    expect(wrapper).toContain('Deploy-PWA.ps1')
    expect(wrapper).toContain("'-DeployPwaには-OfficialReleaseが必要です。'")
    expect(wrapper).toContain('$deployPwaScript = Join-Path')
    expect(wrapper).toContain("$PSVersionTable.PSEdition -eq 'Core'")
    expect(wrapper).toContain("'-ExecutionPolicy', 'Bypass'")
    expect(wrapper).toContain("'-File', $deployPwaScript")
    expect(wrapper).toContain('& $powerShellHost @deployArguments')
    expect(wrapper).not.toContain('& $deployPwaScript @deployParameters')
    expect(wrapper).not.toMatch(/\$deployPwa\s*=\s*Join-Path/i)
  })
})
