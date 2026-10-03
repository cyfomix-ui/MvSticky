import type { DriveFile } from '../models/cloud'
import { deleteValue, getAllRows, getValue, putValue } from './storage'

export type MediaCacheState = 'not-cached'|'queued'|'downloading'|'paused'|'cached'|'validating'|'stale'|'failed'|'quota-exceeded'|'deleting'
export type MediaStorageBackend = 'opfs'|'indexeddb'
export type MediaCacheKind = 'audio'|'video'|'image'|'thumbnail'|'subtitle'|'other'
export type MediaStorageClass = 'device-media'|'thumbnail-cache'
export interface MediaCacheRecord {
  cacheId:string
  accountHash:string
  noteId:string
  driveFileId:string
  fileName:string
  mimeType:string
  mediaKind:MediaCacheKind
  size:number
  modifiedTime:string
  md5Checksum:string
  storageBackend:MediaStorageBackend
  storagePath:string
  cacheState:MediaCacheState
  downloadedBytes:number
  createdAt:string
  cachedAt:string
  lastAccessedAt:string
  lastPlayedAt:string
  playCount:number
  pinned:boolean
  offlineAvailable:boolean
  validationState:'unknown'|'valid'|'invalid'
  lastErrorCode:string
  retryCount:number
  explicitSave:boolean
  storageClass?:MediaStorageClass
  lastUseMode?:'device'|'temporary'
}
export interface MediaCacheUsage {
  bytes:number
  cached:number
  downloading:number
  failed:number
  byKind:Record<MediaCacheKind,number>
}

export const MEDIA_CACHE_LIMIT_KEY='mediaCacheLimitBytes'
export const LEGACY_AUDIO_CACHE_LIMIT_KEY='audioCacheLimitBytes'
const META='mediaCacheMeta'
const BLOBS='mediaCacheBlobs'
const SCHEMA=1
const STORAGE_MARGIN_BYTES=16*1024*1024
const STORAGE_MARGIN_RATIO=.15
export type MediaResolveResult={blob:Blob;contentType:string;file:DriveFile;cacheHit:boolean;stale:boolean;cachePending?:boolean;storedOnDevice:boolean;temporary:boolean;storageWarning?:string}
const inFlight=new Map<string,Promise<MediaResolveResult>>()

