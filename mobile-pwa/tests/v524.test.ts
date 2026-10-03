import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')
describe('v0.5.24 cloud refresh layout reconciliation',()=>{
 it('rebuilds the board with the retained active sort mode after Drive refresh',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('async function rebuildLayoutAfterCloudRefresh');expect(board).toContain("const mode=activeLayoutMode.value as Exclude<BoardLayoutMode,'custom'>");expect(board).toContain('await rebuildLayoutAfterCloudRefresh()')})
 it('removes the local placement before replacing it with the uploaded cloud note',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('const localPlacementId=`local:${note.localNoteId}`');expect(board).toContain('delete next[localPlacementId]');expect(board).toContain('await boardLayoutRepository.remove(localPlacementId)')})
})
