import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.73 release comparison and BOM safety',()=>{it('compares release asset date and size before uploading',()=>{const script=read('../UploadSampleRelease.ps1');expect(script).toContain('updated_at');expect(script).toContain('LastWriteTimeUtc');expect(script).toContain('same size and newer/equal')})})
