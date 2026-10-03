import { describe,expect,it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')
describe('v0.5.30 Operator YouTube mini player',()=>{
 it('mounts a draggable Player API host only after a user action and destroys it on close',()=>{const c=read('src/components/SampleMediaLauncher.vue');expect(c).toContain('v-if="playerOpen"');expect(c).toContain('class="sample-media-youtube-host"');expect(c).toContain('playerVars: { autoplay: 1, playsinline: 1, rel: 0, controls: 1, enablejsapi: 1 }');expect(c).toContain('player?.destroy()');expect(c).toContain('playerOpen.value = false')})
 it('keeps a safe external fallback and a compact Operator control',()=>{const c=read('src/components/SampleMediaLauncher.vue'),css=read('src/style.css');expect(c).toContain("window.open(sampleMedia.watchUrl, '_blank', 'noopener,noreferrer')");expect(css).toContain('.sample-media-operator');expect(css).toContain('height:22px')})
})
