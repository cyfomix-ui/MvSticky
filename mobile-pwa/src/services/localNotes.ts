import type { LocalOverlayItem } from './overlayModel'
import { deleteValue, getAllRows, putValue, estimateUsage, getActiveStorageAccount } from './storage'
export type LocalNoteKind='text'|'audio'|'music'|'camera'|'video'|'movie'|'file'
export type LocalSyncState='local-only'|'ready-to-send'|'sending'|'synced'|'send-failed'|'too-large'
export interface LocalAttachment {name:string;type:string;size:number;blob:Blob;updatedAt:string}
export interface LocalNote {localNoteId:string;kind:LocalNoteKind;title:string;body:string;createdAt:string;updatedAt:string;mimeType:string;fileSize:number;attachments:LocalAttachment[];preview?:Blob;overlayItems?:LocalOverlayItem[];x?:number;y?:number;zIndex?:number;rotation?:number;syncState:LocalSyncState;driveNoteId?:string;error?:string;samplePackId?:string;samplePackVersion?:string;sampleItemId?:string;importedFromArchive?:boolean;archiveFileName?:string;importedAt?:string}
const prefix=()=>`account:${getActiveStorageAccount()}:local-note:`
export async function listLocalNotes():Promise<LocalNote[]>{return (await getAllRows('uploads')).filter(r=>String(r.key).startsWith(prefix())).map(r=>r.value as LocalNote)}
export async function saveLocalNote(note:LocalNote){const estimate=await estimateUsage();const requested=note.fileSize;const free=Math.max(0,estimate.quota-estimate.usage);if(estimate.quota&&requested>free)throw new Error('端末の保存容量が不足しています。');await putValue('uploads',prefix()+note.localNoteId,note,{size:requested,modifiedTime:note.updatedAt})}
export async function removeLocalNote(id:string){await deleteValue('uploads',prefix()+id)}
export async function persistStorage(){return await navigator.storage?.persist?.()??false}
