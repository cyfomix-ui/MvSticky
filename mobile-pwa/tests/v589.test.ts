import { describe, it, expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { dirname, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

const testDir = dirname(fileURLToPath(import.meta.url))
const read = (relativePath: string) => readFileSync(resolve(testDir, '..', relativePath), 'utf8')

describe('v0.5.89 first-use reconnect window', () => {
  it('shows a concise reconnect window instead of raw fetch errors', () => {
    const board = read('src/views/BoardView.vue')
    expect(board).toContain('friendlySampleConnectionError')
    expect(board).toContain('sampleConnectionFailed')
    expect(board).toContain('reconnectFirstUse')
    expect(board).toContain("t('再接続','Reconnect')")
    expect(board).not.toContain('{{sampleError}}</p><button class="primary sample-device-copy-button"')
  })

  it('shows foreground spinner and background progress while copying', () => {
    const board = read('src/views/BoardView.vue')
    expect(board).toContain('sample-progress-backdrop')
    expect(board).toContain('sample-spinner-wrap')
    expect(board).toContain('sampleProgressPercent')
  })
})
