import type { CloudManifest,CloudManifestNote,CloudNoteDocument,CloudMediaReference,DriveFile,DriveListResponse } from '../models/cloud'
import { parseManifest,parseNote } from '../models/cloud'
import { AppError,createDriveError } from './errors'
import { escapeDriveQuery,parseMediaRelativePath } from './path'
import { getValue,putValue,type BoardCacheSnapshot } from './storage'
import { mediaCacheService } from './mediaCache'
import { beginTransfer,finishTransfer,registerTransferAbort,transferCategory,updateTransfer } from './transferProgress'
import { compareAuthoritativeRoot,selectAuthoritativeRoot,type RootSelectionCandidate } from './rootSelection'
import { clearCanonicalDriveRoot,setCanonicalDriveRoot } from './canonicalRoot'
import { mapConcurrent } from './mapConcurrent'
import { APP_VERSION } from '../version'
import { buildDriveHealthSummary,isManifestOrphanJson,makeManifestEntry,mediaKindForNote,nextGeneration,referencedManifestSets,validateOrphanCandidate,type DriveHealthSummary,type DriveRecoveryCommitResult,type DriveRecoveryProgress,type DriveSelfRepairResult,type OrphanRecoveryCandidate,type OrphanRecoveryResult } from './driveRecovery'
import { shouldBlockLargeMediaAutoDownload,type MediaLoadOptions } from './mediaPolicy'
const base='https://www.googleapis.com/drive/v3/files'
const uploadBase='https://www.googleapis.com/upload/drive/v3/files'
const folderMime='application/vnd.google-apps.folder'
export interface RootCandidate extends RootSelectionCandidate{root:DriveFile;manifestFile:DriveFile;manifest:CloudManifest;mediaId:string;previewsId:string;notesId:string;noteFiles:DriveFile[]}
export interface PreviewResolveHint{driveFileId?:string;modifiedTime?:string;md5Checksum?:string;revision?:string;generatedAtUtc?:string}
export interface DriveDiagnosticSnapshot{accountHash:string;selectedRootId:string;selectedManifestFileId:string;selectionReason:string;candidates:RootCandidate[];cache:BoardCacheSnapshot|null}
export function manifestContentSignature(manifest:CloudManifest){return JSON.stringify({generation:manifest.Generation??'',revisionId:manifest.RevisionId??'',updatedAtUtc:manifest.UpdatedAtUtc??'',notes:[...(manifest.Notes??[])].map(entry=>({noteId:entry.NoteId,updatedAtUtc:entry.UpdatedAtUtc??'',modifiedTime:entry.ModifiedTime??'',driveFileId:entry.DriveFileId??'',notePath:entry.NotePath??''})).sort((a,b)=>a.noteId.localeCompare(b.noteId))})}
export function compareRootCandidates(a:RootCandidate,b:RootCandidate){return compareAuthoritativeRoot(a,b)}
export function selectRootCandidate(candidates:RootCandidate[],_cached?:BoardCacheSnapshot|null){return selectAuthoritativeRoot(candidates).selected}
function safeDateName(){const d=new Date();return d.toISOString().replace(/[-:]/g,'').replace(/\.\d+Z$/,'Z').replace('T','-')}
function notePathName(entry:CloudManifestNote){return (entry.NotePath||'').split('/').pop()?.toLowerCase()||`${entry.NoteId.toLowerCase()}.json`}
function manifestFileName(noteId:string){return `${noteId}.json`}
export class DriveReader{
 private mediaRootIds:string[]=[];private previewRootIds:string[]=[];private diagnostic:DriveDiagnosticSnapshot|null=null
 constructor(private readonly token:()=>string|null,private readonly onUnauthorized?:()=>void,private readonly accountHash:()=>Promise<string>=async()=> 'anonymous'){}
 resetAccountContext(){this.mediaRootIds=[];this.previewRootIds=[];this.diagnostic=null}
 private async request(url:string,init:RequestInit={}){const token=this.token();if(!token)throw new AppError('NOT_AUTHENTICATED','Google Drive未接続です。');if(!navigator.onLine)throw new AppError('OFFLINE','オフラインです。前回保存データを表示します。');const headers=new Headers(init.headers);headers.set('Authorization',`Bearer ${token}`);const controller=init.signal?null:new AbortController();const cancel=()=>controller?.abort();if(controller)addEventListener('mvsticky-account-activity-cancel',cancel,{once:true});let response:Response;try{response=await fetch(url,{...init,signal:init.signal??controller?.signal,headers,cache:'no-store'})}finally{if(controller)removeEventListener('mvsticky-account-activity-cancel',cancel)};if(response.status===401)this.onUnauthorized?.();if(!response.ok)throw await createDriveError(response);return response}
 private async listFiles(query:URLSearchParams){
  const files:DriveFile[]=[];let pageToken:string|undefined
  do{if(pageToken)query.set('pageToken',pageToken);const page=await(await this.request(`${base}?${query}`)).json() as DriveListResponse;files.push(...(page.files??[]));pageToken=page.nextPageToken}while(pageToken)
  return files
 }
 async listByParent(parentId:string,name?:string){const conditions=[`'${escapeDriveQuery(parentId)}' in parents`,'trashed = false'];if(name)conditions.push(`name = '${escapeDriveQuery(name)}'`);const query=new URLSearchParams({spaces:'appDataFolder',q:conditions.join(' and '),fields:'nextPageToken,files(id,name,mimeType,modifiedTime,md5Checksum,size,parents)',pageSize:'1000'});return await this.listFiles(query)}
 async listRoot(name:string){const query=new URLSearchParams({spaces:'appDataFolder',q:`name = '${escapeDriveQuery(name)}' and 'appDataFolder' in parents and trashed = false`,fields:'nextPageToken,files(id,name,mimeType,modifiedTime,md5Checksum,size,parents)',pageSize:'100'});return await this.listFiles(query)}
 private async createMetadata(name:string,parentId:string,mimeType?:string){const metadata:{name:string;parents:string[];mimeType?:string}={name,parents:[parentId]};if(mimeType)metadata.mimeType=mimeType;return await (await this.request(`${base}?fields=id,name,mimeType,modifiedTime,md5Checksum,size,parents`,{method:'POST',headers:{'Content-Type':'application/json; charset=UTF-8'},body:JSON.stringify(metadata)})).json() as DriveFile}
 private async ensureFolder(name:string,parentId:string){const existing=(await this.listByParent(parentId,name)).filter(x=>x.mimeType===folderMime).sort((a,b)=>a.id.localeCompare(b.id))[0];return existing??await this.createMetadata(name,parentId,folderMime)}
 private async createFile(name:string,parentId:string){return await this.createMetadata(name,parentId)}
 private async putBlob(fileId:string,blob:Blob,contentType:string,fileName='data.bin'){const task=beginTransfer({direction:'upload',category:transferCategory(fileName,contentType),fileName,totalBytes:blob.size});try{updateTransfer(task,0,blob.size);const response=await this.request(`${uploadBase}/${encodeURIComponent(fileId)}?uploadType=media&fields=id,name,mimeType,modifiedTime,md5Checksum,size,parents`,{method:'PATCH',headers:{'Content-Type':contentType||'application/octet-stream'},body:blob});updateTransfer(task,blob.size,blob.size);finishTransfer(task);return await response.json() as DriveFile}catch(error){finishTransfer(task,(error as DOMException)?.name==='AbortError'?'cancelled':'failed',error instanceof Error?error.message:String(error));throw error}}
 private async putJsonFile(fileId:string,value:unknown,fileName='manifest.json'){return await this.putBlob(fileId,new Blob([JSON.stringify(value,null,2)],{type:'application/json'}),'application/json',fileName)}
 async getJson<T>(id:string,fileName='data.json',noteId=''){const controller=new AbortController(),response=await this.request(`${base}/${encodeURIComponent(id)}?alt=media`,{signal:controller.signal});const total=Number(response.headers.get('content-length')||0),task=beginTransfer({direction:'download',category:transferCategory(fileName,'application/json'),fileName,noteId,totalBytes:total});registerTransferAbort(task,controller);try{if(!response.body){const text=await response.text();updateTransfer(task,new TextEncoder().encode(text).byteLength,total);finishTransfer(task);return JSON.parse(text) as T}const reader=response.body.getReader(),decoder=new TextDecoder(),parts:string[]=[];let loaded=0;while(true){const{done,value}=await reader.read();if(done)break;if(value){loaded+=value.byteLength;parts.push(decoder.decode(value,{stream:true}));updateTransfer(task,loaded,total)}}parts.push(decoder.decode());finishTransfer(task);return JSON.parse(parts.join('')) as T}catch(error){finishTransfer(task,(error as DOMException)?.name==='AbortError'?'cancelled':'failed',error instanceof Error?error.message:String(error));throw error}}
 async getBlob(id:string,onProgress?:(loaded:number,total:number)=>void,meta:{fileName?:string;noteId?:string;mimeType?:string}={}){const controller=new AbortController(),response=await this.request(`${base}/${encodeURIComponent(id)}?alt=media`,{signal:controller.signal});const total=Number(response.headers.get('content-length')||0),contentType=response.headers.get('content-type')||meta.mimeType||'',task=beginTransfer({direction:'download',category:transferCategory(meta.fileName||'',contentType),fileName:meta.fileName||'',noteId:meta.noteId||'',totalBytes:total});registerTransferAbort(task,controller);try{if(!response.body){const blob=await response.blob();onProgress?.(blob.size,total||blob.size);updateTransfer(task,blob.size,total);finishTransfer(task);return{blob,contentType}}const reader=response.body.getReader(),chunks:ArrayBuffer[]=[];let loaded=0;while(true){const{done,value}=await reader.read();if(done)break;if(value){chunks.push(value.buffer.slice(value.byteOffset,value.byteOffset+value.byteLength) as ArrayBuffer);loaded+=value.byteLength;onProgress?.(loaded,total);updateTransfer(task,loaded,total)}}const blob=new Blob(chunks,{type:contentType||'application/octet-stream'});onProgress?.(blob.size,total||blob.size);updateTransfer(task,blob.size,total);finishTransfer(task);return{blob,contentType}}catch(error){finishTransfer(task,(error as DOMException)?.name==='AbortError'?'cancelled':'failed',error instanceof Error?error.message:String(error));throw error}}
 async resolveContentRoots(preferredRootId=''){
  const owner=await this.accountHash(),saved=await getValue<{rootId:string;mediaId:string;previewsId:string}>('settings',`contentRoots:${owner}`)
  if(saved&&(!preferredRootId||saved.rootId===preferredRootId)){this.mediaRootIds=[saved.mediaId].filter(Boolean);this.previewRootIds=[saved.previewsId].filter(Boolean);return saved}
  const roots=(await this.listRoot('MvSticky')).filter(x=>x.mimeType===folderMime)
  if(!roots.length)throw new AppError('MVSTICKY_FOLDER_NOT_FOUND','MvStickyのDrive保存先が見つかりません。')
  const ordered=[...roots].sort((a,b)=>{if(a.id===preferredRootId)return-1;if(b.id===preferredRootId)return 1;return (b.modifiedTime||'').localeCompare(a.modifiedTime||'')||a.id.localeCompare(b.id)})
  for(const root of ordered){
   const folders=await this.listByParent(root.id)
   const mediaId=folders.find(x=>x.name==='media'&&x.mimeType===folderMime)?.id??''
   const previewsId=folders.find(x=>x.name==='previews'&&x.mimeType===folderMime)?.id??''
   if(mediaId||previewsId){const resolved={rootId:root.id,mediaId,previewsId};this.mediaRootIds=[mediaId].filter(Boolean);this.previewRootIds=[previewsId].filter(Boolean);await putValue('settings',`contentRoots:${owner}`,resolved);return resolved}
  }
  throw new AppError('FILE_NOT_FOUND','MvStickyのメディア保存先が見つかりません。')
 }
 private async discoverRoots(){const roots=(await this.listRoot('MvSticky')).filter(x=>x.mimeType===folderMime);const candidates:RootCandidate[]=[];for(const root of roots){const folders=await this.listByParent(root.id);const notes=folders.filter(x=>x.name==='notes'&&x.mimeType===folderMime).sort((a,b)=>a.id.localeCompare(b.id))[0];if(!notes)continue;const noteFiles=(await this.listByParent(notes.id)).filter(x=>x.name.toLowerCase().endsWith('.json'));const listedManifests=folders.filter(x=>x.name==='manifest.json');const manifests=(listedManifests.length?listedManifests:await this.listByParent(root.id,'manifest.json')).sort((a,b)=>a.id.localeCompare(b.id));for(const manifestFile of manifests){let manifest:CloudManifest;try{manifest=parseManifest(await this.getJson<unknown>(manifestFile.id,'manifest.json'))}catch{continue}const ids=(manifest.Notes??[]).map(x=>x.NoteId.toLowerCase()),unique=new Set(ids);const refs=referencedManifestSets(manifest);let resolved=0;for(const entry of manifest.Notes??[]){const name=notePathName(entry);if((entry.DriveFileId&&noteFiles.some(x=>x.id===entry.DriveFileId))||noteFiles.some(x=>x.name.toLowerCase()===name))resolved++}const orphan=noteFiles.filter(file=>isManifestOrphanJson(file,manifest)).length;const count=manifest.Notes?.length??0;candidates.push({root,manifestFile,manifest,notesId:notes.id,mediaId:folders.find(x=>x.name==='media'&&x.mimeType===folderMime)?.id??'',previewsId:folders.find(x=>x.name==='previews'&&x.mimeType===folderMime)?.id??'',noteFiles,rootId:root.id,manifestFileId:manifestFile.id,complete:count===unique.size&&resolved===count&&unique.size===count,manifestEntries:count,uniqueManifestNoteIds:unique.size,notesJsonFiles:noteFiles.length,resolvedNotes:resolved,missingJson:Math.max(0,count-resolved),orphanJson:orphan,generation:Number(manifest.Generation??0),revisionId:String(manifest.RevisionId??''),manifestUpdatedAtUtc:String(manifest.UpdatedAtUtc??''),manifestModifiedTime:manifestFile.modifiedTime||'',rootModifiedTime:root.modifiedTime||''});void refs}}if(!candidates.length)throw new Error('MANIFEST_NOT_FOUND');return candidates}
 private async choose(cached?:BoardCacheSnapshot|null){const candidates=await this.discoverRoots();const choice=selectAuthoritativeRoot(candidates);const canonical=choice.selected;setCanonicalDriveRoot(canonical.root.id,canonical.manifestFile.id,choice.selectionReason);this.mediaRootIds=[canonical.mediaId].filter(Boolean);this.previewRootIds=[canonical.previewsId].filter(Boolean);this.diagnostic={accountHash:await this.accountHash(),selectedRootId:canonical.root.id,selectedManifestFileId:canonical.manifestFile.id,selectionReason:choice.selectionReason,candidates,cache:cached??null};return{candidates,canonical,selectionReason:choice.selectionReason}}
 async probeForUpdate(cached?:BoardCacheSnapshot|null){const{candidates,canonical,selectionReason}=await this.choose(cached);const remoteRevision=String(canonical.manifest.Generation??canonical.manifest.RevisionId??canonical.manifest.UpdatedAtUtc??canonical.manifestFile.modifiedTime??'');const cachedRevision=String(cached?.meta.revision??cached?.manifest.Generation??cached?.manifest.RevisionId??cached?.manifest.UpdatedAtUtc??cached?.meta.manifestModifiedTime??'');const remoteSignature=manifestContentSignature(canonical.manifest),cachedSignature=cached?manifestContentSignature(cached.manifest):'';const changed=!cached||cached.meta.driveRootId!==canonical.root.id||cached.meta.manifestFileId!==canonical.manifestFile.id||cached.meta.manifestModifiedTime!==(canonical.manifestFile.modifiedTime||'')||cachedRevision!==remoteRevision||cachedSignature!==remoteSignature;return{changed,remoteRevision,manifestModifiedTime:canonical.manifestFile.modifiedTime||'',manifestFileId:canonical.manifestFile.id,driveRootId:canonical.root.id,duplicateRootCount:new Set(candidates.map(x=>x.root.id)).size-1,selectionReason,manifestEntries:canonical.manifestEntries}}
 async loadAll(cached?:BoardCacheSnapshot|null,onCount?:(done:number,total:number)=>void){const{candidates,canonical,selectionReason}=await this.choose(cached);if(!canonical.complete)throw new Error(`DRIVE_SNAPSHOT_INCOMPLETE:${canonical.resolvedNotes}/${canonical.manifestEntries}`);const manifest=canonical.manifest,manifestModifiedTime=canonical.manifestFile.modifiedTime||'';const manifestUnchanged=!!cached&&cached.meta.driveRootId===canonical.root.id&&cached.meta.manifestFileId===canonical.manifestFile.id&&cached.meta.manifestModifiedTime===manifestModifiedTime&&manifestContentSignature(cached.manifest)===manifestContentSignature(manifest);const recoveryRoots=[...new Set(candidates.filter(x=>x.root.id!==canonical.root.id).map(x=>x.root.id))];if(manifestUnchanged)return{manifest:cached!.manifest,notes:cached!.notes,roots:{rootId:canonical.root.id,mediaId:canonical.mediaId,previewsId:canonical.previewsId},duplicateRootCount:recoveryRoots.length,recoveryRoots,manifestFile:canonical.manifestFile,unchanged:true,safeSupersetRecovery:false,selectionReason}
 const files=canonical.noteFiles,byName=new Map(files.map(x=>[x.name.toLowerCase(),x])),byId=new Map(files.map(x=>[x.id,x])),cachedNotes=new Map((cached?.notes??[]).map(x=>[x.NoteId.toLowerCase(),x])),cachedEntries=new Map((cached?.manifest.Notes??[]).map(x=>[x.NoteId.toLowerCase(),x]))
 const owner=await this.accountHash();let processed=0;onCount?.(0,manifest.Notes.length)
 const notes=await mapConcurrent(manifest.Notes,4,async entry=>{
  const file=(entry.DriveFileId?byId.get(entry.DriveFileId):undefined)??byName.get(notePathName(entry))
  if(!file)throw new Error(`DRIVE_SNAPSHOT_MISSING_JSON:Drive付箋ファイルが見つかりません:${entry.NoteId}`)
  const id=entry.NoteId.toLowerCase(),old=cachedNotes.get(id),previous=cachedEntries.get(id)
  const same=old&&previous&&previous.UpdatedAtUtc===entry.UpdatedAtUtc&&previous.DriveFileId===entry.DriveFileId&&previous.ModifiedTime===entry.ModifiedTime&&(!entry.ModifiedTime||entry.ModifiedTime===file.modifiedTime)
  let note=old
  if(!same){
   const key=`file:${owner}:${file.id}:${file.modifiedTime||''}`
   note=await getValue<CloudNoteDocument>('files',key)
   if(!note){note=parseNote(await this.getJson<unknown>(file.id,file.name,entry.NoteId));if(note.NoteId.toLowerCase()!==id)throw new Error('NOTE_ID_MISMATCH');await putValue('files',key,note)}
  }
  processed++;onCount?.(processed,manifest.Notes.length);return note!
 })
 notes.sort((a,b)=>(Date.parse(b.UpdatedAt||b.CreatedAt)||0)-(Date.parse(a.UpdatedAt||a.CreatedAt)||0));return{manifest,notes,roots:{rootId:canonical.root.id,mediaId:canonical.mediaId,previewsId:canonical.previewsId},duplicateRootCount:recoveryRoots.length,recoveryRoots,manifestFile:canonical.manifestFile,unchanged:false,safeSupersetRecovery:false,selectionReason}}

