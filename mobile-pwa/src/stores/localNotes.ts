import { defineStore } from 'pinia'
import { computed, ref, toRaw } from 'vue'
import { listLocalNotes, saveLocalNote, removeLocalNote, type LocalNote, type LocalNoteKind } from '../services/localNotes'
import { createVideoThumbnail } from '../services/videoThumbnail'
import { cloneLocalOverlay } from '../services/overlayModel'
import { extractAudioTagImage } from '../services/audioTagImage'
export const useLocalNotesStore=defineStore('localNotes',()=>{const notes=ref<LocalNote[]>([]),loaded=ref(false),error=ref('');const count=computed(()=>notes.value.length)
function plainNote(source:LocalNote):LocalNote{
  const raw=toRaw(source)
  const attachments=raw.attachments.map(item=>{
    const attachment=toRaw(item)
    const sourceBlob=toRaw(attachment.blob)
    const blob=new Blob([sourceBlob],{type:attachment.type||sourceBlob.type||'application/octet-stream'})
    return{name:String(attachment.name),type:String(attachment.type||blob.type||'application/octet-stream'),size:Number(attachment.size||blob.size),blob,updatedAt:String(attachment.updatedAt)}
  })
  const preview=raw.preview?new Blob([toRaw(raw.preview)],{type:toRaw(raw.preview).type||'image/png'}):undefined
  const overlays=(raw.overlayItems??[]).map(item=>cloneLocalOverlay(toRaw(item)));const fileSize=attachments.reduce((n,a)=>n+a.size,0)+overlays.reduce((n,a)=>n+(a.ImageBlob?.size??0),0);return{localNoteId:String(raw.localNoteId),kind:raw.kind,title:String(raw.title??''),body:String(raw.body??''),createdAt:String(raw.createdAt),updatedAt:String(raw.updatedAt),mimeType:String(raw.mimeType||attachments[0]?.type||'text/plain'),fileSize,attachments,preview,overlayItems:overlays,x:raw.x,y:raw.y,zIndex:raw.zIndex,rotation:raw.rotation,syncState:raw.syncState,driveNoteId:raw.driveNoteId?String(raw.driveNoteId):undefined,error:raw.error?String(raw.error):undefined,samplePackId:raw.samplePackId?String(raw.samplePackId):undefined,samplePackVersion:raw.samplePackVersion?String(raw.samplePackVersion):undefined,sampleItemId:raw.sampleItemId?String(raw.sampleItemId):undefined,importedFromArchive:Boolean(raw.importedFromArchive),archiveFileName:raw.archiveFileName?String(raw.archiveFileName):undefined,importedAt:raw.importedAt?String(raw.importedAt):undefined}
}
async function enrichAudioPreviews(){for(const note of [...notes.value]){if(note.preview||!(note.kind==='audio'||note.kind==='music'))continue;const audio=note.attachments.find(a=>a.type.startsWith('audio/'))?.blob;if(!audio)continue;const artwork=await extractAudioTagImage(audio);if(!artwork)continue;note.preview=artwork;note.updatedAt=new Date().toISOString();await update(note)}}
async function load(){try{notes.value=await listLocalNotes();loaded.value=true;void enrichAudioPreviews().catch(()=>{})}catch(e){error.value=String(e)}}
async function create(kind:LocalNoteKind,title:string,body:string,files:File[]=[],metadata:Partial<Pick<LocalNote,'samplePackId'|'samplePackVersion'|'sampleItemId'|'importedFromArchive'|'archiveFileName'|'importedAt'>>={}){const now=new Date().toISOString(),attachments=files.map(f=>{const blob=new Blob([f],{type:f.type||'application/octet-stream'});return{name:f.name,type:f.type||blob.type||'application/octet-stream',size:blob.size,blob,updatedAt:new Date(f.lastModified||Date.now()).toISOString()}});const audio=attachments.find(a=>a.type.startsWith('audio/'))?.blob;const preview=(kind==='video'||kind==='movie')?undefined:(attachments.find(a=>a.type.startsWith('image/'))?.blob??(audio?await extractAudioTagImage(audio):undefined));const note:LocalNote={localNoteId:crypto.randomUUID(),kind,title,body,createdAt:now,updatedAt:now,mimeType:attachments[0]?.type||'text/plain',fileSize:attachments.reduce((n,f)=>n+f.size,0),attachments,preview,overlayItems:[],syncState:'local-only',...metadata};const saved=plainNote(note);await saveLocalNote(saved);notes.value.push(saved);if(kind==='video'||kind==='movie'){const video=attachments.find(a=>a.type.startsWith('video/'))?.blob;if(video)void createVideoThumbnail(video).then(async thumbnail=>{if(!thumbnail)return;const current=notes.value.find(x=>x.localNoteId===saved.localNoteId);if(!current)return;current.preview=thumbnail;current.updatedAt=new Date().toISOString();await update(current)}).catch(()=>{})}return saved}
async function update(note:LocalNote){const saved=plainNote(note);await saveLocalNote(saved);const i=notes.value.findIndex(x=>x.localNoteId===saved.localNoteId);if(i>=0)notes.value.splice(i,1,saved);else notes.value.push(saved)}
async function remove(id:string){notes.value=notes.value.filter(n=>n.localNoteId!==id);await removeLocalNote(id)}
return{notes,loaded,error,count,load,create,update,remove}})
