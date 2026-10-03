import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')

describe('v0.3.70 audio player regression contract',()=>{
  it('shows the audio panel through the shared helper while media is loading',()=>{
    const s=read('src/stores/audioPlayer.ts')
    expect(s).toContain('function showPanel()')
    expect(s).toContain('loading.value=true;downloading.value=false;showPanel()')
    expect(s).toContain('visible.value=playlist.value.length>0')
  })
  it('keeps the ten second idle hide contract',()=>{
    const s=read('src/stores/audioPlayer.ts')
    expect(s).toContain('10000')
    expect(s).toContain("if(!playing.value&&!loading.value)visible.value=false")
  })
})
