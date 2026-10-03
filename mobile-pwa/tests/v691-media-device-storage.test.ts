import { beforeEach,describe,expect,it,vi } from 'vitest'

const mem=vi.hoisted(()=>new Map<string,unknown>())
vi.mock('../src/services/storage',()=>({
  getValue:vi.fn(async(store:string,key:string)=>mem.get(`${store}:${key}`)),
  putValue:vi.fn(async(store:string,key:string,value:unknown)=>{mem.set(`${store}:${key}`,value)}),
  deleteValue:vi.fn(async(store:string,key:string)=>{mem.delete(`${store}:${key}`)}),
  getAllRows:vi.fn(async(store:string)=>[...mem.entries()].filter(([k])=>k.startsWith(`${store}:`)).map(([k,value])=>({key:k.slice(store.length+1),value}))),
}))
vi.mock('../src/services/transferProgress',()=>({markCached:vi.fn(),transferCategory:vi.fn(()=> 'other')}))

import { MediaCacheService } from '../src/services/mediaCache'
import type { DriveFile } from '../src/models/cloud'

const file=(id='f1',size=4):DriveFile=>({id,name:'track.mp3',mimeType:'audio/mpeg',modifiedTime:'2026-08-13T00:00:00Z',md5Checksum:'abc',size:String(size)})
function setStorage(quota=1024*1024*1024,usage=0){Object.defineProperty(navigator,'storage',{configurable:true,value:{estimate:vi.fn(async()=>({quota,usage})),persisted:vi.fn(async()=>false),persist:vi.fn(async()=>true)}})}

beforeEach(()=>{mem.clear();setStorage();Object.defineProperty(navigator,'onLine',{configurable:true,value:true})})

describe('v0.6.91 device media storage',()=>{
  it('reuses device-saved media without a second Drive fetch',async()=>{
    const service=new MediaCacheService(),fetcher=vi.fn(async()=>({blob:new Blob(['data'],{type:'audio/mpeg'}),contentType:'audio/mpeg'}))
    const first=await service.resolve('account-a','note-1',file(),'audio/mpeg',fetcher)
    const second=await service.resolve('account-a','note-1',file(),'audio/mpeg',fetcher)
    expect(first.storedOnDevice).toBe(true);expect(second.cacheHit).toBe(true);expect(fetcher).toHaveBeenCalledTimes(1);expect(navigator.storage.persist).toHaveBeenCalled()
  })

  it('coalesces simultaneous requests for the same account/file/version',async()=>{
    const service=new MediaCacheService();let release!:()=>void
    const gate=new Promise<void>(r=>release=r),fetcher=vi.fn(async()=>{await gate;return{blob:new Blob(['data']),contentType:'audio/mpeg'}})
    const a=service.resolve('account-a','note-1',file(),'audio/mpeg',fetcher),b=service.resolve('account-a','note-1',file(),'audio/mpeg',fetcher);release();await Promise.all([a,b])
    expect(fetcher).toHaveBeenCalledTimes(1)
  })

  it('uses temporary playback on insufficient quota and does not mark the file offline-available',async()=>{
    setStorage(100,95);const service=new MediaCacheService(),fetcher=vi.fn(async()=>({blob:new Blob(['data']),contentType:'audio/mpeg'}))
    const result=await service.resolve('account-a','note-1',file(),'audio/mpeg',fetcher),record=await service.getRecord('account-a','f1')
    expect(result.temporary).toBe(true);expect(result.storedOnDevice).toBe(false);expect(result.storageWarning).toContain('端末の空き容量');expect(record?.offlineAvailable).toBe(false);expect(record?.lastUseMode).toBe('temporary')
  })

  it('keeps quota fallback temporary so the next open fetches again',async()=>{
    setStorage(100,95);const service=new MediaCacheService(),fetcher=vi.fn(async()=>({blob:new Blob(['data']),contentType:'audio/mpeg'}))
    expect((await service.resolve('account-a','note-1',file(),'audio/mpeg',fetcher)).temporary).toBe(true)
    expect((await service.resolve('account-a','note-1',file(),'audio/mpeg',fetcher)).temporary).toBe(true)
    expect(fetcher).toHaveBeenCalledTimes(2)
  })

  it('does not call a Drive fetcher while offline when the file is not saved',async()=>{
    Object.defineProperty(navigator,'onLine',{configurable:true,value:false});const service=new MediaCacheService(),fetcher=vi.fn(async()=>({blob:new Blob(['data']),contentType:'audio/mpeg'}))
    await expect(service.resolve('account-a','note-1',file(),'audio/mpeg',fetcher)).rejects.toThrow('MEDIA_NOT_CACHED');expect(fetcher).not.toHaveBeenCalled()
  })

  it('reuses a saved thumbnail without a second thumbnail fetch',async()=>{
    const service=new MediaCacheService(),thumb={...file('thumb',3),name:'preview.png',mimeType:'image/png'},fetcher=vi.fn(async()=>({blob:new Blob(['png']),contentType:'image/png'}))
    await service.resolve('account-a','note-1',thumb,'image/png',fetcher,{kind:'thumbnail'});const second=await service.resolve('account-a','note-1',thumb,'image/png',fetcher,{kind:'thumbnail'})
    expect(second.cacheHit).toBe(true);expect(fetcher).toHaveBeenCalledOnce()
  })

  it('never reuses another account device record even when Drive file id matches',async()=>{
    const service=new MediaCacheService(),fetchA=vi.fn(async()=>({blob:new Blob(['aaaa']),contentType:'audio/mpeg'})),fetchB=vi.fn(async()=>({blob:new Blob(['bbbb']),contentType:'audio/mpeg'}))
    await service.resolve('account-a','note-1',file(),'audio/mpeg',fetchA);await service.resolve('account-b','note-1',file(),'audio/mpeg',fetchB)
    expect(fetchA).toHaveBeenCalledOnce();expect(fetchB).toHaveBeenCalledOnce();expect((await service.list()).filter(x=>x.driveFileId==='f1')).toHaveLength(2)
  })

  it('keeps durable media out of automatic thumbnail LRU cleanup',async()=>{
    const service=new MediaCacheService();await service.resolve('account-a','note-1',file(),'audio/mpeg',async()=>({blob:new Blob(['data']),contentType:'audio/mpeg'}));await service.enforceLimit('account-a')
    expect((await service.getRecord('account-a','f1'))?.storageClass).toBe('device-media')
  })
})
