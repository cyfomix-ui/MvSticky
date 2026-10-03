import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.6.59 mobile note desktop double-click compile regression',()=>{
  const mobileWindow=read('../app/Windows/NewMobileNotesWindow.cs')

  it('uses preview pointer events and a drag threshold on the whole card',()=>{
    expect(mobileWindow).not.toContain('border.MouseDoubleClick')
    expect(mobileWindow).toContain('border.PreviewMouseLeftButtonDown +=')
    expect(mobileWindow).toContain('SystemParameters.MinimumHorizontalDragDistance')
    expect(mobileWindow).toContain('SystemParameters.MinimumVerticalDragDistance')
  })
})
