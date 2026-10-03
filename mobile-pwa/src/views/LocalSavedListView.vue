<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { useLocalNotesStore } from '../stores/localNotes'
import { useAuthStore } from '../stores/auth'
import { useNotesStore } from '../stores/notes'
import { MobileCloudWriter } from '../services/mobileCloudWriter'
import { t } from '../services/i18n'

const router=useRouter()
const localNotes=useLocalNotesStore()
const auth=useAuthStore()
const notes=useNotesStore()
const selectedIds=ref<string[]>([])
const uploading=ref(false)
const progress=ref(0)
const status=ref('')

onMounted(async()=>{await localNotes.load()})

const items=computed(()=>[...localNotes.notes].sort((a,b)=>(Date.parse(b.updatedAt)||0)-(Date.parse(a.updatedAt)||0)))
const selectedCount=computed(()=>selectedIds.value.length)
const allSelected=computed(()=>items.value.length>0&&selectedIds.value.length===items.value.length)

function kindLabel(kind:string){
  return kind==='text'?t('文章','Text'):kind==='audio'?t('録音','Audio'):kind==='music'?t('音楽','Music'):kind==='camera'?t('写真','Photo'):kind==='video'?t('録画','Video recording'):kind==='movie'?t('動画','Video'):t('添付','Attachment')
}
function kindIcon(kind:string){
  return kind==='text'?'文':kind==='audio'?'🎙':kind==='music'?'♫':kind==='camera'?'📷':kind==='video'?'⏺':kind==='movie'?'🎞':'📎'
}
function toggleAll(){selectedIds.value=allSelected.value?[]:items.value.map(item=>item.localNoteId)}
function toggleOne(id:string,checked:boolean){selectedIds.value=checked?[...new Set([...selectedIds.value,id])]:selectedIds.value.filter(x=>x!==id)}
function onToggleOne(id:string,event:Event){toggleOne(id,(event.target as HTMLInputElement).checked)}

async function syncSelected(){
  if(uploading.value||!selectedIds.value.length)return
  if(!confirm(t('選択したLocal保存データをGoogle Driveへアップロードしますか？','Upload the selected local items to Google Drive?')))return
  uploading.value=true
  progress.value=0
  status.value=''
  try{
    await auth.ensureConnected(true)
    const writer=new MobileCloudWriter(()=>auth.accessToken)
    const queue=items.value.filter(item=>selectedIds.value.includes(item.localNoteId))
    for(let index=0;index<queue.length;index++){
      const item=queue[index]
      item.syncState='sending'
      item.error=''
      await localNotes.update(item)
      try{
        if(!item.driveNoteId){item.driveNoteId=crypto.randomUUID();await localNotes.update(item)}
        const files=item.attachments.map(a=>new File([a.blob],a.name,{type:a.type,lastModified:Date.parse(a.updatedAt)||Date.now()}))
        const uploaded=await writer.send({title:item.title,text:item.body,files,noteId:item.driveNoteId,overlays:item.overlayItems??[],sourceKind:item.kind},p=>{
          progress.value=Math.max(progress.value,Math.round(((index+p.percent/100)/queue.length)*100))
          status.value=`${item.title||t('無題','Untitled')} : ${p.stage}${p.fileName?` / ${p.fileName}`:''}`
        })
        await notes.acceptUploaded(uploaded,files,item.overlayItems??[])
        await localNotes.remove(item.localNoteId)
        selectedIds.value=selectedIds.value.filter(id=>id!==item.localNoteId)
      }catch(error){
        item.syncState='send-failed'
        item.error=error instanceof Error?error.message:String(error)
        await localNotes.update(item)
      }
    }
    progress.value=100
    status.value=t('選択したデータのアップロードが完了しました。','Selected items were uploaded.')
  }catch(error){
    status.value=error instanceof Error?error.message:String(error)
  }finally{uploading.value=false}
  await localNotes.load()
}
</script>

<template>
<main class="local-save-page padded-page themed-page">
  <header class="local-save-header">
    <button class="icon-button" aria-label="戻る" @click="router.back()">←</button>
    <div>
      <h1>Local保存リスト</h1>
      <p>{{items.length}}件 / 選択 {{selectedCount}}件</p>
    </div>
  </header>

  <section class="local-save-toolbar settings-card">
    <label class="local-save-select-all"><input type="checkbox" :checked="allSelected" @change="toggleAll"> <span>{{t('すべて選択','Select all')}}</span></label>
    <button class="primary" :disabled="uploading||!selectedCount" @click="syncSelected">{{uploading?t('同期中…','Syncing...'):t('同期','Sync')}}</button>
  </section>

  <section class="local-save-list settings-card">
    <p v-if="!items.length" class="local-save-empty">{{t('Local保存データはありません。','There are no local saved items.')}}</p>
    <label v-for="item in items" :key="item.localNoteId" class="local-save-item">
      <input type="checkbox" :checked="selectedIds.includes(item.localNoteId)" @change="onToggleOne(item.localNoteId,$event)">
      <span class="local-save-kind">{{kindIcon(item.kind)}}</span>
      <span class="local-save-main">
        <strong>{{item.title||t('無題','Untitled')}}</strong>
        <small>{{kindLabel(item.kind)}} / {{new Date(item.updatedAt).toLocaleString()}}</small>
        <small>{{item.attachments.length}} {{t('件の添付','attachments')}}</small>
        <small v-if="item.error" class="error-small">{{item.error}}</small>
      </span>
    </label>
  </section>

  <section v-if="status||uploading" class="settings-card local-save-status">
    <p>{{status}}</p>
    <progress v-if="uploading" max="100" :value="progress"></progress>
  </section>
</main>
</template>
