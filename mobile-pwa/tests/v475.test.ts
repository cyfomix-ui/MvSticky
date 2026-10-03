import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.4.75 retained board after media playback',()=>{
  it('keeps BoardView alive while detail and playback routes are shown',()=>{
    const app=read('src/App.vue')
    const board=read('src/views/BoardView.vue')
    expect(app).toContain('<KeepAlive include="BoardView"')
    expect(app).toContain('<router-view v-slot="{ Component }">')
    expect(board).toContain("defineOptions({ name: 'BoardView' })")
  })
  it('does not recreate previews when returning from playback',()=>{
    const board=read('src/views/BoardView.vue')
    expect(board).toContain('onActivated')
    expect(board).toContain('onDeactivated')
    expect(board).toContain('cacheBoardPage(currentPage.value)')
    expect(board).toContain('detachBoardListeners()')
  })
})
