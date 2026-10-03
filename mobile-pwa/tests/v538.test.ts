import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')
describe('v0.5.38 version regression guard',()=>{
 it('does not mistake diagnostic string literals for executable fixed-version assertions',()=>{const test=read('tests/v537.test.ts');expect(test).toContain("!line.includes('.not.toContain(')");expect(test).toContain('expect\\(pkg\\.version\\)')})
 it('keeps package and project versions aligned dynamically',()=>{const pkg=JSON.parse(readFileSync(resolve(process.cwd(),'package.json'),'utf8')),project=read('../MvSticky.csproj');expect(project).toContain(`<Version>${pkg.version}</Version>`);expect(project).toContain(`<InformationalVersion>${pkg.version}</InformationalVersion>`)})
})
