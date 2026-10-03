import { describe,it,expect } from 'vitest'
import {readFileSync} from'node:fs'
import {resolve} from'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.3.93 microphone permission recovery',()=>{
 it('allows same-origin microphone access in Firebase Hosting',()=>{const f=read('firebase.json');expect(f).toContain('microphone=(self)');expect(f).not.toContain('microphone=()')})
 it('requests microphone permission directly from the speech button gesture',()=>{const drawer=read('src/components/BottomDrawer.vue'),view=read('src/views/MobileAddView.vue');expect(drawer).toContain("buildAddRoute('text',{speech:true})");expect(view).toContain('const permission = await requestMicrophonePermission()');expect(view).toContain('startSpeechRecognition()')})
 it('uses getUserMedia only for permission and immediately releases tracks',()=>{const p=read('src/services/microphonePermission.ts');expect(p).toContain('getUserMedia({ audio: true, video: false })');expect(p).toContain('for (const track of stream.getTracks()) track.stop()')})
 it('preflights permission before SpeechRecognition',()=>{const v=read('src/views/MobileAddView.vue');expect(v.indexOf('const permission = await requestMicrophonePermission()')).toBeGreaterThan(-1);expect(v.indexOf('recognition.start()')).toBeGreaterThan(v.indexOf('const permission = await requestMicrophonePermission()'))})
})
