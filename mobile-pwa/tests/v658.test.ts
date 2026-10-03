import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.6.58 note map z-order and visibility menu contracts',()=>{
  const palette=read('../app/Windows/NotePaletteWindow.cs')
  const controller=read('../app/AppController.cs')

  it('adds the requested monitor context menu group after tile placement',()=>{
    expect(palette).toContain('"左上から順にタイル貼り"')
    expect(palette).toContain('"選択付箋を最前面"')
    expect(palette).toContain('"選択付箋を最後面"')
    expect(palette).toContain('"選択付箋を表示／非表示"')
    expect(palette).toMatch(/左上から順にタイル貼り[\s\S]*new Separator\(\)[\s\S]*選択付箋を最前面[\s\S]*選択付箋を最後面[\s\S]*選択付箋を表示／非表示/)
  })

  it('routes selected-note z-order and visibility operations through AppController',()=>{
    expect(palette).toContain('_bringNotesToFront')
    expect(palette).toContain('_sendNotesToBack')
    expect(palette).toContain('_toggleNotesVisibility')
    expect(controller).toContain('BringNotesToFrontFromPalette')
    expect(controller).toContain('SendNotesToBackFromPalette')
    expect(controller).toContain('ToggleNotesVisibilityFromPalette')
    expect(controller).toContain('window.PlaceBehindNormalWindows()')
    expect(controller).toContain('window.Hide()')
  })
})
