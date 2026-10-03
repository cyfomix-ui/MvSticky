import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')

describe('v0.5.00 monitor-local arrangement and quick geometry',()=>{
  it('arranges notes inside their current monitor without redistributing them',()=>{
    const s=read('../app/AppController.cs')
    expect(s).toContain('Keep every note on the monitor where its center currently exists')
    expect(s).toContain('notesByScreen[target.DeviceName].Add(note)')
    expect(s).not.toContain('notesPerScreen')
  })
  it('uses latest saved geometry and visibility commands in the desktop triple-click menu',()=>{
    const s=read('../app/AppController.cs')
    const menu=s.slice(s.indexOf('private void ShowDesktopQuickMenu'),s.indexOf('private void ShowNotePalette'))
    expect(menu).toContain('UiText.T("全付箋非表示", "Hide all notes")')
    expect(menu).toContain('UiText.T("全付箋再表示", "Show all notes again")')
    expect(menu).toContain('UiText.T("最新ジオメトリ整列", "Arrange with latest geometry")')
    expect(menu).not.toContain('UiText.T("クイック保存", "Quick save")')
    expect(menu).not.toContain('UiText.T("クイック整列", "Quick arrange")')
    expect(menu).not.toContain('付箋検索')
    expect(s).toContain('LoadLatestGeometryPreset')
  })
  it('keeps active versions aligned',()=>{
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)

  })
})
