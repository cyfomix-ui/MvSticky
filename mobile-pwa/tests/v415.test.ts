import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.4.15 board spacing and image detail',()=>{
  it('moves page controls away from notes and offsets board notes',()=>{const view=read('src/views/BoardView.vue'),css=read('src/style.css');expect(view).toContain('viewport.y+20');expect(css).toContain('.board-page-indicator{top:calc(env(safe-area-inset-top) + 52px)');expect(css).toContain('.board-reset{top:calc(env(safe-area-inset-top) + 2px)')})
  it('uses a full-screen contained image viewer and overlay back button',()=>{const detail=read('src/views/NoteDetailView.vue'),wrapper=read('src/components/ZoomableMediaImage.vue'),viewer=read('src/components/MediaGestureViewer.vue'),gesture=read('src/composables/useMediaTransformGestures.ts'),css=read('src/style.css');expect(detail).toContain("'image-view-page'");expect(detail).toContain("sessionStorage.setItem('mvsticky.skip-next-board-sync','1')");expect(wrapper).toContain('MediaGestureViewer');expect(wrapper).toContain('kind="image"');expect(viewer).toContain("kind:'image'|'video'");expect(viewer).toContain('gesture.doubleTap()');expect(gesture).toContain('function doubleTap()');expect(css).toContain('object-fit:contain')})
  it('keeps versions aligned',()=>{expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)})
})
