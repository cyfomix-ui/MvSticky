import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'

const read = (path: string) => readFileSync(resolve(process.cwd(), path), 'utf8')

describe('v0.3.91 capture typing regression', () => {
  it('accepts formatting differences in the capture computed type', () => {
    const test = read('tests/v085.test.ts')
    expect(test).toContain('computed\\s*<')
    expect(test).not.toContain('toContain(\"computed<')
  })

  it('keeps active versions aligned', () => {
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
  })
})
