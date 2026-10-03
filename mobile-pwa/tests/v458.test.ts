import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
const read=(p:string)=>readFileSync(new URL('../'+p,import.meta.url),'utf8')
describe('v0.4.59 targeted Drive refresh',()=>{
 it('does not reload the full manager after a target operation',()=>{const s=read('../app/Windows/CloudDriveManagerWindow.cs');expect(s).not.toContain('ReloadAfterBusy');expect(s).toContain('対象付箋を確認しました')})
 it('logs transfer origin and note id',()=>{const s=read('../app/AppController.cs');expect(s).toContain('Origin={origin}; NoteId={noteId:D}; Force={force}');expect(s).toContain('SkippedUnchanged')})
})
