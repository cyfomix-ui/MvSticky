import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const root=resolve(process.cwd(),'..')
const read=(p:string)=>readFileSync(resolve(root,p),'utf8')
describe('v0.4.62 manager window lifetime and loading UI',()=>{
 it('keeps manager window instances and hides instead of rebuilding them',()=>{
  const source=read('app/AppController.cs')
  expect(source).toContain('_cloudDriveManagerWindow')
  expect(source).toContain('_cloudConnectionManagerWindow')
  expect(source).toContain('_cloudDriveManagerWindow.Hide()')
  expect(source).toContain('_cloudConnectionManagerWindow.Hide()')
 })
 it('shows a centered connection-history loading overlay on first load only',()=>{
  const source=read('app/Windows/CloudConnectionManagerWindow.cs')
  expect(source).toContain('接続履歴を確認しています')
  expect(source).toContain('_loadingOverlay.Visibility=Visibility.Visible')
  expect(source).toContain('if(!_loadedOnce)await ReloadAsync()')
  expect(source).toContain('_retryButton.Visibility=Visibility.Visible')
 })
})
