import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.3.39 mobile shell',()=>{
 it('removes old labelled navigation and provides three icon actions',()=>{const app=read('src/App.vue'),dock=read('src/components/FloatingDock.vue');expect(app).not.toContain('BottomNav');expect(dock).toContain('aria-label="設定"');expect(dock).toContain('aria-label="ホーム"');expect(dock).toContain('aria-label="追加"')})
 it('separates tap, double tap and drag',()=>{const s=read('src/views/BoardView.vue');expect(s).toContain('@click="tap(n.NoteId)"');expect(s).toContain('@dblclick.prevent="dbl(n.NoteId)"');expect(s).toContain('distance>8');expect(s).toContain('suppressTapUntil')})
 it('uses directional swipe and renders only current card with paper edges',()=>{const s=read('src/views/FlipView.vue');expect(s).toContain('Math.abs(dy)>Math.abs(dx)');expect(s).toContain('changeNote');expect(s).toContain('changeFace');expect((s.match(/single-flip-card/g)||[]).length).toBeGreaterThan(0)})
 it('does not preload board media and keeps Drive media access user initiated',()=>{const board=read('src/views/BoardView.vue');expect(board).not.toContain('onMounted(()=>notes.loadMedia');expect(board).not.toContain('onMounted(async()=>{await notes.loadMedia');expect(board).toContain("notes.loadMedia(path,undefined,{userInitiated:true})");expect(board).toContain('new NoteShareService');expect(read('src/components/MediaBlock.vue')).toContain('preload="metadata"')})
 it('deploys an already-built dist without rebuilding or exposing secrets',()=>{const s=read('Deploy-PWA.ps1');expect(s).toContain('Assert-RequiredDistFiles');expect(s).toContain("'firebase' -Arguments @('deploy', '--only', 'hosting'");expect(s).not.toContain("'pnpm'");expect(s).not.toContain('Write-Host $desktopClientSecret')})
})
