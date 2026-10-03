import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'

const read = (path: string) => readFileSync(resolve(process.cwd(), path), 'utf8')

describe('v0.3.67 regression test maintenance', () => {
  it('keeps local-note version aligned with package.json', () => {
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
  })

  it('does not freeze the current version in historical regression tests', () => {
    for (const name of ['v061.test.ts', 'v062.test.ts', 'v063.test.ts', 'v064.test.ts', 'v065.test.ts', 'v066.test.ts']) {
      const source = read(`tests/${name}`)
      expect(source).toContain("import pkg from '../package.json'")
      expect(source).toContain("ApplicationVersion:'${pkg.version}'")
    }
  })

  it('accepts formatted multiline C# redaction calls', () => {
    const source = read('../app/Windows/StructuredLogWindow.cs')
    expect(source).toMatch(/Regex\.Replace\(\s*text,\s*@"\(\?i\)/s)
  })
})
