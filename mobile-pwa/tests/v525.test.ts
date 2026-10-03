import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8').replace(/\s+/g,' ')

describe('v0.5.26 Android startup thumbnail cache recovery',()=>{
  it('uses a verified older thumbnail offline while allowing online revision updates',()=>{
    const source=read('src/services/mediaCache.ts')
    expect(source).toContain("older?.offlineAvailable&&!navigator.onLine")
    expect(source).toContain('blob&&blob.size===older.size')
    expect(source).toContain('stale:older.cacheId!==cacheId')
  })
  it('keeps active versions aligned',()=>{
    const pkg=JSON.parse(readFileSync(resolve(process.cwd(),'package.json'),'utf8'))

    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
  })
})
