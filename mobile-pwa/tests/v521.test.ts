import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(file:string)=>readFileSync(resolve(process.cwd(),file),'utf8').replace(/\s+/g,' ')
describe('v0.5.21 manifest content difference detection',()=>{
 it('compares manifest note content in addition to Drive modified time',()=>{const drive=read('src/services/drive.ts');expect(drive).toContain('manifestContentSignature');expect(drive).toContain('cachedSignature!==remoteSignature');expect(drive).toContain('manifestContentSignature(cached.manifest)===manifestContentSignature(manifest)')})
 it('keeps versions aligned',()=>{const pkg=JSON.parse(readFileSync(resolve(process.cwd(),'package.json'),'utf8'));expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)})
})
