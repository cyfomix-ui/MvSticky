import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'

const read = (path: string) => readFileSync(resolve(process.cwd(), path), 'utf8')

describe('desktop note map account groundwork', () => {
  it('keeps the Windows and PWA versions aligned', () => {
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
  })
})
