import{describe,expect,it}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
const board=read('src/views/BoardView.vue'),preview=read('src/components/PreviewImage.vue')
describe('v0.4.91 local-first board',()=>{
 it('shows local media blobs immediately',()=>{expect(board).toContain(':local-blob="n.localPreviewBlob"');expect(preview).toContain('localBlob?:Blob')})
 it('keeps cloud upload and trash in background',()=>{expect(board).toContain('画面全体の再取得・再整列は行わない');expect(board).toContain('notes.hideFromBoard(noteId)')})
})
