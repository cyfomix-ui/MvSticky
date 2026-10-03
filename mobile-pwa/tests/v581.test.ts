import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.5.81 local and cloud capture modes',()=>{
 it('keeps the current + action local-first and removes implicit cloud capture',()=>{const drawer=read('src/components/BottomDrawer.vue');const css=read('src/style.css');expect(drawer).toContain("type AddMode='local'");expect(drawer).not.toContain("'local'|'cloud'");expect(drawer).not.toContain("toggleAdd('cloud')");expect(drawer).toContain("buildAddRoute('text')");expect(css).toContain('.bottom-drawer.capture-mode-local .dock-add')})
 it('provides explicit local list batch upload and storage state badges',()=>{const settings=read('src/views/SettingsView.vue'),list=read('src/views/LocalSavedListView.vue'),board=read('src/views/BoardView.vue');expect(settings).toContain("router.push('/local-saved')");expect(list).toContain('syncSelected');expect(list).toContain('selectedIds');expect(board).toContain("note.localOnly?'storage-local':'storage-cloud'");expect(board).toContain('ドライブと同期')})
 it('keeps active versions aligned',()=>{expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)})
})
