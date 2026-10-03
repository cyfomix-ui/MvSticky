import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
import pkg from '../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')

describe('v0.6.100 cloud overlay alignment and color parity',()=>{
  it('parses PC ARGB note colors into RGB for PWA note surfaces',()=>{
    const ui=read('src/services/ui.ts')
    expect(ui).toContain("fallback = '#f3e88f'")
    expect(ui).toContain('hex.slice(2)')
  })

  it('uses a dedicated overlay surface so PC-style text content and overlays share the same coordinate space',()=>{
    const detail=read('src/views/NoteDetailView.vue')
    expect(detail).toContain('pcLikeTextSurface')
    expect(detail).toContain('showInlineTitle')
    expect(detail).toContain('class="cloud-overlay-surface"')
    expect(detail).toContain(':source-width="overlaySourceWidth"')
    expect(detail).toContain(':source-height="overlaySourceHeight"')
  })

  it('keeps active versions aligned',()=>{
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
  })
})
