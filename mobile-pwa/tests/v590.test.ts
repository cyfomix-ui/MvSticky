import { describe, it, expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { dirname, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

const testDir = dirname(fileURLToPath(import.meta.url))
const read = (relativePath: string) => readFileSync(resolve(testDir, '..', relativePath), 'utf8')

describe('v0.5.90 v589 test path fix', () => {
  it('uses an explicit resolved path instead of URL interpolation', () => {
    const test = read('tests/v589.test.ts')
    expect(test).toContain("resolve(testDir, '..', relativePath)")
    expect(test).not.toContain('new URL(`../${p}`')
  })

  it('keeps versions aligned', () => {
    const version = JSON.parse(read('package.json')).version
    expect(read('../MvSticky.csproj')).toContain(`<Version>${version}</Version>`)
    expect(read('../tools/SamplePackManager/SamplePackManager.csproj')).toContain(`<Version>${version}</Version>`)
  })
})
