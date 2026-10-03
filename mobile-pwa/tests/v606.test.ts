import {describe,expect,it} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('Android sample pack compatibility',()=>{
 it('uses browser download followed by local archive import',()=>{const board=read('src/views/BoardView.vue'),svc=read('src/services/samplePackArchive.ts');expect(board).toContain('startSampleDownload');expect(board).toContain('importDownloadedSamplePack');expect(svc).toContain('importSamplePackArchive');expect(svc).not.toContain('fetch(')})
 it('keeps release media outside Firebase Hosting',()=>{const deploy=read('Deploy-PWA.ps1');expect(deploy).toContain('$samplePackScript -Clean');expect(deploy).not.toContain('-HostingCopy');expect(deploy).toContain('mvstickypack')})
})
