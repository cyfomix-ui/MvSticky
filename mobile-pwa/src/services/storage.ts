import type { CloudManifest,CloudNoteDocument } from '../models/cloud'
export const DB_NAME='mvsticky-mobile-v2', DB_VERSION=5
const DB=DB_NAME, VERSION=DB_VERSION
let activeStorageAccount='unassigned'
export function setActiveStorageAccount(accountHash:string){activeStorageAccount=accountHash||'unassigned'}
export function getActiveStorageAccount(){return activeStorageAccount}
const accountKey=(category:string,id:string)=>`account:${activeStorageAccount}:${category}:${id}`
const accountPrefix=(category:string)=>`account:${activeStorageAccount}:${category}:`
export interface BoardPlacement { noteId:string;x:number;y:number;scale:number;rotation:number;zIndex:number;pinned:boolean;hidden:boolean;page?:number;viewportWidth?:number;viewportHeight?:number;updatedAt?:string }
export type BoardSyncState='clean'|'dirty'|'pendingLocalChange'|'refreshing'|'stale'|'corrupt-candidate'|'failed'
export interface CacheManifestMeta {accountHash:string;driveRootId:string;mediaRootId?:string;previewsRootId?:string;manifestFileId:string;manifestModifiedTime:string;manifestUpdatedAtUtc:string;schemaVersion:number;cachedAt:string;syncState:BoardSyncState;generation:string;revision:string}
export interface BoardCacheSnapshot {manifest:CloudManifest;notes:CloudNoteDocument[];meta:CacheManifestMeta}
function storageError(error:unknown){const e=error as DOMException;if(e?.name==='QuotaExceededError')return new Error('QuotaExceededError: 端末保存容量が不足しています');return error instanceof Error?error:new Error(String(error))}
function openDb():Promise<IDBDatabase>{return new Promise((resolve,reject)=>{let settled=false;const timer=setTimeout(()=>{if(!settled){settled=true;reject(new Error('IndexedDB open timeout: Safariプライベートモードまたは保存機能制限の可能性があります'))}},4500);const r=indexedDB.open(DB,VERSION);r.onupgradeneeded=()=>{const db=r.result;for(const name of ['notes','files','placements','previews','settings','uploads','layoutBackups','mediaCacheMeta','mediaCacheBlobs','pendingNotes','quarantine'])if(!db.objectStoreNames.contains(name))db.createObjectStore(name,{keyPath:'key'})};r.onsuccess=()=>{if(settled){r.result.close();return}settled=true;clearTimeout(timer);resolve(r.result)};r.onerror=()=>{if(settled)return;settled=true;clearTimeout(timer);reject(storageError(r.error??new Error('IndexedDBを開けませんでした')))};r.onblocked=()=>{if(settled)return;settled=true;clearTimeout(timer);reject(new Error('IndexedDB更新が他の画面によりブロックされています'))}})}
async function tx(store:string,mode:IDBTransactionMode,fn:(s:IDBObjectStore)=>IDBRequest){const db=await openDb();return await new Promise<any>((resolve,reject)=>{const t=db.transaction(store,mode),r=fn(t.objectStore(store));r.onsuccess=()=>resolve(r.result);r.onerror=()=>reject(storageError(r.error));t.onerror=()=>reject(storageError(t.error));t.oncomplete=()=>db.close()})}
function indexedDbCloneable(value:unknown,seen=new WeakMap<object,unknown>()):unknown{
  if(value==null||typeof value!=='object')return value
  if(value instanceof Blob)return new Blob([value],{type:value.type})
  if(value instanceof Date)return new Date(value.getTime())
  if(value instanceof ArrayBuffer)return value.slice(0)
  if(ArrayBuffer.isView(value))return new Uint8Array(value.buffer,value.byteOffset,value.byteLength).slice().buffer
  const object=value as Record<string,unknown>
  const cached=seen.get(object)
  if(cached)return cached
  if(Array.isArray(value)){
    const result:unknown[]=[];seen.set(object,result)
    for(const item of value)result.push(indexedDbCloneable(item,seen))
    return result
  }
  const result:Record<string,unknown>={};seen.set(object,result)
  for(const [key,item] of Object.entries(object))result[key]=indexedDbCloneable(item,seen)
  return result
}
export async function putValue(store:string,key:string,value:unknown,meta:Record<string,unknown>={}){
  const row=indexedDbCloneable({key,value,lastAccess:Date.now(),...meta})
  await tx(store,'readwrite',s=>s.put(row))
}
export async function getValue<T>(store:string,key:string):Promise<T|undefined>{const row=await tx(store,'readonly',s=>s.get(key));return row?.value as T|undefined}
export async function deleteValue(store:string,key:string){await tx(store,'readwrite',s=>s.delete(key))}
export async function getAllRows(store:string):Promise<any[]>{return await tx(store,'readonly',s=>s.getAll())??[]}
const manifestKey=(accountHash:string)=>`manifest:${accountHash}`
const activeKey=(accountHash:string)=>`activeGeneration:${accountHash}`
const noteKey=(accountHash:string,generation:string,noteId:string)=>`note:${accountHash}:${generation}:${noteId.toLowerCase()}`
function validDate(value:string){return Boolean(value)&&Number.isFinite(Date.parse(value))}
function validateSnapshot(manifest:CloudManifest,notes:CloudNoteDocument[]){if(!manifest||manifest.SchemaVersion<1||manifest.SchemaVersion>3||!validDate(manifest.UpdatedAtUtc))throw new Error('MANIFEST_INVALID');const ids=new Set<string>();for(const entry of manifest.Notes){if(!entry.NoteId||!validDate(entry.UpdatedAtUtc))throw new Error('MANIFEST_ENTRY_INVALID');ids.add(entry.NoteId.toLowerCase())}for(const note of notes){if(!note.NoteId||note.SchemaVersion<1||note.SchemaVersion>3||(!validDate(note.UpdatedAt)&&!validDate(note.CreatedAt)))throw new Error('NOTE_JSON_INVALID');if(!ids.has(note.NoteId.toLowerCase()))throw new Error('NOTE_NOT_IN_MANIFEST')}}
export async function commitBoardGeneration(accountHash:string,manifest:CloudManifest,notes:CloudNoteDocument[],meta:Omit<CacheManifestMeta,'accountHash'|'cachedAt'|'generation'>){validateSnapshot(manifest,notes);const generation=`${Date.now()}-${crypto.randomUUID()}`;const db=await openDb();await new Promise<void>((resolve,reject)=>{const t=db.transaction(['notes','settings'],'readwrite');const ns=t.objectStore('notes'),ss=t.objectStore('settings');for(const note of notes)ns.put({key:noteKey(accountHash,generation,note.NoteId),value:note,lastAccess:Date.now()});const fullMeta:CacheManifestMeta={...meta,accountHash,cachedAt:new Date().toISOString(),generation};ns.put({key:manifestKey(accountHash),value:manifest,lastAccess:Date.now(),meta:fullMeta});ss.put({key:activeKey(accountHash),value:generation,lastAccess:Date.now()});t.oncomplete=()=>{db.close();resolve()};t.onerror=()=>{db.close();reject(storageError(t.error))};t.onabort=()=>{db.close();reject(storageError(t.error??new Error('IndexedDB transaction aborted')))}})}
export async function loadCachedBoard(accountHash='anonymous'):Promise<BoardCacheSnapshot|null>{const manifestRow=(await tx('notes','readonly',s=>s.get(manifestKey(accountHash)))) as {value:CloudManifest;meta?:CacheManifestMeta}|undefined;if(!manifestRow)return null;const generation=await getValue<string>('settings',activeKey(accountHash));if(!generation||manifestRow.meta?.generation!==generation)return null;const rows=await getAllRows('notes');const notes=rows.filter(x=>String(x.key).startsWith(`note:${accountHash}:${generation}:`)).map(x=>x.value as CloudNoteDocument);validateSnapshot(manifestRow.value,notes);return{manifest:manifestRow.value,notes,meta:manifestRow.meta!}}
export async function loadSoleCachedBoard():Promise<BoardCacheSnapshot|null>{const rows=await getAllRows('notes');const manifests=rows.filter(x=>String(x.key).startsWith('manifest:')&&x.meta?.accountHash).sort((a,b)=>Date.parse(b.meta?.cachedAt||'')-Date.parse(a.meta?.cachedAt||''));const unique=[...new Map(manifests.map(x=>[String(x.meta.accountHash),x])).values()];if(unique.length!==1)return null;const accountHash=String(unique[0].meta.accountHash);return await loadCachedBoard(accountHash)}
export async function cacheBoard(manifest:CloudManifest,notes:CloudNoteDocument[],accountHash='anonymous',meta?:Partial<CacheManifestMeta>){await commitBoardGeneration(accountHash,manifest,notes,{driveRootId:meta?.driveRootId??'',mediaRootId:meta?.mediaRootId??'',previewsRootId:meta?.previewsRootId??'',manifestFileId:meta?.manifestFileId??'',manifestModifiedTime:meta?.manifestModifiedTime??manifest.UpdatedAtUtc,manifestUpdatedAtUtc:manifest.UpdatedAtUtc,schemaVersion:manifest.SchemaVersion,syncState:meta?.syncState??'clean',revision:meta?.revision??String((manifest as any).Generation??manifest.UpdatedAtUtc)})}
export async function cacheBoardNote(note:CloudNoteDocument,accountHash='anonymous'){const current=await loadCachedBoard(accountHash);const now=new Date().toISOString();const manifest:CloudManifest=current?{...current.manifest,UpdatedAtUtc:now,Notes:[...current.manifest.Notes.filter(x=>x.NoteId.toLowerCase()!==note.NoteId.toLowerCase()),{NoteId:note.NoteId,NotePath:`notes/${note.NoteId}.json`,UpdatedAtUtc:note.UpdatedAt||now}]}:{SchemaVersion:1,UpdatedAtUtc:now,Notes:[{NoteId:note.NoteId,NotePath:`notes/${note.NoteId}.json`,UpdatedAtUtc:note.UpdatedAt||now}]};await cacheBoard(manifest,[...(current?.notes??[]).filter(x=>x.NoteId.toLowerCase()!==note.NoteId.toLowerCase()),note],accountHash,{...(current?.meta??{}),syncState:'pendingLocalChange'})}

