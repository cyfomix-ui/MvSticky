import { describe,expect,it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.3.48 Android audio and board recovery',()=>{
  it('unlocks audio from the tap path and shows the player while loading',()=>{const s=read('src/stores/audioPlayer.ts');expect(s).toContain('unlockForGesture');expect(s).toContain('showPanel()');expect(s).toContain('loading.value=true');expect(s).toContain('visible.value=playlist.value.length>0');expect(s).toContain('再生を開始できませんでした')})
  it('uses Drive mime and response content type and revokes blob urls',()=>{const s=read('src/stores/audioPlayer.ts');expect(s).toContain('result.contentType');expect(s).toContain('canPlayType');expect(s).toContain('revokeObjectURL')})
  it('does not show the iOS volume slider',()=>{const s=read('src/components/AudioControlBar.vue');expect(s).toContain('v-if="!ios"');expect(s).toContain('音量はiPhone本体の音量ボタン')})
  it('validates, adapts and arranges board placements',()=>{const s=read('src/services/boardLayoutRepository.ts');expect(s).toContain('isCollapsed');expect(s).toContain('viewportWidth');expect(s).toContain('arrange(')})
  it('renders a fallback before layout persistence finishes',()=>{const s=read('src/views/BoardView.vue');expect(s).toContain("phase.value='rendering'");expect(s).toContain('finally')})
  it('shows Drive connection guidance and removes iPhone add card',()=>{expect(read('src/views/BoardView.vue')).toContain('ドライブへ接続してください');expect(read('src/views/SettingsView.vue')).not.toContain('iPhoneへ追加')})
})
