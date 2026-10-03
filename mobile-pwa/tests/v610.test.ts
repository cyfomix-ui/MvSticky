import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('GitHub Release sample pack flow',()=>{it('keeps Firebase clean and imports a user-selected archive',()=>{const deploy=read('Deploy-PWA.ps1'),board=read('src/views/BoardView.vue');expect(deploy).toContain('$samplePackScript -Clean');expect(deploy).not.toContain('-HostingCopy');expect(board).toContain('chooseDownloadedSamplePack');expect(board).toContain('importSamplePackArchive(file')})})
