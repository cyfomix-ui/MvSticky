import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.69+ sample distribution compatibility',()=>{it('uses schema v3 archive download metadata without hosted media',()=>{const pack=JSON.parse(read('public/samples/mvsticky-demo-music-pack-001/sample-pack.json'));expect(pack.schemaVersion).toBe(3);expect(pack.packageType).toBe('mvsticky-sample-pack-download');expect(pack.archive.browserDownloadUrl).toContain('github.com/cyfomix-ui/MvSticky/releases/download/sample-pack-v1.0.0/');expect(JSON.stringify(pack)).not.toContain('/samples/mvsticky-demo-music-pack-001/media/')})})