 async getDiagnosticSnapshot(cached?:BoardCacheSnapshot|null){if(!this.diagnostic)await this.choose(cached);return this.diagnostic!}
 async getDriveHealthSummary(cached?:BoardCacheSnapshot|null):Promise<DriveHealthSummary>{if(!navigator.onLine)return{state:'offline',rootId:'',manifestFileId:'',manifestEntries:0,uniqueManifestNoteIds:0,notesJsonFiles:0,resolvedNotes:0,missingJson:0,orphanJson:0,validRecoveryCandidates:0,invalidRecoveryCandidates:0,checkedAt:new Date().toISOString(),message:'オフラインです'};if(!this.token())return{state:'disconnected',rootId:'',manifestFileId:'',manifestEntries:0,uniqueManifestNoteIds:0,notesJsonFiles:0,resolvedNotes:0,missingJson:0,orphanJson:0,validRecoveryCandidates:0,invalidRecoveryCandidates:0,checkedAt:new Date().toISOString(),message:'Google Drive未接続です'};try{const{canonical}=await this.choose(cached);return buildDriveHealthSummary(canonical)}catch(error){return{state:'error',rootId:'',manifestFileId:'',manifestEntries:0,uniqueManifestNoteIds:0,notesJsonFiles:0,resolvedNotes:0,missingJson:0,orphanJson:0,validRecoveryCandidates:0,invalidRecoveryCandidates:0,checkedAt:new Date().toISOString(),message:error instanceof Error?error.message:String(error)}}}
 private async sizeForNote(candidate:RootCandidate,noteId:string,jsonSize:number){let total=jsonSize;for(const rootId of [candidate.mediaId,candidate.previewsId].filter(Boolean)){try{const folder=(await this.listByParent(rootId,noteId)).find(x=>x.mimeType===folderMime);if(folder)for(const f of await this.listByParent(folder.id))total+=Number(f.size||0)}catch{}}return total}
 async listOrphanRecoveryCandidates(cached?:BoardCacheSnapshot|null,onProgress?:(done:number,total:number)=>void):Promise<OrphanRecoveryResult>{const{canonical}=await this.choose(cached);const baseSummary=buildDriveHealthSummary(canonical);const initialSignature=manifestContentSignature(canonical.manifest);const refs=referencedManifestSets(canonical.manifest);const orphanFiles=canonical.noteFiles.filter(file=>isManifestOrphanJson(file,canonical.manifest));const candidates:OrphanRecoveryCandidate[]=[];const seen=new Set<string>();onProgress?.(0,orphanFiles.length);if(canonical.missingJson>0||canonical.uniqueManifestNoteIds!==canonical.manifestEntries){return{summary:{...baseSummary,state:'missing-data',message:`重大な不整合 manifestから参照されたJSONが${canonical.missingJson}件見つかりません`},rootId:canonical.root.id,manifestFileId:canonical.manifestFile.id,manifestModifiedTime:canonical.manifestFile.modifiedTime||'',manifestSignature:initialSignature,candidates}}
 let checked=0;for(const file of orphanFiles){let note:CloudNoteDocument|null=null,valid=false,invalidReason='';try{note=parseNote(await this.getJson<unknown>(file.id,file.name));const verdict=validateOrphanCandidate(file,note,canonical.manifest,seen);valid=verdict.valid;invalidReason=verdict.reason||'';if(valid)seen.add(note.NoteId.toLowerCase());if(refs.noteIds.has(note.NoteId.toLowerCase())){valid=false;invalidReason='manifest登録済みNoteIdと重複しています'}}catch(error){invalidReason=error instanceof Error?error.message:'JSON解析失敗'}const mediaKind=note?mediaKindForNote(note):'other';const thumb=note?.Preview?{relativePath:note.Preview.SmallPath||note.Preview.LargePath,driveFileId:note.Preview.SmallDriveFileId||note.Preview.LargeDriveFileId,modifiedTime:note.Preview.SmallModifiedTimeUtc||note.Preview.LargeModifiedTimeUtc,mimeType:'image/png'}:undefined;const jsonSize=Number(file.size||0);candidates.push({fileId:file.id,fileName:file.name,modifiedTime:file.modifiedTime||'',jsonSizeBytes:jsonSize,totalSizeBytes:note?await this.sizeForNote(canonical,note.NoteId,jsonSize):jsonSize,note,noteId:note?.NoteId||'',title:note?.Title?.trim()||file.name.replace(/\.json$/i,''),updatedAt:note?.UpdatedAt||note?.CreatedAt||file.modifiedTime||'',mediaKind,thumbnail:thumb,valid,invalidReason});checked++;onProgress?.(checked,orphanFiles.length)}
 const valid=candidates.filter(x=>x.valid).length,invalid=candidates.length-valid;const summary=buildDriveHealthSummary(canonical,valid,invalid);summary.validRecoveryCandidates=valid;summary.invalidRecoveryCandidates=invalid;return{summary,rootId:canonical.root.id,manifestFileId:canonical.manifestFile.id,manifestModifiedTime:canonical.manifestFile.modifiedTime||'',manifestSignature:initialSignature,candidates}}
 async resolveOrphanThumbnail(candidate:OrphanRecoveryCandidate){if(candidate.thumbnail?.driveFileId){const result=await this.getBlob(candidate.thumbnail.driveFileId,undefined,{fileName:'preview.png',noteId:candidate.noteId,mimeType:candidate.thumbnail.mimeType||'image/png'});return URL.createObjectURL(result.blob)}if(candidate.thumbnail?.relativePath&&this.previewRootIds[0])return await this.resolvePreview(candidate.thumbnail.relativePath,this.previewRootIds[0],candidate.thumbnail);return ''}
 private async backupManifest(canonical:RootCandidate,original:CloudManifest,candidateCount:number){const backups=await this.ensureFolder('recovery-backups',canonical.root.id);const name=`manifest-${safeDateName()}.json`;const file=await this.createFile(name,backups.id);await this.putJsonFile(file.id,original,name);const verify=parseManifest(await this.getJson<unknown>(file.id,name));if(manifestContentSignature(verify)!==manifestContentSignature(original))throw new Error('MANIFEST_BACKUP_VERIFY_FAILED');const meta=await this.createFile(name.replace(/\.json$/,'.meta.json'),backups.id);await this.putJsonFile(meta.id,{schemaVersion:1,originalManifestFileId:canonical.manifestFile.id,originalModifiedTime:canonical.manifestFile.modifiedTime||'',originalEntries:original.Notes.length,recoveryCandidateCount:candidateCount,createdAtUtc:new Date().toISOString(),sourceClient:'MobilePWA',applicationVersion:APP_VERSION},meta.name);return file}
 async repairIncompleteSnapshot(cached?:BoardCacheSnapshot|null,onProgress?:(message:string)=>void):Promise<DriveSelfRepairResult>{
  if(!navigator.onLine)throw new AppError('OFFLINE','オフラインではDrive整合性を修復できません。')
  if(!this.token())throw new AppError('NOT_AUTHENTICATED','Google Driveへ再接続してください。')
  onProgress?.('Driveの付箋JSONとmanifestを照合しています。')
  const before=await this.choose(cached),canonical=before.canonical
  if(canonical.complete&&canonical.orphanJson===0)return{recreatedFromCache:0,restoredOrphans:0,removedDeadReferences:0,manifestEntries:canonical.manifestEntries,notesJsonFiles:canonical.notesJsonFiles,resolvedNotes:canonical.resolvedNotes,remainingOrphanJson:0,backupFileId:'',checkedAt:new Date().toISOString(),message:'Drive整合性に問題はありません。'}
  const original=canonical.manifest
  onProgress?.('修復前manifestをDriveへバックアップしています。')
  const backup=await this.backupManifest(canonical,original,canonical.missingJson+canonical.orphanJson)
  const cachedById=new Map((cached?.notes??[]).map(note=>[note.NoteId.toLowerCase(),note]))
  const byName=new Map(canonical.noteFiles.map(file=>[file.name.toLowerCase(),file]))
  const selected=new Map<string,{note:CloudNoteDocument;file:DriveFile;priority:number;stamp:number}>()
  const usedFiles=new Set<string>()
  let recreatedFromCache=0,removedDeadReferences=0,restoredOrphans=0
  const stampFor=(note:CloudNoteDocument,file:DriveFile)=>Math.max(Date.parse(note.UpdatedAt||note.CreatedAt||'')||0,Date.parse(file.modifiedTime||'')||0)
  const select=(note:CloudNoteDocument,file:DriveFile,priority:number)=>{const id=note.NoteId.toLowerCase(),stamp=stampFor(note,file),old=selected.get(id);if(!old||priority>old.priority||(priority===old.priority&&stamp>old.stamp))selected.set(id,{note,file,priority,stamp})}
  const readNote=async(file:DriveFile)=>parseNote(await this.getJson<unknown>(file.id,file.name))
  const cachedUsable=(entry:CloudManifestNote)=>{const note=cachedById.get(entry.NoteId.toLowerCase());if(!note)return null;const cachedTime=Date.parse(note.UpdatedAt||note.CreatedAt||'')||0,manifestTime=Date.parse(entry.UpdatedAtUtc||'')||0;return cachedTime>=manifestTime?note:null}
  let done=0;const total=Math.max(1,original.Notes.length+canonical.noteFiles.length)
  for(const entry of original.Notes){
   let file=(entry.DriveFileId?canonical.noteFiles.find(x=>x.id===entry.DriveFileId):undefined)??byName.get(notePathName(entry))
   let note:CloudNoteDocument|null=null
   if(file)try{const parsed=await readNote(file);if(parsed.NoteId.toLowerCase()===entry.NoteId.toLowerCase())note=parsed}catch{}
   if(!note){const local=cachedUsable(entry);if(local){onProgress?.(`端末保存済み付箋からDrive JSONを復元しています (${++done}/${total})`);if(!file)file=await this.createFile(manifestFileName(entry.NoteId),canonical.notesId);file=await this.putJsonFile(file.id,local,file.name);const verify=await readNote(file);if(verify.NoteId.toLowerCase()!==entry.NoteId.toLowerCase())throw new Error(`PWA_CACHE_RESTORE_VERIFY_FAILED:${entry.NoteId}`);note=verify;recreatedFromCache++}}
   if(note&&file){usedFiles.add(file.id);select(note,file,4)}else removedDeadReferences++
  }
  for(const file of canonical.noteFiles){
   if(usedFiles.has(file.id)){done++;continue}
   onProgress?.(`Drive上の孤立JSONを検証しています (${++done}/${total})`)
   try{const note=await readNote(file);if(!note.NoteId)continue;const existed=selected.has(note.NoteId.toLowerCase());select(note,file,1);if(!existed)restoredOrphans++}catch{}
  }
  const entries=[...selected.values()].map(({note,file})=>makeManifestEntry(note,file)).sort((a,b)=>(Date.parse(b.UpdatedAtUtc||'')||0)-(Date.parse(a.UpdatedAtUtc||'')||0))
  const now=new Date().toISOString(),next:CloudManifest={...original,SchemaVersion:Math.max(2,original.SchemaVersion||1),Generation:nextGeneration(original),RevisionId:crypto.randomUUID(),UpdatedAtUtc:now,Notes:entries}
  onProgress?.(`修復したmanifestを保存しています（${entries.length}件）。`)
  await this.putJsonFile(canonical.manifestFile.id,next,'manifest.json')
  onProgress?.('修復後のDrive整合性を再確認しています。')
  const after=await this.choose(cached)
  if(after.canonical.root.id!==canonical.root.id||after.canonical.manifestFile.id!==canonical.manifestFile.id)throw new Error('PWA_REPAIR_ROOT_CHANGED')
  if(!after.canonical.complete||after.canonical.missingJson>0||after.canonical.resolvedNotes!==after.canonical.manifestEntries)throw new Error(`PWA_REPAIR_VERIFY_FAILED:${after.canonical.resolvedNotes}/${after.canonical.manifestEntries}`)
  const message=`PWAでDrive整合性を修復しました（端末から再生成 ${recreatedFromCache}件 / 孤立JSON復帰 ${restoredOrphans}件 / 実体なし参照整理 ${removedDeadReferences}件）`
  return{recreatedFromCache,restoredOrphans,removedDeadReferences,manifestEntries:after.canonical.manifestEntries,notesJsonFiles:after.canonical.notesJsonFiles,resolvedNotes:after.canonical.resolvedNotes,remainingOrphanJson:after.canonical.orphanJson,backupFileId:backup.id,checkedAt:new Date().toISOString(),message}
 }

