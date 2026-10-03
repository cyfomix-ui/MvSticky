import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.5.84 screenshot share target',()=>{
  it('registers MvSticky as an image share target',()=>{
    const vite=read('vite.config.ts')
    expect(vite).toContain("share_target:{action:'/share-target',method:'POST'")
    expect(vite).toContain("accept:['image/*','image/png'")
    expect(vite).toContain("importScripts:['/share-target-sw.js']")
  })
  it('stores shared screenshots as local-only Pic notes',()=>{
    const worker=read('public/share-target-sw.js')
    const view=read('src/views/ShareTargetView.vue')
    expect(worker).toContain("url.pathname !== '/share-target'")
    expect(worker).toContain("form.getAll('files')")
    expect(view).toContain('`Pic-${now}')
    expect(view).toContain("note.syncState='local-only'")
    expect(view).toContain("await router.replace('/board')")
  })
  it('keeps active versions aligned',()=>{
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
    expect(read('../tools/SamplePackManager/SamplePackManager.csproj')).toContain(`<Version>${pkg.version}</Version>`)
  })
})
