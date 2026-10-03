import{describe,it,expect}from'vitest'
import type{CloudNoteDocument}from'../src/models/cloud'
import{mergeRetainedNotes}from'../src/stores/notes'
const note=(id:string,title=id)=>({NoteId:id,Title:title} as CloudNoteDocument)
describe('v0.4.26 local video clone and cache retention',()=>{
 it('retains a recent upload until Drive confirms the same NoteId',()=>{const recent=new Set(['local']);expect(mergeRetainedNotes([note('local')],[note('drive')],recent).map(x=>x.NoteId)).toEqual(['drive','local'])})
 it('Drive data wins once the uploaded NoteId is present',()=>{const recent=new Set(['same']);expect(mergeRetainedNotes([note('same','local')],[note('same','drive')],recent)).toEqual([note('same','drive')])})
 it('does not retain ordinary stale cache entries',()=>{expect(mergeRetainedNotes([note('stale')],[note('drive')],new Set()).map(x=>x.NoteId)).toEqual(['drive'])})
})
