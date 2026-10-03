import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.5.57 data recovery confirmation UX',()=>{
  it('uses an in-app account-scoped confirmation instead of native confirm title',()=>{
    const view=read('src/views/DriveRecoveryView.vue')
    expect(view).toContain('confirmationTitle')
    expect(view).toContain('data-recovery-confirm-overlay')
    expect(view).toContain('データを復旧しますか')
    expect(view).toContain('現在接続中のGoogleアカウントのDriveデータだけ')
    expect(view).not.toContain('confirm(t(`データ復旧')
  })
  it('adds framed confirm buttons and keeps version alignment dynamic',()=>{
    const css=read('src/style.css')
    const pkg=JSON.parse(read('package.json'))
    const project=read('../MvSticky.csproj')
    expect(css).toContain('data-recovery-confirm-actions button')
    expect(css).toContain('border:1px solid')
    expect(project).toContain(`<Version>${pkg.version}</Version>`)
  })
})
