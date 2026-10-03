import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.4.31 shared image gesture regression contracts',()=>{
  it('keeps the image wrapper delegated to the shared gesture viewer',()=>{const wrapper=read('src/components/ZoomableMediaImage.vue'),viewer=read('src/components/MediaGestureViewer.vue');expect(wrapper).toContain('MediaGestureViewer');expect(wrapper).toContain('kind="image"');expect(viewer).toContain('useMediaTransformGestures');expect(viewer).toContain('gesture.doubleTap()')})
  it('keeps scale and contained display behavior in the shared implementation',()=>{const gesture=read('src/composables/useMediaTransformGestures.ts'),css=read('src/style.css');expect(gesture).toContain('const scale=ref(1)');expect(gesture).toContain('function doubleTap()');expect(css).toContain('object-fit:contain')})
  it('keeps versions aligned',()=>{expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)})
})
