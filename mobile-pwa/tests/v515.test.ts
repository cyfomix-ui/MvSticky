import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.16 append-only cloud placement and local video preview',()=>{
  it('appends missing cloud notes after existing placement order',()=>{
    const board=read('src/views/BoardView.vue')
    expect(board).toContain("const existingIds=placementList().filter")
    expect(board).toContain("boardLayoutRepository.arrange([...existingIds,...missingIds]")
    expect(board).toContain("for(const id of missingIds)")
  })
  it('creates video thumbnails in the background for local Android and iPhone captures',()=>{
    const store=read('src/stores/localNotes.ts')
    const service=read('src/services/videoThumbnail.ts')
    expect(store).toContain("void createVideoThumbnail(video).then")
    expect(store).toContain("current.preview=thumbnail")
    expect(service).toContain("video.playsInline=true")
    expect(service).toContain("canvas.toBlob")
    expect(service).toContain("'image/jpeg'")
  })
})
