import { expectReleaseVersionsAligned } from './releaseVersionContract'
import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.4.98 desktop menu contracts',()=>{
 it('groups tray logs, arrangement and geometry commands',()=>{const s=read('../app/AppController.cs');for(const x of ['ログ表示','付箋整列','全付箋非表示','並べて整列','位置設定','ジオメトリ保存','ジオメトリ呼出'])expect(s).toContain(x)})
 it('keeps the desktop triple click menu compact with current quick-note labels',()=>{const s=read('../app/AppController.cs');const menu=s.slice(s.indexOf('private void ShowDesktopQuickMenu'),s.indexOf('private void CreateQuickClipboardNote'));for(const x of ['クリックボードから新規付箋','矩形指定で新規付箋','付箋を矩形で選択','全付箋非表示','全付箋再表示','最新ジオメトリ整列'])expect(menu).toContain(x);for(const x of ['クイック付箋(Clip)','ウィンド付箋','付箋検索'])expect(menu).not.toContain(x)})
 it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
