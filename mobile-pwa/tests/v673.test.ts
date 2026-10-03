import { describe, it, expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.6.73 PC overlay flip/display contracts',()=>{
  it('persists flip and display mode fields',()=>{const s=read('../app/Models/NoteOverlayItem.cs');for(const x of ['ContentDisplayMode','FlipHorizontal','FlipVertical'])expect(s).toContain(x)})
  it('mirrors the complete shape content including text',()=>{const s=read('../app/Windows/StickyNoteWindow.Overlays.cs');expect(s).toContain('new ScaleTransform(item.FlipHorizontal ? -1 : 1, item.FlipVertical ? -1 : 1)')})
  it('supports shape+text text-only and shape-only modes',()=>{const s=read('../app/Windows/StickyNoteWindow.Overlays.cs');for(const x of ['"Both"','"TextOnly"','"ShapeOnly"'])expect(s).toContain(x)})
  it('creates standalone text overlays from T',()=>{const s=read('../app/Windows/StickyNoteWindow.Overlays.cs');expect(s).toContain('Kind = "Text"');expect(s).toContain('ContentDisplayMode = "TextOnly"')})
  it('returns to display mode on focus loss',()=>expect(read('../app/Windows/StickyNoteWindow.cs')).toContain('LeaveOverlayEditingForFocusLoss();'))
  it('keeps versions aligned',()=>{expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)})
})
