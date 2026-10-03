import{describe,expect,it}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
import pkg from '../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
const board=read('src/views/BoardView.vue')
describe('v0.4.93 local-first test contract',()=>{
 it('does not block the board after local upload',()=>{
  expect(board).toContain('送信完了後も画面全体の再取得・再整列は行わない')
  expect(board).not.toContain('await notes.refresh();await restoreLayout(generation)')
  expect(board).toContain(':local-blob="n.localPreviewBlob"')
 })
 it('removes trash from the board before cloud processing',()=>{
  const remove=board.indexOf('delete next[noteId];placements.value=next')
  const cloud=board.indexOf('await cloudTrash.moveNoteToTrash(note)')
  expect(remove).toBeGreaterThanOrEqual(0)
  expect(cloud).toBeGreaterThan(remove)
  expect(board).toContain('emitTrashState(false,false)')
 })
 it('keeps versions aligned',()=>{
  expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
  expect(board).toContain(`ApplicationVersion:'${pkg.version}'`)
 })
})
