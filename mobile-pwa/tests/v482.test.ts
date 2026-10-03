import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.4.84 compact account and board behavior',()=>{
 it('opens the Google chooser directly without an intermediate account menu',()=>{const c=read('src/components/AccountToolbar.vue');expect(c).toContain('@click="chooseAccount"');expect(c).not.toContain('keep-like-account-menu');expect(c).not.toContain('前回のアカウントで再接続')})
 it('hides the main drawer while the audio player is visible',()=>{expect(read('src/App.vue')).toContain('!player.visible')})
 it('opens a note-colored media list from the player note title',()=>{const c=read('src/components/AudioControlBar.vue');expect(c).toContain('audio-note-media-popover');expect(c).toContain("player.activeNote?.Color")})
 it('appends new notes to the end',()=>{expect(read('src/stores/localNotes.ts')).toContain('notes.value.push(saved)');expect(read('src/stores/notes.ts')).toContain('notes.value=[...notes.value.filter')})
 it('uses floating labels and reduced corner radii',()=>{const v=read('src/views/MobileAddView.vue'),css=read('src/style.css');expect(v).toContain('floating-input-field');expect(v).toContain('floating-textarea-field');expect(css).toContain('border-radius:7px!important')})
})
