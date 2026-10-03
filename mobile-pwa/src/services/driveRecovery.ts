import type { CloudManifest,CloudNoteDocument,DriveFile } from '../models/cloud'
import type { RootCandidate } from './drive'

export type DriveHealthState='unchecked'|'checking'|'healthy'|'recovery-required'|'missing-data'|'offline'|'disconnected'|'error'
export interface DriveHealthSummary{state:DriveHealthState;rootId:string;manifestFileId:string;manifestEntries:number;uniqueManifestNoteIds:number;notesJsonFiles:number;resolvedNotes:number;missingJson:number;orphanJson:number;validRecoveryCandidates:number;invalidRecoveryCandidates:number;checkedAt:string;message:string}
export type OrphanMediaKind='video'|'audio'|'image'|'document'|'url'|'text'|'mixed'|'other'
export interface OrphanRecoveryCandidate{fileId:string;fileName:string;modifiedTime:string;jsonSizeBytes:number;totalSizeBytes:number;note:CloudNoteDocument|null;noteId:string;title:string;updatedAt:string;mediaKind:OrphanMediaKind;thumbnail?:{relativePath?:string;driveFileId?:string;modifiedTime?:string;mimeType?:string};valid:boolean;invalidReason?:string}
export interface OrphanRecoveryResult{summary:DriveHealthSummary;rootId:string;manifestFileId:string;manifestModifiedTime:string;manifestSignature:string;candidates:OrphanRecoveryCandidate[]}
export interface DriveRecoveryCommitResult{restored:number;manifestEntries:number;notesJsonFiles:number;resolvedNotes:number;orphanJson:number;backupFileId:string;checkedAt:string;message:string}
export interface DriveSelfRepairResult{recreatedFromCache:number;restoredOrphans:number;removedDeadReferences:number;manifestEntries:number;notesJsonFiles:number;resolvedNotes:number;remainingOrphanJson:number;backupFileId:string;checkedAt:string;message:string}

export type DriveRecoveryPhase='idle'|'preparing'|'checking'|'backup'|'writing'|'verifying'|'refreshing'|'complete'
export interface DriveRecoveryProgress{phase:DriveRecoveryPhase;message:string;done?:number;total?:number;completed?:boolean}

