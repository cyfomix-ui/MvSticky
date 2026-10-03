import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

const read = (path: string) => readFileSync(resolve(process.cwd(), path), 'utf8')

describe('v0.6.90 deploy exit-code safety', () => {
  it('does not read LASTEXITCODE after invoking SamplePack.ps1', () => {
    const deploy = read('Deploy-PWA.ps1')
    expect(deploy).toContain('& $samplePackScript -Clean')
    expect(deploy).not.toContain('SamplePack.ps1 exited with code $LASTEXITCODE')
    expect(deploy).toContain('Script errors already propagate')
  })

  it('initializes LASTEXITCODE before checking native Firebase commands', () => {
    const deploy = read('Deploy-PWA.ps1')
    expect(deploy).toContain('$global:LASTEXITCODE = 0')
    expect(deploy).toContain('$exitCode = $global:LASTEXITCODE')
    expect(deploy).toContain('if ($exitCode -ne 0)')
  })
})
