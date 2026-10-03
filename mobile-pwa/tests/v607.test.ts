import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('GitHub Release browser download',()=>{it('opens the fixed release URL without API fetch',()=>{const svc=read('src/services/samplePackArchive.ts');expect(svc).toContain('SAMPLE_PACK_DOWNLOAD_URL');expect(svc).toContain("anchor.target='_blank'");expect(svc).toContain("anchor.rel='noopener noreferrer'");expect(svc).not.toContain('api.github.com');expect(svc).not.toContain('fetch(')})})
