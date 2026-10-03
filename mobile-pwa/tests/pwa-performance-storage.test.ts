import {beforeEach,describe,expect,it,vi} from 'vitest'
const mem=vi.hoisted(()=>new Map<string,unknown>())
vi.mock('../src/services/storage',()=>({
 getValue:vi.fn(async(s:string,k:string)=>mem.get(`${s}:${k}`)),
 putValue:vi.fn(async(s:string,k:string,v:unknown)=>{mem.set(`${s}:${k}`,v)}),
 deleteValue:vi.fn(async(s:string,k:string)=>{mem.delete(`${s}:${k}`)}),
 getAllRows:vi.fn(async(s:string)=>[...mem].filter(([k])=>k.startsWith(s+':')).map(([k,value])=>({key:k.slice(s.length+1),value})))
}))
import {MediaCacheService} from '../src/services/mediaCache'
import {DriveReader} from '../src/services/drive'
import {MobileCloudWriter} from '../src/services/mobileCloudWriter'
import {retainUploadedMedia} from '../src/services/retainUploadedMedia'
import {mapConcurrent} from '../src/services/mapConcurrent'
import {parseNote,type CloudMediaReference,type DriveFile} from '../src/models/cloud'
import {transferProgressStore} from '../src/services/transferProgress'
const file:DriveFile={id:'media1',name:'song.m4a',mimeType:'audio/mp4',size:'4',md5Checksum:'v1'}
const reference:CloudMediaReference={BlockId:'block',RelativePath:'media/note1/song.m4a',Category:'Audio',SizeBytes:4,MimeType:'audio/mp4',DriveFileId:'media1',Md5Checksum:'v1',Order:0}
beforeEach(()=>{mem.clear();vi.restoreAllMocks();Object.defineProperty(navigator,'onLine',{configurable:true,value:true});Object.defineProperty(navigator,'storage',{configurable:true,value:{estimate:async()=>({quota:1e9,usage:0})}})})
describe('PWA local-first media',()=>{
 it('opens cached media offline without authentication, network access or transfer messages',async()=>{
  const cache=new MediaCacheService();await cache.resolve('a','note1',file,'audio/mp4',async()=>({blob:new Blob(['data']),contentType:'audio/mp4'}))
  Object.defineProperty(navigator,'onLine',{configurable:true,value:false})
  const fetcher=vi.spyOn(globalThis,'fetch').mockRejectedValue(new Error('Network forbidden'))
  const reader=new DriveReader(()=>null,undefined,async()=>'a'),download=vi.fn(),recent=transferProgressStore.recent.value.length
  const result=await reader.resolveMedia(reference.RelativePath,'',undefined,{onDownloadStart:download},reference)
  expect(result.cacheHit).toBe(true);expect(result.blob.size).toBe(4);expect(fetcher).not.toHaveBeenCalled();expect(download).not.toHaveBeenCalled();expect(transferProgressStore.recent.value).toHaveLength(recent)
 })
 it('uses manifest file IDs directly and announces only a real download',async()=>{
  const reader=new DriveReader(()=>'token',undefined,async()=>'a'),lookup=vi.spyOn(reader,'listByParent'),download=vi.fn()
  const get=vi.spyOn(reader,'getBlob').mockResolvedValue({blob:new Blob(['data']),contentType:'audio/mp4'})
  await reader.resolveMedia(reference.RelativePath,'',undefined,{onDownloadStart:download},reference)
  await reader.resolveMedia(reference.RelativePath,'',undefined,{onDownloadStart:download},reference)
  expect(get).toHaveBeenCalledTimes(1);expect(download).toHaveBeenCalledTimes(1);expect(lookup).not.toHaveBeenCalled()
 })
 it('retains uploaded source bytes for replay without downloading them from Drive',async()=>{
  const note=parseNote({SchemaVersion:2,NoteId:'note1',Media:[reference]})
  await retainUploadedMedia('a',note,[new File(['data'],'song.m4a',{type:'audio/mp4'})])
  const reader=new DriveReader(()=>null,undefined,async()=>'a'),get=vi.spyOn(reader,'getBlob')
  const stored=await reader.loadStoredMedia(reference.RelativePath)
  expect(stored?.blob.size).toBe(4);await reader.resolveMedia(reference.RelativePath,'');expect(get).not.toHaveBeenCalled()
 })
 it('does not claim retention when device storage is exhausted',async()=>{
  Object.defineProperty(navigator,'storage',{configurable:true,value:{estimate:async()=>({quota:1,usage:1})}})
  await expect(retainUploadedMedia('a',parseNote({SchemaVersion:2,NoteId:'note1',Media:[reference]}),[new File(['data'],'song.m4a')])).rejects.toThrow('元のローカル付箋を保持')
 })
 it('updates a changed thumbnail revision online, then opens it locally',async()=>{
  const service=new MediaCacheService(),get=vi.fn(async()=>({blob:new Blob(['data']),contentType:'image/png'}))
  await service.resolve('a','note1',{...file,name:'preview-small.png'},'image/png',get,{kind:'thumbnail'})
  const changed={...file,name:'preview-small.png',md5Checksum:'v2'}
  const next=await service.resolve('a','note1',changed,'image/png',get,{kind:'thumbnail'})
  expect(next.stale).toBe(false);expect(get).toHaveBeenCalledTimes(2)
  expect((await service.resolve('a','note1',changed,'image/png',get,{kind:'thumbnail'})).cacheHit).toBe(true)
 })
 it('keeps media separate between accounts',async()=>{
  const service=new MediaCacheService();await service.resolve('a','note1',file,'audio/mp4',async()=>({blob:new Blob(['data']),contentType:'audio/mp4'}))
  expect(await service.getStored('b',file)).toBeNull()
 })
})
describe('bounded Drive sync',()=>{
 it('limits parallel work to four while preserving order',async()=>{
  let active=0,max=0
  const result=await mapConcurrent(Array.from({length:12},(_,i)=>i),4,async i=>{active++;max=Math.max(max,active);await new Promise(r=>setTimeout(r,2));active--;return i})
  expect(max).toBe(4);expect(result).toEqual(Array.from({length:12},(_,i)=>i))
 })
 it('drains active work and stops scheduling when one request fails',async()=>{
  let active=0;const started:number[]=[]
  await expect(mapConcurrent([0,1,2,3,4,5,6,7],4,async i=>{started.push(i);active++;try{if(i===0)throw new Error('failed');await new Promise(r=>setTimeout(r,4));return i}finally{active--}})).rejects.toThrow('failed')
  expect(active).toBe(0);expect(started.length).toBeLessThanOrEqual(4)
 })
 it('reads all listing pages instead of treating 1000 files as the whole Drive',async()=>{
  const fetcher=vi.spyOn(globalThis,'fetch').mockResolvedValueOnce(new Response(JSON.stringify({files:[{id:'one',name:'one.json'}],nextPageToken:'second'}))).mockResolvedValueOnce(new Response(JSON.stringify({files:[{id:'two',name:'two.json'}]})))
  const files=await new DriveReader(()=>'token').listByParent('notes')
  expect(files.map(f=>f.id)).toEqual(['one','two']);expect(String(fetcher.mock.calls[1][0])).toContain('pageToken=second')
 })
})

