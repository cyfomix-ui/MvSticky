import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.71 stale Firebase sample cleanup',()=>{
 it('cleans stale public and dist sample output before validation',()=>{
  const deploy=read('Deploy-PWA.ps1')
  expect(deploy).toContain('SamplePack.ps1')
  expect(deploy).toContain('Assert-NoHostedSampleMedia')
 })
 it('uses temporary archive staging outside Firebase',()=>{
  const script=read('../SamplePack.ps1')
  expect(script).toContain('[IO.Path]::GetTempPath()')
  expect(script).toContain('No sample media or archive was copied to Firebase Hosting.')
 })
})
