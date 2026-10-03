import { describe,expect,it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')
describe('v0.5.35 version test regression',()=>{
 it('does not pin v533 to an obsolete package version',()=>{const test=read('tests/v533.test.ts');expect(test).not.toContain("pkg.version).toBe('0.5.33')")})
 it('keeps package and project versions aligned dynamically',()=>{const pkg=JSON.parse(readFileSync(resolve(process.cwd(),'package.json'),'utf8')),project=read('../MvSticky.csproj');expect(project).toContain(`<Version>${pkg.version}</Version>`);expect(project).toContain(`<InformationalVersion>${pkg.version}</InformationalVersion>`)})
})
