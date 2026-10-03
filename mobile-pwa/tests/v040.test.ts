import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const board=readFileSync(resolve(process.cwd(),'src/views/BoardView.vue'),'utf8')
const flip=readFileSync(resolve(process.cwd(),'src/views/FlipView.vue'),'utf8')
const dock=readFileSync(resolve(process.cwd(),'src/components/FloatingDock.vue'),'utf8')
const audio=readFileSync(resolve(process.cwd(),'src/stores/audioPlayer.ts'),'utf8')
describe('v0.3.40 interaction contract',()=>{
 it('uses three internal SVG dock icons',()=>{expect((dock.match(/<svg/g)||[]).length).toBe(3);expect(dock).not.toMatch(/[⚙⌂＋]/)})
 it('separates single and double tap',()=>{expect(board).toContain('@click="tap');expect(board).toContain('@dblclick.prevent="dbl');expect(board).toContain('clickTimer')})
 it('uses one global HTML audio element',()=>{expect(audio).toMatch(/const\s+audio\s*=\s*new Audio\(\)/);expect(audio).toContain("audio.addEventListener('ended'");expect(audio).toContain('URL.revokeObjectURL')})
 it('supports horizontal faces and vertical notes',()=>{expect(flip).toContain('changeFace');expect(flip).toContain('changeNote');expect(flip).toContain("faces[face]==='media'")})
})
