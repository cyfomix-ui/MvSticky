import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.13 Android board paging gesture',()=>{
  it('switches pages when a horizontal swipe starts on a note',()=>{
    const board=read('src/views/BoardView.vue')
    expect(board).toContain('@pointerdown.capture="boardPointerDown"')
    expect(board).toContain('@pointermove.capture="boardPointerMove"')
    expect(board).toContain('Date.now()-start.time>900')
    expect(board).toContain('Math.abs(dx)<48||Math.abs(dx)<=Math.abs(dy)*1.2')
    expect(board).toContain('currentPage.value=Math.max(0,Math.min(pageCount.value-1,currentPage.value+(dx<0?1:-1)))')
    expect(board).toContain('cacheBoardPage(currentPage.value)')
    expect(board).toContain('start.consumed=true')
  })
  it('keeps ordinary note dragging when the gesture is not a horizontal page swipe',()=>{
    const board=read('src/views/BoardView.vue')
    expect(board).toContain('if(distance>8){drag.moved=true;clearLongPress();}')
    expect(board).toContain('p.x=Math.max(4,Math.min(size.width-154,e.clientX-drag.dx))')
  })
})
