import { describe,expect,it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')
describe('Operator YouTube launch compatibility',()=>{
 it('keeps the approved watch URL as an external fallback',()=>{const c=read('src/components/SampleMediaLauncher.vue');expect(c).toContain('sampleMedia.watchUrl');expect(c).toContain("'_blank', 'noopener,noreferrer'")})
 it('keeps the compact Operator label',()=>expect(read('src/components/SampleMediaLauncher.vue')).toContain('>Operator</button>'))
})
