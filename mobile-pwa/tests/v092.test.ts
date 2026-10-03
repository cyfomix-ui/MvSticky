import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.3.92 quick speech input',()=>{
 it('places speech between text and audio and requests local-first quick speech',()=>{const drawer=read('src/components/BottomDrawer.vue');const textIndex=drawer.indexOf("buildAddRoute('text')"),speechIndex=drawer.indexOf('class="speech-fan-button"'),audioIndex=drawer.indexOf("openNative('audio')");expect(textIndex).toBeGreaterThan(-1);expect(speechIndex).toBeGreaterThan(textIndex);expect(audioIndex).toBeGreaterThan(speechIndex);expect(drawer).toContain("buildAddRoute('text',{speech:true})")})
 it('starts speech recognition automatically from the route request',()=>{const view=read('src/views/MobileAddView.vue');expect(view).toContain("route.query.speech === '1'");expect(view).toContain('startSpeechRecognition()');expect(view).toContain('bodyInput.value?.focus()');expect(view).toContain('speech-rec-button');expect(view).toContain("speechListening?'■':'REC'")})
 it('keeps active versions aligned',()=>{const app=read('../app/AppController.cs');expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`);expect(app).toContain('var welcomeName = GetTrayTooltipText().Replace(" Ver ", " v", StringComparison.Ordinal)')})
})
