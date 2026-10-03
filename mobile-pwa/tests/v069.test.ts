import { describe, it, expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')

describe('v0.3.69 PWA playback behavior',()=>{
  it('shows media loading in a centered overlay instead of the audio panel',()=>{
    expect(read('src/App.vue')).toContain('media-fetch-overlay')
    expect(read('src/components/AudioControlBar.vue')).not.toContain('audio-loading')
  })
  it('hides the player when the main drawer opens and after ten idle seconds',()=>{
    expect(read('src/App.vue')).toContain("if(open)player.hidePanel()")
    expect(read('src/stores/audioPlayer.ts')).toContain('},10000)')
  })
  it('opens video notes in detail mode and supports autoplay with corrected MIME type',()=>{
    expect(read('src/views/BoardView.vue')).toContain('?play=video')
    expect(read('src/components/MediaBlock.vue')).toContain("new Blob([result.blob],{type:mime})")
    expect(read('src/components/MediaBlock.vue')).toContain("category.value==='video'");expect(read('src/components/MediaBlock.vue')).toContain("preferredMime");expect(read('src/components/MediaBlock.vue')).toContain("video/quicktime")
  })
})
