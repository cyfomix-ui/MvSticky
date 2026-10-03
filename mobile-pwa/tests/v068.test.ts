import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.3.68 media and detail fixes',()=>{
 it('routes the board detail button to the exact note detail screen',()=>{const s=read('src/views/BoardView.vue');expect(s).toContain('router.push(`/detail/${encodeURIComponent(noteId)}`)');expect(read('src/router/index.ts')).toContain("path: '/detail/:id'")})
 it('loads videos through MediaBlock',()=>{const s=read('src/components/MediaBlock.vue');expect(s).toContain('▶ 動画を読み込む');expect(s).toContain("category.value==='video'");expect(s).toContain("mime.value.startsWith('video/')");expect(s).toContain("'mov'")})
})
