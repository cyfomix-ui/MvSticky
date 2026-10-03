<script setup lang="ts">
import{onMounted,onUnmounted,ref,watch}from'vue'
import{useNotesStore}from'../stores/notes'

const p=defineProps<{
 path?:string
 smallPath?:string
 largePath?:string
 previewRevision?:string
 generatedAtUtc?:string
 smallDriveFileId?:string
 smallModifiedTime?:string
 smallMd5Checksum?:string
 largeDriveFileId?:string
 largeModifiedTime?:string
 largeMd5Checksum?:string
 fallbackMediaPath?:string
 alt:string
 allowRemote?:boolean
 localBlob?:Blob
}>()
const notes=useNotesStore(),src=ref('')
let requestGeneration=0,disposed=false

async function decoded(url:string){
 const image=new Image()
 image.src=url
 const decode=image.decode
 if(typeof decode==='function')await decode.call(image)
 else await new Promise<void>((resolve,reject)=>{image.addEventListener('load',()=>resolve(),{once:true});image.addEventListener('error',()=>reject(new Error('PREVIEW_DECODE_FAILED')),{once:true})})
}
function replaceUrl(next:string,generation:number){
 if(disposed||generation!==requestGeneration){URL.revokeObjectURL(next);return false}
 const previous=src.value
 src.value=next
 if(previous&&previous!==next)queueMicrotask(()=>URL.revokeObjectURL(previous))
 return true
}
async function showUrl(next:string,generation:number){
 try{await decoded(next);return replaceUrl(next,generation)}catch{URL.revokeObjectURL(next);return false}
}
async function load(){
 const generation=++requestGeneration
 if(p.localBlob&&await showUrl(URL.createObjectURL(p.localBlob),generation))return
 const candidates=[
  {path:p.smallPath||p.path,hint:{driveFileId:p.smallDriveFileId,modifiedTime:p.smallModifiedTime,md5Checksum:p.smallMd5Checksum,revision:p.previewRevision,generatedAtUtc:p.generatedAtUtc}},
  {path:p.largePath,hint:{driveFileId:p.largeDriveFileId,modifiedTime:p.largeModifiedTime,md5Checksum:p.largeMd5Checksum,revision:p.previewRevision,generatedAtUtc:p.generatedAtUtc}}
 ]
 for(const candidate of candidates){
  if(disposed||generation!==requestGeneration)return
  if(!candidate.path)continue
  try{const next=await notes.reader.resolveStoredPreview(candidate.path,candidate.hint);if(next&&await showUrl(next,generation))return}catch{}
 }
 let localShown=false
 if(p.fallbackMediaPath)try{
  const result=await notes.loadStoredMedia(p.fallbackMediaPath)
  if(result)localShown=await showUrl(URL.createObjectURL(result.blob),generation)
 }catch{}
 // Display the local original immediately. Fetch only an explicitly versioned missing
 // preview afterward, so updated PC annotations/thumbnails are not stuck on the old image.
 if(localShown&&!candidates.some(c=>c.hint.revision||c.hint.modifiedTime||c.hint.md5Checksum))return
 if(p.allowRemote===false)return
 for(const candidate of candidates){
  if(disposed||generation!==requestGeneration)return
  if(!candidate.path)continue
  try{const next=await notes.reader.resolvePreview(candidate.path,notes.previewsRootId,candidate.hint);if(await showUrl(next,generation))return}catch{}
 }
}

onMounted(load)
watch(()=>[p.path,p.smallPath,p.largePath,p.previewRevision,p.generatedAtUtc,p.smallDriveFileId,p.smallModifiedTime,p.smallMd5Checksum,p.largeDriveFileId,p.largeModifiedTime,p.largeMd5Checksum,p.fallbackMediaPath,p.localBlob,p.allowRemote,notes.previewsRootId],load)
onUnmounted(()=>{disposed=true;++requestGeneration;if(src.value)URL.revokeObjectURL(src.value)})
</script>
<template><img v-if="src" :src="src" :alt="alt" loading="lazy"><slot v-else/></template>
