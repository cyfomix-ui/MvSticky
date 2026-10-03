import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.4.33 video note preview extraction',()=>{
  it('prefers a generated video frame over stale browser thumbnail captures',()=>{
    const renderer=read('../app/Cloud/CloudNotePreviewRenderer.cs')
    expect(renderer).toContain('if (block.Type == NoteBlockType.Video)')
    expect(renderer).toContain('CloudVideoFrameExtractor.TryExtract(path)')
    expect(renderer).toContain('LooksNearlyBlack')
  })

  it('tries multiple ffmpeg offsets and falls back to Shell thumbnails',()=>{
    const extractor=read('../app/Cloud/CloudVideoFrameExtractor.cs')
    expect(extractor).toContain('CandidateOffsetsSeconds')
    expect(extractor).toContain('TryExtractShellThumbnail')
    expect(extractor).toContain('ScoreFrame')
  })

  it('keeps versions aligned',()=>{
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
  })
})
