import { describe,expect,it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
import { parseSrt,subtitleAt } from '../src/services/srt'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.3.97 floating panels, media cache and subtitles',()=>{
  it('renders settings and board search as framed overlays above the drawer',()=>{
    expect(read('src/views/SettingsView.vue')).toContain('settings-page padded-page route-overlay-page')
    expect(read('src/views/OrganizeView.vue')).toContain('search-page route-overlay-page')
    const css=read('src/style.css');expect(css).toContain('.route-overlay-page{position:fixed!important');expect(css).toContain('z-index:84')
  })
  it('caches video, images, thumbnails and subtitles through the generic media cache',()=>{
    const cache=read('src/services/mediaCache.ts'),drive=read('src/services/drive.ts'),settings=read('src/views/SettingsView.vue')
    for(const kind of ["'video'","'image'","'thumbnail'","'subtitle'"])expect(cache).toContain(kind)
    expect(drive).toContain("{kind:'thumbnail'}")
    expect(settings).toContain('mediaCache.byKind.video')
    expect(settings).toContain('サムネイルキャッシュ上限')
  })
  it('shows the playing note, track artwork and a current SRT line',()=>{
    const bar=read('src/components/AudioControlBar.vue'),player=read('src/stores/audioPlayer.ts')
    expect(bar).toContain('再生中の付箋');expect(bar).toContain('audio-track-thumb');expect(bar).toContain('audio-subtitle-line')
    expect(player).toContain("media.Category==='Subtitle'");expect(player).toContain('trackArtwork');expect(player).toContain('subtitleAt')
  })
  it('parses SRT and selects one line at the current time',()=>{
    const cues=parseSrt('1\n00:00:01,000 --> 00:00:02,500\nHello world\n\n2\n00:00:03.000 --> 00:00:04.000\nNext line')
    expect(cues).toHaveLength(2);expect(subtitleAt(cues,1.5)).toBe('Hello world');expect(subtitleAt(cues,2.8)).toBe('')
  })
  it('uploads matching SRT files from the media folder or an srt subfolder',()=>{
    const source=read('../app/Cloud/CloudTransferSizeCalculator.cs')
    expect(source).toContain('AddSubtitleIfNeeded');expect(source).toContain('FindSubtitlePath');expect(source).toContain('Category = "Subtitle"');expect(source).toContain('SearchOption.AllDirectories')
  })
  it('keeps active versions aligned',()=>{
    expect(pkg.version).toMatch(/^\d+\.\d+\.\d{2}$/);expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
  })
})
