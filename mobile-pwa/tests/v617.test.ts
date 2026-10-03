import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.6.18 Android archive import stability',()=>{
 it('loads zip.js only during import and disables fragile default workers',()=>{const service=read('src/services/samplePackArchive.ts');expect(service).toContain("import('@zip.js/zip.js')");expect(service).not.toContain("from '@zip.js/zip.js'");expect(service).toContain('useWebWorkers:false');expect(service).toContain("stage='read-entries'")})
 it('splits the zip dependency and keeps user messages concise',()=>{const vite=read('vite.config.ts');const board=read('src/views/BoardView.vue');expect(vite).toContain("return 'sample-pack-zip'");expect(board).toContain('パックを開けませんでした');expect(board).toContain('もう一度ファイルを選んでください')})
})