describe('targeted upload verification',()=>{
 it('verifies only the notes folder written, without scanning historical roots',async()=>{
  const fetcher=vi.spyOn(globalThis,'fetch').mockResolvedValueOnce(new Response(JSON.stringify({files:[{id:'json',name:'note1.json'}]}))).mockResolvedValueOnce(new Response(JSON.stringify({NoteId:'note1',Media:[{}]})))
  const writer=new MobileCloudWriter(()=>'token')
  expect(await (writer as any).verifyUploadedNote('note1',1,'written-notes-folder')).toBe(true)
  expect(fetcher).toHaveBeenCalledTimes(2);expect(decodeURIComponent(String(fetcher.mock.calls[0][0]))).toContain('written-notes-folder');expect(decodeURIComponent(String(fetcher.mock.calls[0][0]))).not.toContain("name = 'MvSticky'")
 })
 it('loads changed note JSON with bounded concurrency and keeps unchanged notes',async()=>{
  const reader=new DriveReader(()=>'token',undefined,async()=>'a'),old=parseNote({SchemaVersion:2,NoteId:'0',UpdatedAt:'2026-09-01'})
  const entries=Array.from({length:9},(_,i)=>({NoteId:String(i),NotePath:`notes/${i}.json`,DriveFileId:`file${i}`,UpdatedAtUtc:i?'2026-09-05':'2026-09-01'}))
  const canonical={root:{id:'root'},manifestFile:{id:'manifest',modifiedTime:'2026-09-05'},manifest:{SchemaVersion:2,Notes:entries},complete:true,mediaId:'media',previewsId:'previews',noteFiles:entries.map(e=>({id:e.DriveFileId,name:e.NoteId+'.json',modifiedTime:'2026-09-05'}))}
  vi.spyOn(reader as any,'choose').mockResolvedValue({canonical,candidates:[canonical],selectionReason:'test'})
  let active=0,max=0
  const get=vi.spyOn(reader,'getJson').mockImplementation(async(...args:unknown[])=>{active++;max=Math.max(max,active);await new Promise(r=>setTimeout(r,2));active--;return parseNote({SchemaVersion:2,NoteId:String(args[2]),UpdatedAt:'2026-09-05'})})
  const result=await reader.loadAll({manifest:{SchemaVersion:2,Notes:[entries[0]]},notes:[old],meta:{driveRootId:'root'}} as any)
  expect(get).toHaveBeenCalledTimes(8);expect(max).toBe(4);expect(result.notes).toHaveLength(9);expect(result.notes.find(n=>n.NoteId==='0')).toBe(old)
 })
})
