import {describe,it,expect} from 'vitest'
import fs from 'node:fs'
const read=(p:string)=>fs.readFileSync(new URL(p,import.meta.url),'utf8')
describe('v0.4.05 Windows mobile note inbox',()=>{
  it('marks newly created PWA notes with a source client',()=>expect(read('../src/services/mobileCloudWriter.ts')).toContain("SourceClient:'PWA'"))
  it('keeps the import implementation but removes the duplicate tray and Drive-manager entry points',()=>{const app=read('../../app/AppController.cs');const drive=read('../../app/Windows/CloudDriveManagerWindow.cs');expect(app).not.toContain('新規スマホ付箋');expect(drive).not.toContain('新規スマホ付箋を開く');expect(app.match(/UiText\.T\("ドライブ管理"/g)?.length??0).toBe(1);expect(app.indexOf('ドライブ管理')).toBeLessThan(app.indexOf('接続管理'));expect(app.indexOf('接続管理')).toBeLessThan(app.indexOf('ログ表示'));expect(app).toContain('UiText.T("転送", "Transfer")');expect(app).toContain('UiText.T("動作", "Activity")');expect(app).toContain('ImportMobileNoteAtAsync')})
  it('provides a thumbnail drag placement window',()=>{const w=read('../../app/Windows/NewMobileNotesWindow.cs');expect(w).toContain('DragDrop.DoDragDrop');expect(w).toContain('MvSticky.MobileNote')})
})
