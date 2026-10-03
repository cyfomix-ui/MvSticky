import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
const read=(p:string)=>readFileSync(new URL(p,import.meta.url),'utf8')
describe('v0.6.03 PWA audio tag artwork',()=>{
  it('extracts embedded ID3 artwork and uses it for local music previews',()=>{
    const extractor=read('../src/services/audioTagImage.ts')
    const store=read('../src/stores/localNotes.ts')
    expect(extractor).toContain("id==='APIC'")
    expect(extractor).toContain("id==='PIC'")
    expect(store).toContain('extractAudioTagImage')
    expect(store).toContain('enrichAudioPreviews')
    expect(store).toContain('audio?await extractAudioTagImage(audio):undefined')
  })
  it('uses embedded artwork when generating Drive previews',()=>{
    const writer=read('../src/services/mobileCloudWriter.ts')
    expect(writer).toContain("const audio=files.find(x=>x.type.startsWith('audio/'))")
    expect(writer).toContain("new File([artwork],'audio-tag-image'")
  })
  it('keeps versions aligned',()=>{
    const version=JSON.parse(read('../package.json')).version
    expect(read('../../MvSticky.csproj')).toContain(`<Version>${version}</Version>`)
  })
})
