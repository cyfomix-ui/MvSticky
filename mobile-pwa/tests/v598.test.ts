import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.98 sample deployment',()=>{it('generates GitHub archive metadata and excludes payload from Firebase',()=>{const script=read('../SamplePack.ps1');expect(script).toContain('browserDownloadUrl');expect(script).toContain('mvsticky-sample-pack-download');expect(script).toContain('Assert-FirebaseClean')})})
