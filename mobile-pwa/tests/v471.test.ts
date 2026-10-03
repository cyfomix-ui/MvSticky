import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

const read = (path: string) => readFileSync(resolve(process.cwd(), path), 'utf8')

describe('v0.4.72 add menu labels', () => {
  it('renders add menu labels in translucent black', () => {
    const css = read('src/style.css')
    expect(css).toContain('.add-fan button small')
    expect(css).toContain('color:rgba(0,0,0,.88)')
    expect(css).not.toContain('color:rgba(255,255,255,.88)')
  })
})
