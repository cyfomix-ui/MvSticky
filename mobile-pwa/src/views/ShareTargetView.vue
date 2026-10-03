<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { useLocalNotesStore } from '../stores/localNotes'
import { listShareTargetPayloads, removeShareTargetPayload } from '../services/shareTargetInbox'
import { t } from '../services/i18n'

const router=useRouter()
const localNotes=useLocalNotesStore()
const status=ref(t('共有画像を取り込んでいます…','Importing shared image...'))
const error=ref('')

function stamp(date=new Date()){
  const pad=(value:number)=>String(value).padStart(2,'0')
  return `${date.getFullYear()}${pad(date.getMonth()+1)}${pad(date.getDate())}-${pad(date.getHours())}${pad(date.getMinutes())}${pad(date.getSeconds())}`
}
function extension(file:{name:string;type:string}){
  const match=file.name.match(/\.[a-z0-9]{2,8}$/i)
  if(match)return match[0]
  return file.type==='image/png'?'.png':file.type==='image/webp'?'.webp':file.type==='image/heic'?'.heic':'.jpg'
}

onMounted(async()=>{
  try{
    const payloads=await listShareTargetPayloads()
    if(!payloads.length){status.value=t('共有された画像が見つかりませんでした。','No shared image was found.');window.setTimeout(()=>void router.replace('/board'),1000);return}
    for(const payload of payloads){
      const imageFiles=payload.files.filter(file=>file.type.startsWith('image/'))
      const sourceFiles=imageFiles.length?imageFiles:payload.files
      if(sourceFiles.length){
        const now=stamp(new Date(payload.createdAt))
        const files=sourceFiles.map((file,index)=>new File([file.blob],`Pic-${now}${index?`-${index+1}`:''}${extension(file)}`,{type:file.type||'application/octet-stream',lastModified:file.lastModified||Date.now()}))
        const title=payload.title.trim()||`Pic-${now}`
        const body=[payload.text,payload.url].filter(Boolean).join('\n')
        const note=await localNotes.create(imageFiles.length?'camera':'file',title,body,files)
        note.syncState='local-only'
        await localNotes.update(note)
      }
      await removeShareTargetPayload(payload.id)
    }
    sessionStorage.setItem('mvsticky.skip-next-board-sync','1')
    status.value=t('共有画像をLocal付箋へ保存しました。','Saved the shared image as a local note.')
    await router.replace('/board')
  }catch(cause){
    error.value=cause instanceof Error?cause.message:String(cause)
    status.value=t('共有画像を取り込めませんでした。','Could not import the shared image.')
  }
})
</script>

<template>
<main class="share-target-page padded-page themed-page">
  <section class="settings-card share-target-card" role="status" aria-live="polite">
    <div class="global-task-spinner"></div>
    <h1>{{status}}</h1>
    <p v-if="error" class="error-small">{{error}}</p>
    <button v-if="error" class="primary" @click="router.replace('/board')">{{t('ホームへ戻る','Return home')}}</button>
  </section>
</main>
</template>
