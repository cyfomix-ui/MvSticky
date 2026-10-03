import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.3.42 reconnect and refresh',()=>{
 it('shows reconnect only while unauthenticated',()=>{const s=read('src/views/SettingsView.vue');expect(s).toMatch(/Google(?:へ再ログイン)|ドライブ接続/);expect(s).toContain('v-if="!auth.authenticated"');expect(s).toContain('auth.ensureConnected(true)')})
 it('does not persist access token',()=>{const s=read('src/stores/auth.ts');expect(s).not.toMatch(/localStorage\.setItem\([^)]*accessToken/i);expect(s).not.toMatch(/putValue\([^)]*accessToken/i)})
 it('provides full screen pull refresh and drive refresh',()=>{const a=read('src/App.vue'),p=read('src/components/PullToRefresh.vue');expect(a).toContain('<PullToRefresh');expect(a).toContain('await notes.refresh()');expect(p).toContain('startY <= 110');expect(p).toContain('distance.value>=threshold');expect(p).toContain('e.preventDefault()')})
 it('ignores interactive controls',()=>{const p=read('src/components/PullToRefresh.vue');for(const value of ['button','input','.audio-control-bar','[data-draggable-note]'])expect(p).toContain(value)})
 it('saves state before service worker update',()=>{const app=read('src/App.vue'),svc=read('src/services/updateService.ts');expect(app).toContain('saveSessionState');expect(app).toContain('checkAndApplyUpdate');expect(svc).toContain('SKIP_WAITING');expect(svc).toContain('controllerchange')})
 it('has a complete close player action',()=>{const s=read('src/stores/audioPlayer.ts');expect(s).toContain('function closePlayer');expect(s).toMatch(/playlist\.value\s*=\s*\[\]/);expect(s).toMatch(/index\.value\s*=\s*-1/);expect(s).toMatch(/noteId\.value\s*=\s*''/);expect(s).toMatch(/visible\.value\s*=\s*false/);expect(s).toContain('releaseUrl()')})
 it('renders accessible red close button',()=>{const s=read('src/components/AudioControlBar.vue');expect(s).toContain('class="audio-close"');expect(s).toContain("t('プレイヤーを閉じる','Close player')");expect(s).toContain('player.closePlayer()')})
 it('supports safe area and reduced motion',()=>{const s=read('src/style.css');expect(s).toContain('safe-area-inset-top');expect(s).toContain('prefers-reduced-motion');expect(s).toContain('.audio-close')})
})
