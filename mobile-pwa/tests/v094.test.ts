import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'

const read = (path: string) => readFileSync(resolve(process.cwd(), path), 'utf8')

describe('v0.3.94 persistent drawer and speech editor controls', () => {
  it('shows the main drawer by default and never closes it on a timer or route action', () => {
    const drawer = read('src/components/BottomDrawer.vue')
    expect(drawer).toContain('const open=ref(true)')
    expect(drawer).toContain('function toggleDrawer(){open.value?hide():show()}')
    expect(drawer).toContain('function go(path:string){void router.push(path);collapseMenus()}')
    expect(drawer).not.toContain('setTimeout(close')
    expect(drawer).not.toContain('function arm()')
    expect(drawer).not.toContain('class="drawer-scrim"')
  })

  it('uses the handle to explicitly hide or restore the persistent drawer', () => {
    const drawer = read('src/components/BottomDrawer.vue')
    expect(drawer).toContain('@click="toggleDrawer"')
    expect(drawer).toContain("open?t('下部メニューを隠す','Hide bottom menu')")
    expect(drawer).toContain("t('下部メニューを開く','Open bottom menu')")
  })

  it('uses a compact speech-recognition editor with an in-field REC stop toggle', () => {
    const view = read('src/views/MobileAddView.vue')
    expect(view).toContain("t('音声入力で追加','Add by dictation')")
    expect(view).toContain('v-if="speechInputMode"')
    expect(view).toContain('<template v-else>')
    expect(view).toContain('class="floating-area-label text-body-label"')
    expect(view).toContain('class="speech-rec-button"')
    expect(view).toContain("speechListening?'■':'REC'")
    expect(view).not.toContain('speech-active-panel')
    expect(view).not.toContain('音声認識中です。話した内容を本文へ追加します。')
  })

  it('shows short translucent start and stop overlays at the top of the screen', () => {
    const view = read('src/views/MobileAddView.vue')
    const style = read('src/style.css')
    expect(view).toContain('class="speech-state-overlay"')
    expect(view).toContain("showSpeechOverlay(t('認識開始', 'Recognition started'))")
    expect(view).toContain("showSpeechOverlay(t('認識停止', 'Recognition stopped'))")
    expect(style).toContain('.speech-state-overlay{position:fixed')
    expect(style).toContain('background:rgba(12,17,17,.72)')
  })

  it('keeps the current application version aligned', () => {
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
  })
})
