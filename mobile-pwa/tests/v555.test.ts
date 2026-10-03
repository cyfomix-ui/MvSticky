import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.5.55 drive recovery footer layout',()=>{
  it('keeps orphan recovery actions inside the full-screen recovery view instead of floating over cards',()=>{
    const css=read('src/style.css').replace(/\s+/g,' ')
    expect(css).toContain('.drive-recovery-page.route-overlay-page')
    expect(css).toContain('position:fixed')
    expect(css).toContain('height:100dvh')
    expect(css).toContain('display:flex')
    expect(css).toContain('flex-direction:column')
    expect(css).toContain('.drive-recovery-list')
    expect(css).toContain('flex:1 1 auto')
    expect(css).toContain('min-height:0')
    expect(css).toContain('.drive-recovery-footer')
    expect(css).toContain('position:static')
    expect(css).toContain('calc(14px + env(safe-area-inset-bottom))')
  })
  it('keeps package and Windows versions aligned',()=>{
    const pkg=JSON.parse(read('package.json'))
    const project=read('../MvSticky.csproj')
    expect(project).toContain(`<Version>${pkg.version}</Version>`)
    expect(project).toContain(`<InformationalVersion>${pkg.version}</InformationalVersion>`)
  })
})
