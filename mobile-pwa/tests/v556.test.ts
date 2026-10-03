import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.5.56 data recovery UX',()=>{
  it('uses user-facing data recovery wording and progress count',()=>{
    const view=read('src/views/DriveRecoveryView.vue')
    expect(view).toContain("t('データ復旧','Data recovery')")
    expect(view).toContain('checked.value=done;total.value=count')
    expect(view).toContain('${checked.value}/${total.value} 確認中')
    expect(view).toContain('有効な${validCount.value}件を全件復旧')
  })
  it('keeps footer actions compact and one-line',()=>{
    const css=read('src/style.css')
    expect(css).toContain('v0.5.56: Data recovery wording/progress')
    expect(css).toContain('height:44px')
    expect(css).toContain('white-space:nowrap')
    expect(css).toContain('drive-recovery-header-cancel')
  })
  it('passes progress callback through DriveReader orphan candidate scan',()=>{
    const drive=read('src/services/drive.ts')
    expect(drive).toContain('onProgress?:(done:number,total:number)=>void')
    expect(drive).toContain('onProgress?.(0,orphanFiles.length)')
    expect(drive).toContain('onProgress?.(checked,orphanFiles.length)')
  })
})