 async restoreAllValidOrphans(result:OrphanRecoveryResult,onProgress?:(progress:DriveRecoveryProgress)=>void):Promise<DriveRecoveryCommitResult>{
  const emit=(phase:DriveRecoveryProgress['phase'],message:string,done?:number,total?:number,completed=false)=>onProgress?.({phase,message,done,total,completed})
  emit('preparing','復旧処理を開始しています。',0,6)
  if(!navigator.onLine)throw new Error('オフラインでは復旧できません。復旧は完了していません。')
  emit('checking','1/6 最新のDrive状態を確認しています。',1,6)
  const before=await this.choose();let canonical=before.canonical
  if(canonical.root.id!==result.rootId||canonical.manifestFile.id!==result.manifestFileId)throw new Error('Drive状態が変更されました。復旧は完了していません。もう一度確認してください。')
  emit('checking','2/6 復旧候補を再確認しています。',2,6)
  let fresh=await this.listOrphanRecoveryCandidates()
  if(fresh.rootId!==result.rootId||fresh.manifestFileId!==result.manifestFileId)throw new Error('Drive状態が変更されました。復旧は完了していません。もう一度確認してください。')
  const selectedIds=new Set(result.candidates.filter(x=>x.valid).map(x=>x.fileId));let valid=fresh.candidates.filter(x=>x.valid&&selectedIds.has(x.fileId))
  if(!valid.length)throw new Error('復旧可能な孤立JSONがありません。復旧は完了していません。')
  const existingIds=new Set(canonical.manifest.Notes.map(x=>x.NoteId.toLowerCase()));const originalManifest=canonical.manifest
  emit('backup',`3/6 復旧前manifestをバックアップしています（${valid.length}件）。`,3,6)
  const backup=await this.backupManifest(canonical,originalManifest,valid.length)
  emit('checking','4/6 バックアップ後の最新Drive状態を確認しています。',4,6)
  const latest=await this.choose();canonical=latest.canonical
  if(canonical.root.id!==result.rootId||canonical.manifestFile.id!==result.manifestFileId)throw new Error('Drive状態が変更されました。バックアップは作成済みですが、正式manifestは更新していません。もう一度確認してください。')
  fresh=await this.listOrphanRecoveryCandidates();valid=fresh.candidates.filter(x=>x.valid&&selectedIds.has(x.fileId))
  const byId=new Map(canonical.manifest.Notes.map(x=>[x.NoteId.toLowerCase(),x]))
  for(const item of valid){if(!item.note)continue;if(byId.has(item.note.NoteId.toLowerCase()))continue;const file=canonical.noteFiles.find(x=>x.id===item.fileId);if(!file)throw new Error('復旧対象JSONが見つかりません。正式manifestは更新していません。');byId.set(item.note.NoteId.toLowerCase(),makeManifestEntry(item.note,file))}
  const now=new Date().toISOString();const next:CloudManifest={...canonical.manifest,SchemaVersion:Math.max(2,canonical.manifest.SchemaVersion||1),Generation:nextGeneration(canonical.manifest),RevisionId:crypto.randomUUID(),UpdatedAtUtc:now,Notes:[...byId.values()].sort((a,b)=>(Date.parse(b.UpdatedAtUtc||'')||0)-(Date.parse(a.UpdatedAtUtc||'')||0))}
  emit('writing',`5/6 manifest.jsonへ${valid.length}件を登録しています。`,5,6)
  await this.putJsonFile(canonical.manifestFile.id,next,'manifest.json')
  emit('verifying','6/6 保存後のDrive内容を検証しています。',6,6)
  const after=await this.choose();if(after.canonical.root.id!==canonical.root.id||after.canonical.manifestFile.id!==canonical.manifestFile.id)throw new Error('復旧確認に失敗しました。Drive診断をコピーしてください。')
  const afterIds=new Set(after.canonical.manifest.Notes.map(x=>x.NoteId.toLowerCase()))
  for(const id of existingIds)if(!afterIds.has(id))throw new Error('復旧確認に失敗しました。既存manifestエントリが欠落しました。')
  for(const item of valid)if(item.note&&!afterIds.has(item.note.NoteId.toLowerCase()))throw new Error('復旧確認に失敗しました。復旧対象がmanifestにありません。')
  if(!after.canonical.complete||after.canonical.missingJson>0||after.canonical.resolvedNotes!==after.canonical.manifestEntries)throw new Error('復旧確認に失敗しました。Drive診断をコピーしてください。')
  const afterList=await this.listOrphanRecoveryCandidates();if(afterList.candidates.some(x=>x.valid))throw new Error('復旧確認に失敗しました。有効な孤立JSONが残っています。')
  const message=`${valid.length}件の付箋をDriveへ復旧しました`
  emit('complete',message,6,6,true)
  return{restored:valid.length,manifestEntries:after.canonical.manifestEntries,notesJsonFiles:after.canonical.notesJsonFiles,resolvedNotes:after.canonical.resolvedNotes,orphanJson:afterList.summary.orphanJson,backupFileId:backup.id,checkedAt:new Date().toISOString(),message}
 }

