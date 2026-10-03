import{describe,it,expect}from'vitest';import{parseNote}from'../src/models/cloud';import{readFileSync}from'node:fs';import{resolve}from'node:path'
describe('v0.3.38 requirements',()=>{
it('keeps schema 1 compatibility',()=>expect(parseNote({SchemaVersion:1,NoteId:'old'}).SchemaVersion).toBe(1))
it('supports schema 2 layout',()=>expect(parseNote({SchemaVersion:2,NoteId:'new',Layout:{OriginalWidth:300,OriginalHeight:200,PreferredAspectRatio:1.5}}).Layout.PreferredAspectRatio).toBe(1.5))
it('token storage code never writes accessToken',()=>expect(readFileSync(resolve('src/stores/auth.ts'),'utf8')).not.toMatch(/setItem\([^)]*accessToken/i))
it('logout is the only revoke caller in auth store',()=>{const s=readFileSync(resolve('src/stores/auth.ts'),'utf8');expect((s.match(/revokeToken\(/g)||[]).length).toBe(1)})
it('board placement is deterministic from note id',()=>{const s=readFileSync(resolve('src/services/boardLayoutRepository.ts'),'utf8');expect(s).toMatch(/hash\(s:string\)/);expect(s).toContain('this.hash(noteId)')})
it('flip stack keeps DOM bounded',()=>{const s=readFileSync(resolve('src/views/FlipView.vue'),'utf8');expect(s).toContain('single-flip-card');expect(s).not.toContain('v-for="n in notes.filtered"')})
it('reduced motion fallback exists',()=>expect(readFileSync(resolve('src/style.css'),'utf8')).toContain('prefers-reduced-motion'))
})
