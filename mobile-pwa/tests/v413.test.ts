import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'

const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.4.14 local upload placement recovery and v0.4.93 local-first contract',()=>{
  it('keeps the current board after background Drive upload',()=>{
    const board=read('src/views/BoardView.vue')
    expect(board).not.toContain('ensurePlacements()')
    expect(board).not.toContain('await notes.refresh();await restoreLayout(generation)')
    expect(board).toContain('送信完了後も画面全体の再取得・再整列は行わない')
    expect(board).toContain('void syncPendingLocalNotes()')
  })
  it('keeps versions aligned',()=>{
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
  })
})
