import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
import pkg from '../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('PWA install and Firebase sample exclusion',()=>{
  it('keeps app versions aligned',()=>{expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)})
  it('captures the browser install prompt before settings opens',()=>{const app=read('src/App.vue'),service=read('src/services/pwaInstall.ts');expect(app).toContain('initializePwaInstall()');expect(service).toContain('beforeinstallprompt');expect(service).toContain('event.preventDefault()')})
  it('shows a settings install button and iOS instructions',()=>{const settings=read('src/views/SettingsView.vue');expect(settings).toContain("t('ホーム画面へ設置','Add to home screen')");expect(settings).toContain('Safari下部の共有ボタン');expect(settings).toContain('installToHomeScreen')})
  it('prevents sample audio and video from entering Firebase Hosting output',()=>{const deploy=read('Deploy-PWA.ps1');expect(deploy).toContain('$samplePackScript -Clean');expect(deploy).not.toContain('-HostingCopy');expect(deploy).toContain('Assert-NoHostedSampleMedia')})
})
