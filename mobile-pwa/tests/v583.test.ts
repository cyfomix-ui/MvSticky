import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.5.83 compact back button and one-note Drive sync',()=>{
  it('keeps the back button compact at the upper-left overlay',()=>{
    const css=read('src/style.css')
    expect(css).toContain('.note-longpress-card .note-longpress-back')
    expect(css).toContain('width:38px')
    expect(css).toContain('left:12px;top:12px')
  })
  it('syncs only the selected note JSON and manifest',()=>{
    const board=read('src/views/BoardView.vue'),writer=read('src/services/mobileCloudWriter.ts')
    expect(board).toContain('ドライブと同期')
    expect(board).toContain('syncContextNoteToDrive')
    expect(writer).toContain('async syncExistingNote')
    expect(writer).toContain("await this.putJson(`${noteId}.json`,notesFolder.id,updated)")
    expect(writer).toContain("await this.putJson('manifest.json',root.id,manifest)")
  })
  it('keeps active versions aligned',()=>{
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
    expect(read('../tools/SamplePackManager/SamplePackManager.csproj')).toContain(`<Version>${pkg.version}</Version>`)
  })
})