function iso(){return new Date().toISOString()}
function safePart(v:string){return v.replace(/[^a-zA-Z0-9._-]/g,'_').slice(0,120)}
function isThumbnailName(name:string){return name.startsWith('preview-')||name.startsWith('thumbnail_')||name.startsWith('tag_')||name.startsWith('frame_')||name.includes('/previews/')}
function emitCacheState(file:DriveFile,state:MediaCacheState,detail:Record<string,unknown>={}){window.dispatchEvent(new CustomEvent('mvsticky-media-cache-state',{detail:{driveFileId:file.id,state,...detail}}))}
export function inferMediaKind(fileName:string,mimeType=''):MediaCacheKind{
  const lowerName=fileName.toLowerCase(),lowerMime=mimeType.toLowerCase()
  if(lowerName.endsWith('.srt')||lowerMime.includes('subrip')||lowerMime.startsWith('text/vtt'))return 'subtitle'
  if(lowerMime.startsWith('audio/'))return 'audio'
  if(lowerMime.startsWith('video/'))return 'video'
  if(lowerMime.startsWith('image/'))return isThumbnailName(lowerName)?'thumbnail':'image'
  const ext=lowerName.split('.').pop()??''
  if(['mp3','m4a','aac','wav','ogg','flac','wma'].includes(ext))return 'audio'
  if(['mp4','mkv','mov','avi','webm','wmv','m4v'].includes(ext))return 'video'
  if(['jpg','jpeg','png','gif','bmp','webp','tif','tiff','heic'].includes(ext))return isThumbnailName(lowerName)?'thumbnail':'image'
  return 'other'
}
function storageClassFor(kind:MediaCacheKind):MediaStorageClass{return kind==='thumbnail'?'thumbnail-cache':'device-media'}
function normalizeRecord(record:MediaCacheRecord):MediaCacheRecord{
  if(!record.mediaKind)record.mediaKind=inferMediaKind(record.fileName,record.mimeType)
  if(!record.storageClass)record.storageClass=storageClassFor(record.mediaKind)
  if(record.storageClass==='device-media')record.explicitSave=true
  return record
}
function isPlaybackKind(kind:MediaCacheKind){return kind==='audio'||kind==='video'}
export async function hashAccount(stableId:string){const data=new TextEncoder().encode(stableId||'anonymous'),hash=await crypto.subtle.digest('SHA-256',data);return Array.from(new Uint8Array(hash)).map(x=>x.toString(16).padStart(2,'0')).join('').slice(0,32)}
export function cacheIdFor(accountHash:string,file:DriveFile){return `${SCHEMA}:${accountHash}:${file.id}:${file.md5Checksum||file.modifiedTime||'unknown'}`}
function opfsSupported(){return Boolean(navigator.storage?.getDirectory)}
async function opfsRoot(){return await navigator.storage.getDirectory!()}
async function writeOpfs(path:string,blob:Blob){const root=await opfsRoot(),dir=await root.getDirectoryHandle('mvsticky-media-v1',{create:true}),tmpName=`${path}.part`,tmp=await dir.getFileHandle(tmpName,{create:true}),writer=await tmp.createWritable();await writer.write(blob);await writer.close();const tempFile=await tmp.getFile();if(tempFile.size!==blob.size)throw new Error('CACHE_SIZE_MISMATCH');const final=await dir.getFileHandle(path,{create:true}),finalWriter=await final.createWritable();await finalWriter.write(tempFile);await finalWriter.close();await dir.removeEntry(tmpName).catch(()=>{});return path}
async function readOpfs(path:string){const root=await opfsRoot(),dir=await root.getDirectoryHandle('mvsticky-media-v1');return await(await dir.getFileHandle(path)).getFile()}
async function deleteOpfs(path:string){try{const root=await opfsRoot(),dir=await root.getDirectoryHandle('mvsticky-media-v1');await dir.removeEntry(path)}catch{}}
function quotaExceeded(error:unknown){return (error as DOMException)?.name==='QuotaExceededError'||String((error as Error)?.message||error).includes('QuotaExceededError')}
async function canPersist(bytes:number){
  try{
    const estimate=await navigator.storage?.estimate?.()
    if(!estimate?.quota)return true
    const available=Math.max(0,estimate.quota-(estimate.usage??0))
    const required=Math.ceil(Math.max(0,bytes)*(1+STORAGE_MARGIN_RATIO)+STORAGE_MARGIN_BYTES)
    return available>=required
  }catch{return true}
}

