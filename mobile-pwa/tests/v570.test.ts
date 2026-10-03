import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.70 sample release workflow',()=>{it('separates pack generation from upload',()=>{const script=read('../SamplePack.ps1'),upload=read('../UploadSampleRelease.ps1');expect(script).toContain('[switch]$Pack');expect(script).toContain('[switch]$Upload');expect(upload).toContain('-Pack');expect(upload).toContain('-Upload');expect(upload).toContain('gh auth status')})})
