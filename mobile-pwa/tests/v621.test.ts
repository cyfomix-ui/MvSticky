import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.6.22 local-first policy',()=>{
 it('prioritizes local/import/cache and disables automatic Drive probes',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('directLocalDocuments.value,...importedLocalDocuments.value,...externalSampleNotes.value,...notes.notes');expect(board).not.toContain('scheduleIdleDriveProbe');expect(board).toContain("if(!allNotes.value.length&&navigator.onLine&&auth.authenticated)")})
 it('opens local photos in the local editor without Drive detail loading',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain("(kind==='image'||kind==='text')&&n.localOnly");expect(board).toContain('router.push(`/local-edit/');expect(board).toContain('localImageUrl')})
 it('uses a conservative ETA that can only move earlier',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('sampleImportStartedAt.value+7*60*1000');expect(board).toContain('Math.min(sampleEstimatedFinishAt.value,candidate)')})
 it('renders local text as a regular text card without duplicate preview',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain(`v-if="mainNoteKind(n)!=='text'"`);expect(board).toContain("n.importedFromArchive&&n.kind==='text'?'#fff1a8'")})
})