 async resetAppData(onProgress:(progress:{stage:string;percent:number;trashedRoots?:number})=>void=()=>{}){
  if(!navigator.onLine)throw new AppError('OFFLINE','オフラインではDriveを初期化できません。')
  if(!this.token())throw new AppError('NOT_AUTHENTICATED','Google Driveへ接続してください。')
  onProgress({stage:'DriveのMvSticky領域を確認しています',percent:5})
  const roots=(await this.listRoot('MvSticky')).filter(x=>x.mimeType===folderMime)
  let trashed=0
  for(let i=0;i<roots.length;i++){
   const root=roots[i]
   onProgress({stage:`Driveの旧データを退避しています (${i+1}/${roots.length})`,percent:10+Math.round((i/Math.max(1,roots.length))*75),trashedRoots:trashed})
   await this.request(`${base}/${encodeURIComponent(root.id)}?fields=id,name,trashed`,{method:'PATCH',headers:{'Content-Type':'application/json; charset=UTF-8'},body:JSON.stringify({trashed:true})})
   trashed++
  }
  this.mediaRootIds=[];this.previewRootIds=[];this.diagnostic=null;clearCanonicalDriveRoot()
  onProgress({stage:'端末側のDriveキャッシュを初期化しています',percent:92,trashedRoots:trashed})
  return{trashedRoots:trashed,checkedAt:new Date().toISOString()}
 }
 async resolvePath(relativePath:string,rootId:string){const parts=relativePath.split('/').filter(Boolean);if(parts.length<3)throw new AppError('FILE_NOT_FOUND','ファイルの保存先が不正です。');const noteFolder=(await this.listByParent(rootId,parts[1])).find(x=>x.mimeType===folderMime);if(!noteFolder)throw new AppError('FILE_NOT_FOUND','付箋フォルダが見つかりません。');const file=(await this.listByParent(noteFolder.id,parts.at(-1)))[0];if(!file)throw new AppError('FILE_NOT_FOUND','ファイルが見つかりません。');return file}
 async resolvePreview(relativePath:string,rootId:string,hint:PreviewResolveHint={}){
  const parts=relativePath.split('/').filter(Boolean),noteId=parts[1]||'';if(parts.length<3||!noteId)throw new AppError('FILE_NOT_FOUND','プレビューの保存先が不正です。')
  const accountHash=await this.accountHash(),metaKey=`previewMeta:${accountHash}:${relativePath}`;let saved=await getValue<DriveFile>('settings',metaKey)
  if(hint.driveFileId)saved={id:hint.driveFileId,name:parts.at(-1)??'preview.png',mimeType:'image/png',modifiedTime:hint.modifiedTime||hint.revision||hint.generatedAtUtc||'',md5Checksum:hint.md5Checksum||'',size:saved?.size}
  const resolveRoots=async()=>{let roots=[...new Set([rootId,...this.previewRootIds].filter(Boolean))];if(!roots.length&&navigator.onLine&&this.token()){const r=await this.resolveContentRoots();roots=[r.previewsId].filter(Boolean)}return roots}
  const findFresh=async()=>{for(const candidate of await resolveRoots())try{return await this.resolvePath(relativePath,candidate)}catch{}throw new AppError('FILE_NOT_FOUND','プレビューが見つかりません。')}
  if(saved){
   await putValue('settings',metaKey,saved)
   try{const result=await mediaCacheService.resolve(accountHash,noteId,saved,saved.mimeType||'image/png',()=>this.getBlob(saved!.id,undefined,{fileName:saved!.name,noteId,mimeType:saved!.mimeType}),{kind:'thumbnail'});return URL.createObjectURL(result.blob)}catch(error){if(!navigator.onLine||!this.token())throw error}
  }
  if(!navigator.onLine)throw new AppError('OFFLINE','このサムネイルはまだ端末に保存されていません。')
  if(!this.token())throw new AppError('NOT_AUTHENTICATED','Google認証の有効期限が切れています。Googleへ再接続してください。')
  const file=await findFresh();await putValue('settings',metaKey,file);const result=await mediaCacheService.resolve(accountHash,noteId,file,file.mimeType||'image/png',()=>this.getBlob(file.id,undefined,{fileName:file.name,noteId,mimeType:file.mimeType}),{kind:'thumbnail'});return URL.createObjectURL(result.blob)
 }
 private mediaFile(reference?:CloudMediaReference):DriveFile|undefined{return reference?.DriveFileId?{id:reference.DriveFileId,name:reference.RelativePath.split('/').pop()||'',mimeType:reference.MimeType,size:String(reference.SizeBytes),modifiedTime:reference.ModifiedTime,md5Checksum:reference.Md5Checksum}:undefined}
 async loadStoredMedia(relativePath:string,reference?:CloudMediaReference){parseMediaRelativePath(relativePath);const accountHash=await this.accountHash(),metaKey=`mediaMeta:${accountHash}:${relativePath}`,file=this.mediaFile(reference)??await getValue<DriveFile>('settings',metaKey);if(!file)return null;const result=await mediaCacheService.getStored(accountHash,file,file.mimeType||'');return result?.stale&&navigator.onLine&&(reference?.ModifiedTime||reference?.Md5Checksum)?null:result}
 async resolveStoredPreview(relativePath:string,hint:PreviewResolveHint={}){
  const accountHash=await this.accountHash();let file=await getValue<DriveFile>('settings',`previewMeta:${accountHash}:${relativePath}`)
  if(hint.driveFileId)file={id:hint.driveFileId,name:relativePath.split('/').pop()||'preview.png',mimeType:'image/png',modifiedTime:hint.modifiedTime||hint.revision||hint.generatedAtUtc||'',md5Checksum:hint.md5Checksum||''}
  if(!file)return null
  const result=await mediaCacheService.getStored(accountHash,file,'image/png')
  return result&&(!result.stale||!navigator.onLine)?URL.createObjectURL(result.blob):null
 }
 async resolveMedia(relativePath:string,mediaRootId:string,onProgress?:(loaded:number,total:number)=>void,options:MediaLoadOptions={},reference?:CloudMediaReference){
  parseMediaRelativePath(relativePath)
  const parts=relativePath.split('/').filter(Boolean),noteId=parts[1]||'',accountHash=await this.accountHash(),metaKey=`mediaMeta:${accountHash}:${relativePath}`
  let file=this.mediaFile(reference)??await getValue<DriveFile>('settings',metaKey)
  const roots=[...new Set([mediaRootId,...this.mediaRootIds].filter(Boolean))]
  const findFresh=async()=>{for(const candidate of roots)try{return await this.resolvePath(relativePath,candidate)}catch{}throw new Error('MEDIA_ROOT_REQUIRED')}
  const fetchByKnownFile=async(known:DriveFile)=>{
   if(await shouldBlockLargeMediaAutoDownload(Number(known.size||0),options))throw new Error('WiFi以外では大きなメディアの自動取得を保留しています。再生操作時のみ取得します。')
   options.onDownloadStart?.()
   return await this.getBlob(known.id,onProgress,{fileName:known.name,noteId,mimeType:known.mimeType})
  }
  if(file){
   try{return await mediaCacheService.resolve(accountHash,noteId,file,file.mimeType||'',()=>fetchByKnownFile(file!),{onProgress})}
   catch(error){
    if(!navigator.onLine)throw new AppError('OFFLINE','このメディアはまだ端末に保存されていません。オンライン時に一度開くと端末へ保存されます。')
    if(!this.token())throw new AppError('NOT_AUTHENTICATED','Google認証の有効期限が切れています。Googleへ再接続してください。')
    const message=error instanceof Error?error.message:String(error),staleKnownFile=(error instanceof AppError&&error.code==='FILE_NOT_FOUND')||message==='CACHE_SIZE_MISMATCH'||message==='FILE_NOT_FOUND'||message.includes('404')
    if(!staleKnownFile)throw error
    if(roots.length){file=await findFresh();await putValue('settings',metaKey,file);await mediaCacheService.markStale(accountHash,file);return await mediaCacheService.resolve(accountHash,noteId,file,file.mimeType||'',()=>fetchByKnownFile(file!),{onProgress})}
    throw new Error('MEDIA_ROOT_REQUIRED')
   }
  }
  if(!navigator.onLine)throw new AppError('OFFLINE','このメディアはまだ端末に保存されていません。オンライン時に一度開くと端末へ保存されます。')
  if(!this.token())throw new AppError('NOT_AUTHENTICATED','Google認証の有効期限が切れています。Googleへ再接続してください。')
  if(!roots.length)throw new Error('MEDIA_ROOT_REQUIRED')
  file=await findFresh();await putValue('settings',metaKey,file)
  await mediaCacheService.markStale(accountHash,file)
  return await mediaCacheService.resolve(accountHash,noteId,file,file.mimeType||'',()=>fetchByKnownFile(file!),{onProgress})
 }
 async getQuota(){const response=await this.request('https://www.googleapis.com/drive/v3/about?fields=storageQuota');const value=await response.json() as{storageQuota?:{usage?:string;limit?:string}};return{usage:Number(value.storageQuota?.usage||0),limit:value.storageQuota?.limit?Number(value.storageQuota.limit):0}}
}
