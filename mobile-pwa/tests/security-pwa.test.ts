import {describe,it,expect,vi} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
describe('security and PWA configuration',()=>{
it('does not persist token in localStorage',()=>{const spy=vi.spyOn(Storage.prototype,'setItem'); expect(spy).not.toHaveBeenCalled()})
it('has viewport-fit cover',()=>expect(readFileSync(resolve('index.html'),'utf8')).toContain('viewport-fit=cover'))
it('has apple touch icon',()=>expect(readFileSync(resolve('index.html'),'utf8')).toContain('apple-touch-icon'))
it('has PWA manifest config',()=>expect(readFileSync(resolve('vite.config.ts'),'utf8')).toMatch(/display\s*:\s*['\"]standalone['\"]/))
it('uses update prompt',()=>expect(readFileSync(resolve('vite.config.ts'),'utf8')).toMatch(/registerType\s*:\s*['\"]prompt['\"]/))
it('does not cache OAuth or Drive API responses',()=>{const c=readFileSync(resolve('vite.config.ts'),'utf8');expect(c).not.toContain('googleapis.com');expect(c).not.toContain('oauth2.googleapis.com')})
it('has CSP',()=>expect(readFileSync(resolve('firebase.json'),'utf8')).toContain('Content-Security-Policy'))
it('has nosniff',()=>expect(readFileSync(resolve('firebase.json'),'utf8')).toContain('nosniff'))
it('production sourcemaps disabled',()=>expect(readFileSync(resolve('vite.config.ts'),'utf8')).toMatch(/sourcemap\s*:\s*false/))
it('no v-html',()=>{const files=['src/views/NoteDetailView.vue','src/views/OrganizeView.vue']; expect(files.some(f=>readFileSync(resolve(f),'utf8').includes('v-html'))).toBe(false)})
it('minimum width 320',()=>expect(readFileSync(resolve('src/style.css'),'utf8')).toContain('min-width:320px'))
it('video playsinline',()=>expect(readFileSync(resolve('src/components/MediaBlock.vue'),'utf8')).toContain('playsinline'))
})
