import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.6.55 image overlay, external image preview, and header drag contracts',()=>{
  const sticky=read('../app/Windows/StickyNoteWindow.cs')

  it('does not create the large carousel title overlay while the current media is an image',()=>{
    expect(sticky).toContain('ShouldCreateMediaCarouselTitleOverlay(currentBlock)')
    expect(sticky).toContain('currentBlock.Type is NoteBlockType.Audio or NoteBlockType.Video')
    expect(sticky).toContain('Border? titleOverlay = null;')
  })

  it('keeps audio/video overlay text opaque while lowering only background alpha',()=>{
    expect(sticky).toContain('WpfColor.FromArgb(128, 12, 12, 16)')
    expect(sticky).toContain('Foreground = WpfBrushes.White')
    expect(sticky).not.toContain('Opacity = 0.5,\n            Child = scroll')
  })

  it('opens image context preview externally and passes ordered image arguments with ArgumentList',()=>{
    expect(sticky).toContain('OpenImagePreviewExternally(block)')
    expect(sticky).toContain('GetImagePreviewPaths(NoteBlock currentBlock)')
    expect(sticky).toContain('x.Type == NoteBlockType.Image && x.Id != currentBlock.Id')
    expect(sticky).toContain('new HashSet<string>(StringComparer.OrdinalIgnoreCase)')
    expect(sticky).toContain('startInfo.ArgumentList.Add(source)')
    expect(sticky).toContain('OpenSource(currentPath)')
  })

  it('routes Ctrl+O for the current image to the external image preview path',()=>{
    expect(sticky).toContain('e.Key == Key.O')
    expect(sticky).toMatch(/block\.Type == NoteBlockType\.Image[\s\S]*OpenImagePreviewExternally\(block\)/)
  })

  it('makes the complete timestamp row hit-testable and starts header drag before bubbling children can consume it',()=>{
    expect(sticky).toContain('Background = WpfBrushes.Transparent')
    expect(sticky).toContain('TryBeginHeaderDrag(e)')
    expect(sticky).toContain('e.GetPosition(_timestampGrid)')
    expect(sticky).toContain('IsInteractiveHeaderElement')
    expect(sticky).toContain('DragMove()')
  })
})
