import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')

describe('v0.5.16 Android restart cache identity',()=>{
  it('uses the persisted account hash before recomputing an identity hash',()=>{
    const notes=read('src/stores/notes.ts')
    expect(notes).toContain("const savedHash=auth.saved?.accountHash||''")
    expect(notes).toContain('if(!auth.account&&savedHash)')
    expect(notes).toContain('activeAccountHash.value=savedHash')
    expect(notes).toContain('return savedHash')
    expect(notes).toContain("auth.saved?.accountHash||hashAccount(auth.account?.sub||auth.saved?.sub")
  })
  it('keeps media and cache management on the same persisted account scope',()=>{
    for(const file of ['src/views/CacheManagementView.vue','src/views/SettingsView.vue','src/components/MediaGestureViewer.vue']){
      expect(read(file)).toMatch(/auth\.saved\?\.accountHash\|\|(?:await )?hashAccount\(/)
    }
  })
})
