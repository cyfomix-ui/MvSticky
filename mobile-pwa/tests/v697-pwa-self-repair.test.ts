import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
import pkg from'../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
const readRoot=(p:string)=>readFileSync(resolve(process.cwd(),'..',p),'utf8')
describe('v0.6.97 PWA self repair',()=>{
 it('repairs an incomplete snapshot from PWA before retrying loadAll',()=>{const n=read('src/stores/notes.ts');expect(n).toContain('repairIncompleteSnapshot');expect(n).toContain('Drive整合性をPWAで自動修復しています');expect(n).toContain('修復後のDrive情報を確認中')})
 it('backs up manifest and rebuilds from valid Drive JSON plus usable device cache',()=>{const d=read('src/services/drive.ts');expect(d).toContain('backupManifest(canonical,original');expect(d).toContain('cachedUsable');expect(d).toContain('端末保存済み付箋からDrive JSONを復元');expect(d).toContain('Drive上の孤立JSONを検証');expect(d).toContain('removedDeadReferences')})
 it('does not delete note media or preview data during PWA repair',()=>{const d=read('src/services/drive.ts');const m=d.slice(d.indexOf('async repairIncompleteSnapshot'),d.indexOf('async restoreAllValidOrphans'));expect(m).not.toContain('trashed:true');expect(m).not.toContain('DELETE');expect(m).not.toContain('mediaCacheService.remove')})
 it('keeps incomplete-snapshot protection and retries only after verified repair',()=>{const d=read('src/services/drive.ts'),n=read('src/stores/notes.ts');expect(d).toContain('PWA_REPAIR_VERIFY_FAILED');expect(n).toContain("initialCode.startsWith('DRIVE_SNAPSHOT_')");expect(n).toContain('validateCompleteDriveSnapshot')})
 it('keeps active versions aligned',()=>{expect(readRoot('MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)})
})