export interface CloudOverlayDraft { noteId:string;baseUpdatedAt:string;overlayItems:any[];savedAt:string;dirty:boolean }
export async function saveCloudOverlayDraft(noteId:string,baseUpdatedAt:string,overlayItems:any[]){const value:CloudOverlayDraft={noteId,baseUpdatedAt,overlayItems,savedAt:new Date().toISOString(),dirty:true};await putValue('pendingNotes',accountKey('overlayDraft',noteId.toLowerCase()),value,{accountHash:activeStorageAccount})}
export async function loadCloudOverlayDraft(noteId:string):Promise<CloudOverlayDraft|undefined>{return await getValue<CloudOverlayDraft>('pendingNotes',accountKey('overlayDraft',noteId.toLowerCase()))}
export async function deleteCloudOverlayDraft(noteId:string){await deleteValue('pendingNotes',accountKey('overlayDraft',noteId.toLowerCase()))}
export async function removeCachedBoardNote(noteId:string,accountHash='anonymous'){const current=await loadCachedBoard(accountHash);if(!current)return;await cacheBoard({...current.manifest,UpdatedAtUtc:new Date().toISOString(),Notes:current.manifest.Notes.filter(x=>x.NoteId.toLowerCase()!==noteId.toLowerCase())},current.notes.filter(x=>x.NoteId.toLowerCase()!==noteId.toLowerCase()),accountHash,{...current.meta,syncState:'clean'})}
export async function migrateLegacyCache(){const legacy=await getValue<CloudManifest>('notes','manifest');if(!legacy)return false;await putValue('quarantine','legacy:manifest',{manifest:legacy,foundAt:new Date().toISOString(),owner:'unverified'});await deleteValue('notes','manifest');await putValue('settings','legacyCacheUnassigned',{foundAt:new Date().toISOString(),noteCount:legacy.Notes?.length??0,quarantined:true});return true}
export async function storagePersistenceStatus(){try{return{supported:Boolean(navigator.storage?.persist),persisted:await navigator.storage?.persisted?.()??false}}catch(error){return{supported:false,persisted:false,error:String(error)}}}
export async function requestStoragePersistence(){if(!navigator.storage?.persist)return{supported:false,granted:false};try{return{supported:true,granted:await navigator.storage.persist()}}catch(error){return{supported:true,granted:false,error:String(error)}}}
export async function saveBoardDateDescending(value:boolean){await putValue('settings',accountKey('settings','boardDateDescending'),value)}
export async function loadBoardDateDescending():Promise<boolean>{return (await getValue<boolean>('settings',accountKey('settings','boardDateDescending')))??true}
export async function saveBoardNameDescending(value:boolean){await putValue('settings',accountKey('settings','boardNameDescending'),value)}
export async function loadBoardNameDescending():Promise<boolean>{return (await getValue<boolean>('settings',accountKey('settings','boardNameDescending')))??false}
export async function savePlacement(p:BoardPlacement){await putValue('placements',accountKey('placement',p.noteId),p,{accountHash:activeStorageAccount})}
export async function loadPlacements():Promise<BoardPlacement[]>{return (await getAllRows('placements')).filter(x=>String(x.key).startsWith(accountPrefix('placement'))).map(x=>x.value)}
export async function clearAppCache(){const db=await openDb();await Promise.all(['notes','files','previews'].map(name=>new Promise<void>((res,rej)=>{const t=db.transaction(name,'readwrite'),r=t.objectStore(name).clear();r.onsuccess=()=>res();r.onerror=()=>rej(r.error)})));db.close()}
export async function estimateUsage(){const e=await navigator.storage?.estimate?.();return {usage:e?.usage??0,quota:e?.quota??0}}
export async function enforcePreviewLimit(maxBytes=80*1024*1024){const rows=(await getAllRows('previews')).sort((a,b)=>(a.lastAccess??0)-(b.lastAccess??0));let total=rows.reduce((n,r)=>n+(r.size??0),0);for(const r of rows){if(total<=maxBytes)break;await deleteValue('previews',r.key);total-=r.size??0}}
export interface BoardViewport { x:number; y:number; scale:number }
export async function saveBoardViewport(v:BoardViewport){await putValue('settings',accountKey('settings','boardViewport'),v)}
export async function loadBoardViewport():Promise<BoardViewport>{return (await getValue<BoardViewport>('settings',accountKey('settings','boardViewport')))??{x:0,y:0,scale:1}}
export type BoardLayoutMode = 'date'|'name'|'random'|'custom'
export interface BoardLayoutProfile {mode:BoardLayoutMode;placements:BoardPlacement[];viewport:BoardViewport;savedAt:string}
export async function saveBoardLayoutMode(mode:BoardLayoutMode){await putValue('settings',accountKey('settings','boardLayoutMode'),mode)}
export async function loadBoardLayoutMode():Promise<BoardLayoutMode>{return (await getValue<BoardLayoutMode>('settings',accountKey('settings','boardLayoutMode')))??'date'}
export async function saveBoardLayoutProfile(mode:BoardLayoutMode,placements:BoardPlacement[],viewport:BoardViewport){await putValue('settings',accountKey('layoutProfile',mode),{mode,placements:placements.map(x=>({...x})),viewport:{...viewport},savedAt:new Date().toISOString()} satisfies BoardLayoutProfile)}
export async function loadBoardLayoutProfile(mode:BoardLayoutMode):Promise<BoardLayoutProfile|undefined>{return await getValue<BoardLayoutProfile>('settings',accountKey('layoutProfile',mode))}
export async function clearBoardLayoutProfiles(){for(const mode of ['date','name','random','custom'] as BoardLayoutMode[])await deleteValue('settings',accountKey('layoutProfile',mode));await deleteValue('settings',accountKey('settings','boardLayoutMode'))}
export interface PendingUpload { uploadId:string; createdAt:string; title:string; status:'waiting'|'uploading'|'failed'|'complete'; files:{name:string;size:number;type:string}[] }
export async function savePendingUpload(v:PendingUpload){await putValue('uploads',accountKey('upload',v.uploadId),v,{accountHash:activeStorageAccount})}
export async function loadPendingUploads():Promise<PendingUpload[]>{return (await getAllRows('uploads')).filter(x=>String(x.key).startsWith(accountPrefix('upload'))).map(x=>x.value)}
export type ViewMode = 'board'|'flip'|'settings'|'add'|'organize'
export interface SessionState { mode:ViewMode; selectedNoteId?:string; detailFace?:number; selectedMediaPath?:string; volume?:number }
export async function saveSessionState(v:SessionState){await putValue('settings',accountKey('settings','sessionState'),v)}
export async function loadSessionState():Promise<SessionState|undefined>{return await getValue<SessionState>('settings',accountKey('settings','sessionState'))}
export async function clearPlacementsOnly(){const db=await openDb();await new Promise<void>((resolve,reject)=>{const t=db.transaction(['placements','settings'],'readwrite');const ps=t.objectStore('placements'),ss=t.objectStore('settings');const req=ps.getAllKeys();req.onsuccess=()=>{for(const key of req.result)if(String(key).startsWith(accountPrefix('placement')))ps.delete(key)};ss.delete(accountKey('settings','boardViewport'));t.oncomplete=()=>resolve();t.onerror=()=>reject(t.error)});db.close()}
export async function countStore(store:string){return (await getAllRows(store)).length}
export async function backupPlacements(items:BoardPlacement[]){await putValue('layoutBackups',accountKey('layoutBackup',String(Date.now())),items,{accountHash:activeStorageAccount})}
export async function getDbVersion(){const db=await openDb();const v=db.version;db.close();return v}

