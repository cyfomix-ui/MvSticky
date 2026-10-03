import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(file:string)=>readFileSync(resolve(process.cwd(),file),'utf8').replace(/\s+/g,' ')
describe('v0.5.29 Operator test regression',()=>{
  it('defines the board source before checking the Operator placement',()=>{const test=read('tests/sample-media-operator.test.ts');expect(test).toContain("const board=read('src/views/BoardView.vue')");expect(test).toContain('expect(board).toContain')})
  it('keeps PWA and project versions aligned',()=>{const pkg=JSON.parse(readFileSync(resolve(process.cwd(),'package.json'),'utf8')) as {version:string};const project=read('../MvSticky.csproj');const assemblyVersion=`${pkg.version.split('.').map(Number).join('.')}.0`;expect(project).toContain(`<Version>${pkg.version}</Version>`);expect(project).toContain(`<AssemblyVersion>${assemblyVersion}</AssemblyVersion>` )})
})
