import pkg from '../package.json'
import { describe, it, expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read = (p:string) => readFileSync(resolve(process.cwd(), p), 'utf8')

describe('v0.3.65 version alignment', () => {
  it('uses the current application version for local notes', () =>
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`))
})
