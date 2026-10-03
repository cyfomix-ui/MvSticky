import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.14 Android cache-first Drive prompt behavior',()=>{
  it('keeps the iOS Drive connection card behind the first-use sample choice',()=>{
    const board=read('src/views/BoardView.vue')
    expect(board).toContain("import { isIOSDevice } from '../services/devicePlatform'")
    expect(board).toContain('ios=isIOSDevice()')
    expect(board).toContain('v-if="ios&&!auth.authenticated&&!visible.length&&!allNotes.length&&!samplePromptAvailable"')
  })
  it('keeps Android usable without Drive by showing the first-use or local empty state',()=>{
    const board=read('src/views/BoardView.vue')
    expect(board).toContain('v-else-if="!allNotes.length&&(phase===\'ready\'||phase===\'offline-ready\'||phase===\'error\')"')
    expect(board).toContain('first-use-window')
    expect(board).toContain('「＋」で付箋を追加してください')
  })
})
