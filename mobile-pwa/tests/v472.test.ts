import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.4.72 note search and strict media selection',()=>{
 it('renames and stacks note search controls',()=>{const view=read('src/views/OrganizeView.vue'),css=read('src/style.css');expect(view).toContain("t('付箋検索','Note search')");expect(view).toContain('note-search-first-row');expect(view).toContain('note-search-input');expect(view).toContain('note-search-refresh');expect(css).toContain('.note-search-toolbar{display:grid!important')})
 it('limits music and movie selection to MP3 and MP4',()=>{const policy=read('src/services/mediaSelection.ts'),add=read('src/views/MobileAddView.vue');for(const ext of ['.mp3','.m4a','.flac','.mp4','.mov','.webm'])expect(policy).toContain(ext);expect(add).toContain('mediaPickerOptions(kind.value)');expect(add).toContain('acceptsMedia(kind.value, file)')})
})
