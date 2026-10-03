import { describe, it, expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'

const read = (p: string) => readFileSync(resolve(process.cwd(), p), 'utf8')

describe('v0.4.79 badge and transfer-speed integration', () => {
  it('keeps selected media badges together with the Drive transfer panel', () => {
    const add = read('src/views/MobileAddView.vue')
    const css = read('src/style.css')
    const app = read('src/App.vue')
    expect(add).toContain('const previewBadge = computed(() => selectedBadge(previewFile.value))')
    expect(add).toContain('class="selected-preview-badge"')
    expect(css).toContain('.selected-preview-badge,.selected-file-kind')
    expect(css).toContain('.transfer-status-panel')
    expect(app).toContain('TransferStatusPanel')
  })

  it('keeps active versions aligned', () => {
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
  })
})
