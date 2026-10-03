import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.3.56 type and stale-test fixes',()=>{
  it('uses typed combined board notes',()=>{const s=read('src/views/BoardView.vue');expect(s).toContain('interface BoardNote extends CloudNoteDocument');expect(s).toContain('computed<BoardNote[]>');expect(s).toContain('function isVideoReference(media:CloudMediaReference)')})
  it('keeps PC and PWA build entry points separate',()=>{expect(read('../BuildPC.ps1')).not.toContain('mobile-pwa');expect(read('../BuildPWA.ps1')).not.toContain('MvSticky.csproj')})
})
