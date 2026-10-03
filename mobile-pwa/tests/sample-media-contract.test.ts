import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8').replace(/\s+/g,' ')

describe('sample media integration contract',()=>{
  it('keeps the sample outside note counts and placement calculation',()=>{
    const board=read('src/views/BoardView.vue')
    expect(board).toContain('<SampleMediaLauncher compact/>')
    expect(board).not.toContain('<SampleMediaLauncher v-if="allNotes.length" compact/>')
    expect(board).not.toContain('sampleMedia.NoteId')
    expect(board).not.toContain('sampleMedia.youtubeVideoId,...allNotes')
  })
  it('uses only the verified YouTube Player API and approved external URL',()=>{
    const component=read('src/components/SampleMediaLauncher.vue')
    const config=read('src/config/sampleMedia.ts')
    expect(component).not.toContain('v-html')
    expect(component).toContain('window.open(sampleMedia.watchUrl')
    expect(component).toContain('v-if="playerOpen"')
    expect(component).toContain("host: 'https://www.youtube-nocookie.com'")
    expect(component).toContain('videoId: sampleMedia.youtubeVideoId')
    expect(component).not.toContain(':src="sampleMedia.watchUrl"')
    expect(config).toContain('/^[A-Za-z0-9_-]{11}$/')
  })
})
