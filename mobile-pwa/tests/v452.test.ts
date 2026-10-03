import{describe,expect,it}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.4.56 manual sync, tray order and fullscreen escape',()=>{
 it('does not enqueue unfinished notes or start periodic Drive sync at startup',()=>{const app=read('../app/AppController.cs');expect(app).toContain('StartManualOnly');expect(app).not.toContain('foreach (var pendingNote in _notes.Where');const svc=read('../app/Cloud/CloudBackgroundSyncService.cs');expect(svc).toContain('StartManualOnly');expect(svc).toContain('ProcessAsync(note.Id)')})
 it('orders Drive commands and removes desktop context menu entries',()=>{const app=read('../app/AppController.cs');expect(app).toContain('ドライブ管理');expect(app.indexOf('ドライブ管理')).toBeLessThan(app.indexOf('接続管理'));expect(app.indexOf('接続管理')).toBeLessThan(app.indexOf('ログ表示'));expect(app.indexOf('ログ表示')).toBeLessThan(app.indexOf('UiText.T("転送", "Transfer")'));expect(app.indexOf('UiText.T("転送", "Transfer")')).toBeLessThan(app.indexOf('UiText.T("動作", "Activity")'));expect(app).toContain('Localフォルダを開く');expect(app).not.toContain('デスクトップ右クリックに『新規付箋』を追加');expect(app).not.toContain('デスクトップ右クリックから削除')})
 it('keeps disabled Drive manager controls readable',()=>{const w=read('../app/Windows/CloudDriveManagerWindow.cs');expect(w).toContain('Color.FromRgb(96, 101, 109)');expect(w).toContain('Control.ForegroundProperty, Brushes.Black');expect(w).toContain('UIElement.IsEnabledProperty')})
 it('provides a visible fullscreen escape on Android and iOS pseudo fullscreen',()=>{const v=read('src/components/MediaGestureViewer.vue');expect(v).toContain('pseudoFullscreen');expect(v).toContain('fullscreen-exit-button');expect(v).toContain("t('通常表示へ戻る','Return to normal view')");expect(v).toContain('showPlayback()');expect(v).toContain('5000')})
})
