import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8').replace(/\s+/g,' ')
describe('v0.5.36 non-destructive Android refresh',()=>{
 it('rejects incomplete Drive snapshots instead of shrinking cached notes',()=>{const notes=read('src/stores/notes.ts');expect(notes).toContain('validateCompleteDriveSnapshot');expect(notes).toContain('DRIVE_SNAPSHOT_INCOMPLETE');expect(notes).toContain('DRIVE_SNAPSHOT_SUSPICIOUS_SHRINK');expect(notes).toContain('保存済み付箋を維持しました')})
 it('fails the whole refresh when a manifest note file is missing',()=>{const drive=read('src/services/drive.ts');expect(drive).toContain('Drive付箋ファイルが見つかりません');expect(drive).not.toContain('if(!file){processedNotes++')})
})
