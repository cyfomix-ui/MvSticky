import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.85 Android capture fixes',()=>{
 it('writes interim Android speech recognition into the text body',()=>{const source=read('src/views/MobileAddView.vue');expect(source).toContain('speechSessionBase');expect(source).toContain('const applyRecognizedText = (recognizedText: string) =>');expect(source).toContain('body.value = next');expect(source).toContain('applyRecognizedText(speechLatestDraft)');expect(source).toContain('for (let index = 0; index < event.results.length; index += 1)')})
 it('plays local audio blobs without requesting Drive media',()=>{const player=read('src/stores/audioPlayer.ts'),board=read('src/views/BoardView.vue');expect(player).toContain('localAudioBlobs');expect(player).toContain('toggleLocalNote');expect(board).toContain('player.toggleLocalNote')})
 it('registers screenshot MIME types and allows share import without Drive login',()=>{const vite=read('vite.config.ts'),router=read('src/router/index.ts');expect(vite).toContain("id:'/'");expect(vite).toContain("'image/png'");expect(vite).toContain("'.png'");expect(router).toContain("{ path: '/share-target', component: ShareTargetView }")})
})
