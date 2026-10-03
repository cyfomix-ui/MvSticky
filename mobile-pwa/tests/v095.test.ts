import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'

const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.3.95 icon actions and timed settings behavior',()=>{
  it('uses gray stopped speech state and red active speech state',()=>{
    const css=read('src/style.css')
    expect(css).toContain('.speech-rec-button{background:#555b5d')
    expect(css).toContain('.speech-rec-button.listening{background:#d92525')
  })

  it('automatically closes only the expanded add fan after ten seconds',()=>{
    const drawer=read('src/components/BottomDrawer.vue')
    expect(drawer).toContain('armAddAutoClose')
    expect(drawer).toContain('window.setTimeout(()=>{addOpen.value=false},10000)')
    expect(drawer).toContain("{{addOpen?'×':'＋'}}")
  })

  it('uses Drive-save and trash icons without visible action text',()=>{
    const add=read('src/views/MobileAddView.vue')
    expect(add).toContain('class="primary add-save-button"')
    expect(add).toContain('class="add-discard-button"')
    expect(add).toContain('class="save-cloud"')
    expect(add).toContain(":aria-label=\"saving?t('保存中…','Saving...'):(cloudCaptureMode?t('ドライブへ保存','Save to Drive'):t('端末に保存','Save to device'))\"")
    expect(add).not.toContain(">{{saving?t('保存中…','Saving...'):t('保存','Save')}}</button>")
  })

  it('uses stateful icon controls and returns home after twenty seconds of inactivity',()=>{
    const settings=read('src/views/SettingsView.vue')
    for(const name of ['settings-icon-button connect','settings-icon-button sync','settings-icon-button clear','account-advanced-settings','settings-icon-button update','settings-icon-button copy'])expect(settings).toContain(name)
    expect(settings).not.toContain("t('この端末で接続を終了','End connection on this device')");expect(settings).toContain('activeAction')
    expect(settings).toContain('completedAction')
    expect(settings).toContain("},20000)")
    expect(settings).toContain("void router.replace('/board')")
  })

  it('renders cache state as icon tiles with small captions',()=>{
    const settings=read('src/views/SettingsView.vue')
    expect(settings).toContain('class="cache-status-grid"')
    expect(settings).toContain('class="cache-status-item"')
    expect(settings).toContain("<small>{{t('使用量','Usage')}}</small>")
    expect(settings).toContain('class="cache-icon-actions"')
  })

  it('keeps active versions aligned',()=>{
    expect(pkg.version).toMatch(/^\d+\.\d+\.\d{2}$/)
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
  })
})