export class MediaCacheService{
  async getRecord(accountHash:string,driveFileId:string){const rows=await getAllRows(META);return rows.map(x=>normalizeRecord(x.value as MediaCacheRecord)).filter(x=>x.accountHash===accountHash&&x.driveFileId===driveFileId).sort((a,b)=>b.modifiedTime.localeCompare(a.modifiedTime))[0]}
  async list(accountHash?:string){const rows=await getAllRows(META);return rows.map(x=>normalizeRecord(x.value as MediaCacheRecord)).filter(x=>!accountHash||x.accountHash===accountHash)}
  async getLimitBytes(){return(await getValue<number>('settings',MEDIA_CACHE_LIMIT_KEY))??(await getValue<number>('settings',LEGACY_AUDIO_CACHE_LIMIT_KEY))??1024*1024*1024}
  private async readRecordBlob(record:MediaCacheRecord){return record.storageBackend==='opfs'?await readOpfs(record.storagePath):await getValue<Blob>(BLOBS,record.storagePath)}
  async getStored(accountHash:string,file:DriveFile,mimeType=''):Promise<MediaResolveResult|null>{const exact=await getValue<MediaCacheRecord>(META,cacheIdFor(accountHash,file)),record=exact?normalizeRecord(exact):await this.getRecord(accountHash,file.id);if(!record?.offlineAvailable||record.cacheState!=='cached')return null;try{const blob=await this.readRecordBlob(record);if(!blob||blob.size!==record.size)return null;record.lastAccessedAt=iso();record.lastUseMode='device';await putValue(META,record.cacheId,record).catch(()=>{});return{blob,contentType:record.mimeType||mimeType,file,cacheHit:true,stale:record.cacheId!==cacheIdFor(accountHash,file),storedOnDevice:true,temporary:false} satisfies MediaResolveResult}catch{return null}}
  async resolve(accountHash:string,noteId:string,file:DriveFile,mimeType:string,fetcher:()=>Promise<{blob:Blob;contentType:string}>,options:{onProgress?:(loaded:number,total:number)=>void;kind?:MediaCacheKind}={}):Promise<MediaResolveResult>{
    const cacheId=cacheIdFor(accountHash,file),mediaKind=options.kind??inferMediaKind(file.name,mimeType||file.mimeType||''),storageClass=storageClassFor(mediaKind)
    const existingRaw=await getValue<MediaCacheRecord>(META,cacheId),existing=existingRaw?normalizeRecord(existingRaw):undefined
    if(existing?.cacheState==='cached'&&existing.offlineAvailable){
      try{const blob=await this.readRecordBlob(existing);if(blob&&blob.size===existing.size){existing.lastAccessedAt=iso();existing.lastUseMode='device';if(isPlaybackKind(existing.mediaKind)){existing.lastPlayedAt=iso();existing.playCount++}await putValue(META,cacheId,existing).catch(()=>{});return{blob,contentType:existing.mimeType||mimeType,file,cacheHit:true,stale:false,storedOnDevice:true,temporary:false}}}catch{}
    }
    const older=await this.getRecord(accountHash,file.id)
    if(older?.offlineAvailable&&!navigator.onLine){
      try{const blob=await this.readRecordBlob(older);if(blob&&blob.size===older.size){older.lastAccessedAt=iso();older.lastUseMode='device';await putValue(META,older.cacheId,older).catch(()=>{});return{blob,contentType:older.mimeType||mimeType,file,cacheHit:true,stale:older.cacheId!==cacheId,storedOnDevice:true,temporary:false}}}catch{}
    }
    if(!navigator.onLine)throw new Error('MEDIA_NOT_CACHED')
    const active=inFlight.get(cacheId);if(active)return active
    const promise=(async()=>{
      const now=iso(),record:MediaCacheRecord=existing??{cacheId,accountHash,noteId,driveFileId:file.id,fileName:file.name,mimeType:mimeType||file.mimeType||'',mediaKind,size:Number(file.size||0),modifiedTime:file.modifiedTime||'',md5Checksum:file.md5Checksum||'',storageBackend:'indexeddb',storagePath:cacheId,cacheState:'downloading',downloadedBytes:0,createdAt:now,cachedAt:'',lastAccessedAt:now,lastPlayedAt:'',playCount:0,pinned:false,offlineAvailable:false,validationState:'unknown',lastErrorCode:'',retryCount:0,explicitSave:storageClass==='device-media',storageClass,lastUseMode:'temporary'}
      record.mediaKind=mediaKind;record.storageClass=storageClass;record.explicitSave=storageClass==='device-media';record.cacheState='downloading';record.lastErrorCode='';record.offlineAvailable=false;await putValue(META,cacheId,record);emitCacheState(file,'downloading')
      try{
        const expected=Number(file.size||0),preflight=storageClass==='thumbnail-cache'||await canPersist(expected),result=await fetcher();if(!result.blob.size||(expected>0&&result.blob.size!==expected))throw new Error('CACHE_SIZE_MISMATCH')
        record.lastAccessedAt=iso();if(isPlaybackKind(mediaKind)){record.lastPlayedAt=iso();record.playCount++}record.downloadedBytes=result.blob.size
        if(!preflight&&storageClass==='device-media'){
          record.cacheState='quota-exceeded';record.lastErrorCode='DEVICE_STORAGE_INSUFFICIENT';record.lastUseMode='temporary';record.offlineAvailable=false;await putValue(META,cacheId,record);emitCacheState(file,'quota-exceeded',{temporary:true});return{blob:result.blob,contentType:result.contentType,file,cacheHit:false,stale:false,storedOnDevice:false,temporary:true,storageWarning:'端末の空き容量が不足しているため、今回はDriveから再生しています。'}
        }
        if(storageClass==='device-media')try{await this.persist()}catch{}
        try{await this.storeDownloadedBlob(record,result.blob,result.contentType,file,accountHash)}catch(error){
          if(storageClass==='device-media'&&quotaExceeded(error)){record.cacheState='quota-exceeded';record.lastErrorCode='QuotaExceededError';record.lastUseMode='temporary';record.offlineAvailable=false;await putValue(META,cacheId,record);emitCacheState(file,'quota-exceeded',{temporary:true});return{blob:result.blob,contentType:result.contentType,file,cacheHit:false,stale:false,storedOnDevice:false,temporary:true,storageWarning:'端末の空き容量が不足しているため、今回はDriveから再生しています。'}}
          throw error
        }
        return{blob:result.blob,contentType:result.contentType,file,cacheHit:false,stale:false,storedOnDevice:true,temporary:false}
      }catch(e){record.cacheState=quotaExceeded(e)?'quota-exceeded':'failed';record.lastErrorCode=e instanceof Error?e.message:'CACHE_FAILED';record.retryCount++;record.offlineAvailable=false;await putValue(META,cacheId,record);emitCacheState(file,record.cacheState);if(mediaKind==='thumbnail'&&older?.offlineAvailable){try{const fallback=await this.readRecordBlob(older);if(fallback){return{blob:fallback,contentType:older.mimeType||mimeType,file,cacheHit:true,stale:true,storedOnDevice:true,temporary:false}}}catch{}}throw e}
      finally{inFlight.delete(cacheId)}
    })()
    inFlight.set(cacheId,promise);return promise
  }
  private async storeDownloadedBlob(record:MediaCacheRecord,blob:Blob,contentType:string,file:DriveFile,accountHash:string){
    record.cacheState='downloading';await putValue(META,record.cacheId,record);const path=safePart(`${accountHash}_${file.id}_${file.modifiedTime||'v'}`)
    if(opfsSupported()){try{await writeOpfs(path,blob);record.storageBackend='opfs';record.storagePath=path}catch(e){if(quotaExceeded(e))throw e;await putValue(BLOBS,record.cacheId,blob,{size:blob.size,accountHash});record.storageBackend='indexeddb';record.storagePath=record.cacheId}}
    else{await putValue(BLOBS,record.cacheId,blob,{size:blob.size,accountHash});record.storageBackend='indexeddb';record.storagePath=record.cacheId}
    record.size=blob.size;record.mimeType=contentType||record.mimeType||blob.type;record.mediaKind=record.mediaKind||inferMediaKind(record.fileName,record.mimeType);record.storageClass=storageClassFor(record.mediaKind);record.explicitSave=record.storageClass==='device-media';record.cacheState='cached';record.cachedAt=iso();record.offlineAvailable=true;record.validationState='valid';record.downloadedBytes=blob.size;record.lastUseMode='device';await putValue(META,record.cacheId,record);if(record.storageClass==='thumbnail-cache')await this.enforceLimit(accountHash);emitCacheState(file,'cached',{temporary:false})
  }
  async markStale(accountHash:string,file:DriveFile){const old=await this.getRecord(accountHash,file.id);if(old&&old.modifiedTime!==file.modifiedTime){old.cacheState='stale';old.validationState='unknown';await putValue(META,old.cacheId,old)}}
  async remove(record:MediaCacheRecord){record.cacheState='deleting';await putValue(META,record.cacheId,record);if(record.storageBackend==='opfs')await deleteOpfs(record.storagePath);else await deleteValue(BLOBS,record.storagePath);await deleteValue(META,record.cacheId)}
  async clearAccount(accountHash:string){for(const r of await this.list(accountHash))await this.remove(r)}
  async usage(accountHash?:string):Promise<MediaCacheUsage>{const rows=await this.list(accountHash),cachedRows=rows.filter(x=>x.cacheState==='cached'),byKind:Record<MediaCacheKind,number>={audio:0,video:0,image:0,thumbnail:0,subtitle:0,other:0};for(const row of cachedRows)byKind[row.mediaKind]=(byKind[row.mediaKind]??0)+1;return{bytes:cachedRows.reduce((n,x)=>n+x.size,0),cached:cachedRows.length,downloading:rows.filter(x=>x.cacheState==='downloading'||x.cacheState==='queued').length,failed:rows.filter(x=>x.cacheState==='failed'||x.cacheState==='quota-exceeded').length,byKind}}
  async enforceLimit(accountHash:string){
    const setting=await this.getLimitBytes(),estimate=await navigator.storage?.estimate?.(),safe=Math.min(setting,Math.floor((estimate?.quota||1024*1024*1024)*.25))
    const list=(await this.list(accountHash)).filter(x=>x.cacheState==='cached'&&x.storageClass==='thumbnail-cache');let total=list.reduce((n,x)=>n+x.size,0)
    for(const r of list.filter(x=>!x.pinned).sort((a,b)=>a.lastAccessedAt.localeCompare(b.lastAccessedAt))){if(total<=safe)break;await this.remove(r);total-=r.size}
  }
  async persist(){if(!navigator.storage?.persisted||!navigator.storage?.persist)return'unsupported' as const;if(await navigator.storage.persisted())return'enabled' as const;return await navigator.storage.persist()?'enabled' as const:'denied' as const}
}
export const mediaCacheService=new MediaCacheService()