export function referencedManifestSets(manifest:CloudManifest){
  const driveFileIds=new Set<string>(),notePathNames=new Set<string>(),noteIds=new Set<string>()
  for(const entry of manifest.Notes??[]){
    if(entry.DriveFileId)driveFileIds.add(entry.DriveFileId)
    const fileName=(entry.NotePath||'').split('/').pop()?.toLowerCase()
    if(fileName)notePathNames.add(fileName)
    if(entry.NoteId)noteIds.add(entry.NoteId.toLowerCase())
  }
  return{driveFileIds,notePathNames,noteIds}
}
export function isManifestOrphanJson(file:DriveFile,manifest:CloudManifest){
  const refs=referencedManifestSets(manifest)
  return file.name.toLowerCase().endsWith('.json')&&!refs.driveFileIds.has(file.id)&&!refs.notePathNames.has(file.name.toLowerCase())
}
export function buildDriveHealthSummary(candidate:RootCandidate,valid=0,invalid=0,stateOverride?:DriveHealthState):DriveHealthSummary{
  let state:DriveHealthState=stateOverride??'healthy'
  if(!stateOverride){
    if(candidate.missingJson>0||candidate.uniqueManifestNoteIds!==candidate.manifestEntries)state='missing-data'
    else if(candidate.complete&&candidate.missingJson===0&&candidate.orphanJson>0)state='recovery-required'
    else if(candidate.complete&&candidate.missingJson===0&&candidate.orphanJson===0)state='healthy'
    else state='error'
  }
  const message=state==='healthy'?`正常状態 manifest ${candidate.manifestEntries}件 / 実JSON ${candidate.notesJsonFiles}件`:
    state==='recovery-required'?`修復必要（${candidate.orphanJson}件） manifest ${candidate.manifestEntries}件 / 実JSON ${candidate.notesJsonFiles}件`:
    state==='missing-data'?`重大な不整合 manifestから参照されたJSONが${candidate.missingJson}件見つかりません`:
    'Drive状態を確認できません'
  return{state,rootId:candidate.rootId,manifestFileId:candidate.manifestFileId,manifestEntries:candidate.manifestEntries,uniqueManifestNoteIds:candidate.uniqueManifestNoteIds,notesJsonFiles:candidate.notesJsonFiles,resolvedNotes:candidate.resolvedNotes,missingJson:candidate.missingJson,orphanJson:candidate.orphanJson,validRecoveryCandidates:valid,invalidRecoveryCandidates:invalid,checkedAt:new Date().toISOString(),message}
}
export function mediaKindForNote(note:CloudNoteDocument):OrphanMediaKind{
  const kinds=new Set<OrphanMediaKind>()
  for(const media of note.Media??[]){
    const cat=(media.Category||'').toLowerCase(),mime=(media.MimeType||'').toLowerCase(),path=(media.RelativePath||'').toLowerCase()
    if(cat.includes('video')||cat.includes('movie')||mime.startsWith('video/')||/\.(mp4|m4v|mov|webm|avi|mkv|3gp)$/.test(path))kinds.add('video')
    else if(cat.includes('audio')||mime.startsWith('audio/')||/\.(mp3|m4a|aac|wav|ogg|flac)$/.test(path))kinds.add('audio')
    else if(cat.includes('image')||mime.startsWith('image/')||/\.(jpg|jpeg|png|webp|gif|bmp|heic|heif)$/.test(path))kinds.add('image')
    else if(mime.includes('pdf')||mime.includes('markdown')||mime.includes('document')||/\.(pdf|md|markdown|doc|docx|txt)$/.test(path))kinds.add('document')
    else kinds.add('other')
  }
  const hasUrl=(note.Blocks??[]).some(block=>(block.Type||'').toLowerCase()==='url'||/^https?:\/\//i.test(block.Source||''))
  if(hasUrl)kinds.add('url')
  if(!kinds.size&&((note.Text||'').trim()||(note.Title||'').trim()))kinds.add('text')
  const major=[...kinds].filter(x=>x!=='other')
  return major.length>1?'mixed':major[0]??[...kinds][0]??'other'
}
export function validateOrphanCandidate(file:DriveFile,note:CloudNoteDocument,manifest:CloudManifest,seen:Set<string>):{valid:boolean;reason?:string}{
  const id=(note.NoteId||'').trim().toLowerCase()
  if(!id)return{valid:false,reason:'NoteIdが空です'}
  if(note.SchemaVersion<1||note.SchemaVersion>3)return{valid:false,reason:'対応していないSchemaVersionです'}
  const refs=referencedManifestSets(manifest)
  if(refs.noteIds.has(id))return{valid:false,reason:'manifest登録済みNoteIdと重複しています'}
  if(seen.has(id))return{valid:false,reason:'復旧候補同士でNoteIdが重複しています'}
  const stem=file.name.replace(/\.json$/i,'').toLowerCase()
  if(/^[0-9a-f-]{32,36}$/i.test(stem)&&stem!==id)return{valid:true,reason:'JSON内NoteIdとファイル名UUIDが異なります'}
  return{valid:true}
}
export function makeManifestEntry(note:CloudNoteDocument,file:DriveFile){return{NoteId:note.NoteId,NotePath:`notes/${file.name}`,UpdatedAtUtc:note.UpdatedAt||note.CreatedAt||new Date().toISOString(),DriveFileId:file.id,ModifiedTime:file.modifiedTime||'',PreviewSmallFileId:note.Preview?.SmallDriveFileId,PreviewSmallModifiedTime:note.Preview?.SmallModifiedTimeUtc,PreviewLargeFileId:note.Preview?.LargeDriveFileId,PreviewLargeModifiedTime:note.Preview?.LargeModifiedTimeUtc}}
export function nextGeneration(manifest:CloudManifest){const current=Number(manifest.Generation??0),clock=Date.now()*10000;return Math.max(current+1,clock)}
