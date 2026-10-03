import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')
describe('v0.5.38 dynamic version contract',()=>{
 it('removes the obsolete fixed v0.5.35 assertion',()=>{const test=read('tests/v535.test.ts');expect(test).not.toContain("pkg.version).toBe('0.5.35')")})
 it('keeps package and project versions aligned without pinning a release number',()=>{const pkg=JSON.parse(readFileSync(resolve(process.cwd(),'package.json'),'utf8')),project=read('../MvSticky.csproj');expect(project).toContain(`<Version>${pkg.version}</Version>`);expect(project).toContain(`<InformationalVersion>${pkg.version}</InformationalVersion>`);expect(hasExecutableFixedVersionAssertion(read('tests/v535.test.ts'))).toBe(false)})
})
function hasExecutableFixedVersionAssertion(source:string){
 const executableLines=source.split(/\r?\n/).filter(line=>!line.includes('.not.toContain(')).join('\n')
 return /expect\(pkg\.version\)\.toBe\(['"]0\.5\.\d+['"]\)/.test(executableLines)
}
