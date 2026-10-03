import { describe,expect,it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')

describe('v0.5.48 Drive stream and diagnostics regression',()=>{
 it('keeps Drive readable-stream progress and diagnostics copy wording',()=>{const drive=read('src/services/drive.ts'),settings=read('src/views/SettingsView.vue');expect(drive).toContain('response.body.getReader()');expect(drive).toContain('updateTransfer(task,loaded,total)');expect(settings).toContain('Drive診断をコピー');expect(settings).toContain('診断情報をコピー')})
 it('keeps package and project versions aligned',()=>{const pkg=JSON.parse(read('package.json'));const csproj=read('../MvSticky.csproj');expect(csproj).toContain(`<Version>${pkg.version}</Version>`);expect(csproj).toContain(`<InformationalVersion>${pkg.version}</InformationalVersion>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)})
})
