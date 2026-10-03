import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.6.57 mobile note desktop import contracts',()=>{
 it('imports a mobile note using the PC default new-note size instead of remote dimensions',()=>{const app=read('../app/AppController.cs');expect(app).toContain('var width = Math.Clamp(SafeNoteWidth(), 220, 1000)');expect(app).toContain('var height = Math.Clamp(SafeNoteHeight(), 160, 780)');expect(app).toContain('IsUserSized = false')})
 it('keeps imported Drive notes cloud-managed with the desktop sync checkbox enabled',()=>{const app=read('../app/AppController.cs'),sticky=read('../app/Windows/StickyNoteWindow.cs');expect(app).toContain('CloudSyncEnabled = true, CloudSyncState = "Completed"');expect(app).toContain('CloudFileExists = true');expect(sticky).toContain('IsChecked = _note.CloudSyncEnabled');expect(sticky).toContain('cloudSyncCheckBox.Unchecked')})
 it('supports whole-card drag/drop placement from the mobile notes window',()=>{const mobile=read('../app/Windows/NewMobileNotesWindow.cs');expect(mobile).toContain('border.PreviewMouseLeftButtonDown');expect(mobile).toContain('PlaceOnDesktopAsync');expect(mobile).toContain('SystemParameters.MinimumHorizontalDragDistance');expect(mobile).toContain('DragDrop.DoDragDrop')})
 it('removes a placed mobile note immediately from the inbox and cache',()=>{const mobile=read('../app/Windows/NewMobileNotesWindow.cs');expect(mobile).toContain('RemovePlacedNote(note.NoteId)');expect(mobile).toContain('MobileNotesInboxCacheService.Save(remainingCache)');expect(mobile).toContain('placed notes are hidden')})
})
