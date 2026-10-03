import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.3.98 trash and compact mobile UI',()=>{
  it('uses localized accessible player close labels',()=>{const s=read('src/components/AudioControlBar.vue');expect(s).toContain('class="audio-close"');expect(s).toContain("t('プレイヤーを閉じる','Close player')")})
  it('shows a global drawer trash target with open-lid state',()=>{const s=read('src/components/BottomDrawer.vue');expect(s).toContain('mvsticky-trash-target');expect(s).toContain('trashHover');expect(s).toContain('mvsticky-trash-state')})
  it('moves board notes to logical Drive trash',()=>{const b=read('src/views/BoardView.vue'),svc=read('src/services/cloudTrash.ts');expect(b).toContain('moveToTrash');expect(b).toContain('cloudTrash.moveNoteToTrash');expect(svc).toContain("ensureFolder('trash'");expect(svc).toContain('PurgeAfterUtc');expect(svc).toContain('purgeExpired')})
  it('compacts iPhone drawer and speech editor',()=>{const s=read('src/style.css');expect(s).toContain('.bottom-drawer.ios-device');expect(s).toContain('min-height:255px');expect(s).toContain('noteIntoTrash')})
  it('has Windows trash manager and 30-day purge contract',()=>{const svc=read('../app/Cloud/GoogleDriveCloudService.cs'),win=read('../app/Windows/CloudTrashManagerWindow.cs');expect(svc).toContain('ListTrashAsync');expect(svc).toContain('PurgeExpiredTrashAsync');expect(svc).toContain('AddDays(30)');expect(win).toContain('PermanentlyDeleteTrashNoteAsync');expect(win).toContain('using System.Windows.Controls.Primitives;')})
})
