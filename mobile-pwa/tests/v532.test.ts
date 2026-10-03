import { describe,expect,it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')
describe('v0.5.32 Operator playback detection and fallback',()=>{
 it('uses YouTube Player API events to detect playback, errors and autoplay blocking',()=>{const c=read('src/components/SampleMediaLauncher.vue');expect(c).toContain('onStateChange: handleStateChange');expect(c).toContain('onError: event => handlePlayerError(event.data)');expect(c).toContain('onAutoplayBlocked: handleAutoplayBlocked');expect(c).toContain("playbackState.value !== 'playing'")})
 it('tries external YouTube on embed errors and keeps a visible fallback when blocked',()=>{const c=read('src/components/SampleMediaLauncher.vue');expect(c).toContain('openExternalYouTube()');expect(c).toContain('if (!opened)');expect(c).toContain(':class="{ primary: fallbackRequired }"')})
})
