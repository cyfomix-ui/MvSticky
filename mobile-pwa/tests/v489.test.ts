import {describe,expect,it} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
const settings=read('src/views/SettingsView.vue')
const board=read('src/views/BoardView.vue')
const css=read('src/style.css')
describe('v0.4.89 settings update and empty board polish',()=>{
 it('removes redundant account session buttons from settings',()=>{expect(settings).not.toContain('Googleアカウントを切り替える');expect(settings).not.toContain('この端末で接続を終了')})
 it('checks the hosted version on settings entry and asks before updating',()=>{expect(settings).toContain('checkSettingsUpdate');expect(settings).toContain('fetchRemoteVersion');expect(settings).toContain("t('更新','Update')");expect(settings).toContain("t('キャンセル','Cancel')")})
 it('shows only the requested two-line empty message',()=>{expect(board).toContain('<h2>付箋がありません</h2><p>「＋」で付箋を追加してください</p>');expect(board).not.toContain('右下の「＋」から')})
 it('centers the refresh glyph',()=>{expect(css).toContain('.legacy-refresh-look svg{position:relative;left:-2px}')})
})
