import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'

const read = (path: string) => readFileSync(resolve(process.cwd(), path), 'utf8')

describe('v0.4.97 version regression', () => {
  it('does not pin the historical v0.4.94 package version', () => {
    const legacyTest = read('tests/v493.test.ts')
    expect(legacyTest).not.toContain('\"version\": \"0.4.94\"')
    expect(legacyTest).toContain('pkg.version')
  })

  it('keeps the current package and Windows project versions aligned', () => {
    expect(pkg.version).toMatch(/^\d+\.\d+\.\d{2}$/)
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
  })
})
