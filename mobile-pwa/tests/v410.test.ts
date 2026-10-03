import { describe, expect, it } from 'vitest'
import fs from 'node:fs'
import path from 'node:path'

const read=(p:string)=>fs.readFileSync(path.resolve(process.cwd(),p),'utf8')

describe('v0.4.10 mobile inbox cache compile regression',()=>{
  it('uses a List fallback matching ToList result',()=>{
    const source=read('../app/Services/MobileNotesInboxCacheService.cs')
    expect(source).toContain('?? new List<MobileNotesInboxCacheEntry>()')
    expect(source).not.toContain('?? Array.Empty<MobileNotesInboxCacheEntry>()')
  })
})
