import{describe,expect,it}from'vitest'
import{readFileSync}from'node:fs'
import{join}from'node:path'
const read=(p:string)=>readFileSync(join(process.cwd(),p),'utf8')
describe('v0.4.56 add media types and search filter',()=>{
 it('adds recording music recording-video and movie icons',()=>{const s=read('src/components/BottomDrawer.vue');for(const x of ['🎙️','🎧','🎦','🎞️',"openNative('music')","openNative('movie')"])expect(s).toContain(x)})
 it('persists source kind through PWA upload',()=>{expect(read('src/services/mobileCloudWriter.ts')).toContain('SourceKind:input.sourceKind');expect(read('src/views/BoardView.vue')).toContain('sourceKind:note.kind')})
 it('filters board search by media type and exposes result action icons',()=>{const s=read('src/views/OrganizeView.vue');expect(s).toContain('mediaFilter');expect(s).toContain('filteredNotes');expect(s).toContain('search-note-kind');expect(s).toContain('🎧');expect(s).toContain('🎞️')})
})
