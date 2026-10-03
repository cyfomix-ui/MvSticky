import { describe,expect,it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')
describe('v0.5.33 Player API test alignment',()=>{
 it('keeps legacy sample tests aligned with the Player API host',()=>{for(const p of ['tests/sample-media-contract.test.ts','tests/v530.test.ts','tests/v531.test.ts']){const t=read(p);expect(t).not.toContain('playerOpen && embedUrl');expect(t).not.toContain("get('iframe')")}})
 it('keeps package and project versions aligned',()=>{const pkg=JSON.parse(readFileSync(resolve(process.cwd(),'package.json'),'utf8')),project=read('../MvSticky.csproj');expect(project).toContain(`<Version>${pkg.version}</Version>`)})
})
