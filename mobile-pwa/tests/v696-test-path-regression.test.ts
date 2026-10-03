import{describe,expect,it}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
import pkg from'../package.json'
const readPwa=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
const readRoot=(p:string)=>readFileSync(resolve(process.cwd(),'..',p),'utf8')
describe('v0.6.96 Windows-safe regression test paths',()=>{
 it('resolves both PWA and repository-root fixtures from the Vitest working directory',()=>{
  expect(readPwa('package.json')).toContain(`"version": "${pkg.version}"`)
  expect(readRoot('MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
 })
 it('keeps the v0.6.95 repair regression test on explicit cwd-based paths',()=>{
  const test=readPwa('tests/v695-drive-consistency-repair.test.ts')
  expect(test).toContain("resolve(process.cwd(),'..',p)")
  expect(test).toContain('resolve(process.cwd(),p)')
  expect(test).not.toContain('new URL(`../${p}`,import.meta.url)')
 })
})
