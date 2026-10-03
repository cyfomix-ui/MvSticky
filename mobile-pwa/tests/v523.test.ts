import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(file:string)=>readFileSync(resolve(process.cwd(),file),'utf8').replace(/\s+/g,' ')
describe('v0.5.23 manifest version regression',()=>{
 it('does not pin the previous implementation test to an obsolete version',()=>{const test=read('tests/v521.test.ts');expect(test).toContain('`<Version>${pkg.version}</Version>`');expect(test).not.toContain('<Version>0.5.21</Version>')})
 it('keeps package and project versions aligned',()=>{const pkg=JSON.parse(readFileSync(resolve(process.cwd(),'package.json'),'utf8'));expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)})
})
