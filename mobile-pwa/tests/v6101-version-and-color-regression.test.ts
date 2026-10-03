import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
import pkg from '../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')

describe('v0.6.101 version and ARGB color regression',()=>{
  it('keeps the project two-digit patch version convention',()=>{
    expect(pkg.version).toMatch(/^\d+\.\d+\.\d{2}$/)
    for(const name of ['v081.test.ts','v082.test.ts','v095.test.ts','v097.test.ts','v497.test.ts','v579.test.ts']){
      expect(read(`tests/${name}`)).toContain('\\d{2}')
    }
  })

  it('keeps the historical invalid-color fallback while supporting PC ARGB colors',()=>{
    const ui=read('src/services/ui.ts')
    expect(ui).toContain("fallback = '#f3e88f'")
    expect(ui).toContain('hex.slice(2)')
  })

  it('keeps active versions aligned',()=>{
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
  })
})
