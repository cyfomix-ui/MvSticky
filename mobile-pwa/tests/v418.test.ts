import{describe,it,expect}from'vitest'
import type{CloudNoteDocument}from'../src/models/cloud'
import{mergeRetainedNotes}from'../src/stores/notes'
const note=(id:string)=>({NoteId:id} as CloudNoteDocument)
describe('v0.4.18 board return and transient upload retention',()=>{
 it('preserves only explicit recent uploads while applying Drive snapshot',()=>{const result=mergeRetainedNotes([note('old'),note('pending')],[note('drive')],new Set(['pending']));expect(result.map(x=>x.NoteId)).toEqual(['drive','pending'])})
})
