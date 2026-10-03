import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.99 external sample regression alignment',()=>{it('uses one GitHub Release archive and no hosted media URLs',()=>{const pack=JSON.parse(read('public/samples/mvsticky-demo-music-pack-001/sample-pack.json'));expect(pack.archive.browserDownloadUrl).toContain('github.com/cyfomix-ui/MvSticky/releases/download/');expect(pack.archive.fileName).toMatch(/\.mvstickypack$/);expect(JSON.stringify(pack)).not.toContain('/media/')})})
