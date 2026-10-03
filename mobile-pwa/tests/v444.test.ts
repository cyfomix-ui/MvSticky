import{describe,expect,it}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.4.50 mobile video controls and thumbnails',()=>{
 it('hides the main drawer while playing video',()=>{const s=read('src/App.vue');expect(s).toContain('videoPlaybackMode');expect(s).toContain('!videoPlaybackMode')})
 it('uses timed playback and transform controls with fullscreen',()=>{const s=read('src/components/MediaGestureViewer.vue');expect(s).toContain('showPlayback');expect(s).toContain('showTransform');expect(s).toContain('requestFullscreen');expect(s).toContain('fullscreenChange')})
 it('falls back from previews only to already device-saved frame or tag media',()=>{const b=read('src/views/BoardView.vue'),p=read('src/components/PreviewImage.vue');expect(b).toContain('thumbnailFallback');expect(b).toContain('fallback-media-path');expect(p).toContain('largePath');expect(p).toContain('fallbackMediaPath');expect(p).toContain('loadStoredMedia');expect(p).not.toContain('notes.loadMedia')})
})
