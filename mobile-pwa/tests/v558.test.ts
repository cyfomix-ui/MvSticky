import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.5.58 data recovery progress and reconnect UX',()=>{
  it('reports recovery progress from DriveReader and keeps backup-before-write wording',()=>{
    const drive=read('src/services/drive.ts')
    expect(drive).toContain('onProgress?:(progress:DriveRecoveryProgress)=>void')
    expect(drive).toContain('復旧前manifestをバックアップしています')
    expect(drive).toContain('保存後のDrive内容を検証しています')
    expect(drive.indexOf('this.backupManifest')).toBeLessThan(drive.indexOf("this.putJsonFile(canonical.manifestFile.id,next,'manifest.json')"))
  })
  it('shows processing status and reconnect button on the data recovery screen',()=>{
    const view=read('src/views/DriveRecoveryView.vue')
    expect(view).toContain('restoreProgress')
    expect(view).toContain('Googleへ再接続')
    expect(view).toContain('復旧は完了していません')
    expect(view).toContain('Drive復旧は完了しましたが、画面更新に失敗しました')
  })
})