export async function estimateAccountUsage(accountHash=activeStorageAccount){let bytes=0,items=0;for(const store of ['notes','files','placements','previews','settings','uploads','pendingNotes','layoutBackups','mediaCacheMeta','mediaCacheBlobs']){for(const row of await getAllRows(store)){const key=String(row.key??'');if(key.includes(`:${accountHash}:`)||row.accountHash===accountHash||row.meta?.accountHash===accountHash){items++;try{bytes+=new Blob([JSON.stringify(row.value??row)]).size}catch{}}}}return{accountHash,bytes,items}}
export async function clearCurrentAccountCache(){const prefix=`account:${activeStorageAccount}:`;const db=await openDb();const stores=['notes','files','placements','previews','settings','uploads','pendingNotes','layoutBackups','mediaCacheMeta','mediaCacheBlobs'];await Promise.all(stores.map(store=>new Promise<void>((resolve,reject)=>{const t=db.transaction(store,'readwrite'),os=t.objectStore(store),r=os.getAllKeys();r.onsuccess=()=>{for(const key of r.result){const text=String(key);if(text.startsWith(prefix)||text.includes(`:${activeStorageAccount}:`))os.delete(key)}};t.oncomplete=()=>resolve();t.onerror=()=>reject(t.error)})));db.close()}
export async function clearAllAccountCaches(){const db=await openDb();const stores=['notes','files','placements','previews','settings','uploads','pendingNotes','layoutBackups','mediaCacheMeta','mediaCacheBlobs'];await Promise.all(stores.map(store=>new Promise<void>((resolve,reject)=>{const t=db.transaction(store,'readwrite'),r=t.objectStore(store).clear();r.onsuccess=()=>resolve();r.onerror=()=>reject(r.error)})));db.close()}
