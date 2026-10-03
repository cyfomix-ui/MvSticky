import { describe, it, expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('board primary media marker regression',()=>{
  it('uses one primary marker at the upper-left and film strips only for video',()=>{
    const b=read('src/views/BoardView.vue'),c=read('src/style.css')
    expect(b).toContain('mainNoteKind')
    expect(b).toContain('mainNoteMarker')
    expect(b).toContain('media-main-badge')
    expect(b).toContain("v-if=\"mainNoteKind(n)==='video'\" class=\"media-film-strip media-film-left\"")
    expect(b).toContain("v-if=\"mainNoteKind(n)==='video'\" class=\"media-film-strip media-film-right\"")
    expect(c).toContain('.media-type-badge.media-main-badge')
    expect(c).toContain('.media-film-strip')
  })
  it('keeps versions aligned',()=>{
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
  })
})
