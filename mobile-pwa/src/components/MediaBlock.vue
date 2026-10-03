<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import type { CloudMediaReference } from '../models/cloud'
import { useNotesStore } from '../stores/notes'
import { useAuthStore } from '../stores/auth'
import { t } from '../services/i18n'
const props=defineProps<{media:CloudMediaReference;autoplay?:boolean}>(), notes=useNotesStore(), auth=useAuthStore()
const url=ref(''),loading=ref(false),downloading=ref(false),error=ref(''),storageNotice=ref(''),reconnectNeeded=ref(false),reconnecting=ref(false),progress=ref(0),audio=ref<HTMLAudioElement>(),video=ref<HTMLVideoElement>()
const ext=computed(()=>props.media.RelativePath.split('.').pop()?.toLowerCase()??'')
const mime=computed(()=>props.media.MimeType??'')
const category=computed(()=>(props.media.Category??'').toLowerCase())
const isAudio=computed(()=>category.value==='audio'||mime.value.startsWith('audio/')||['mp3','m4a','aac','wav','ogg','flac'].includes(ext.value))
const isVideo=computed(()=>category.value==='video'||category.value==='movie'||mime.value.startsWith('video/')||['mp4','m4v','mov','webm','avi','mkv','3gp'].includes(ext.value))
const isImage=computed(()=>category.value==='image'||mime.value.startsWith('image/')||['jpg','jpeg','png','gif','webp','bmp','heic','heif'].includes(ext.value))
function mediaState(state:'play'|'pause'|'ended'){window.dispatchEvent(new CustomEvent('mvsticky-media-state',{detail:{state}}))}
function preferredMime(responseType:string){const declared=props.media.MimeType||'';if(responseType&&responseType!=='application/octet-stream')return responseType;if(declared)return declared;return({mp4:'video/mp4',webm:'video/webm',mov:'video/quicktime',m4v:'video/mp4',avi:'video/x-msvideo',mkv:'video/x-matroska','3gp':'video/3gpp'} as Record<string,string>)[ext.value]||responseType||'application/octet-stream'}
function playbackError(){error.value=t('この端末では再生できない動画形式です。HEVCなど端末依存の形式の場合は、別形式へ変換するか下のリンクからファイルを開いてください。','This video format cannot be played on this device. Convert device-specific formats such as HEVC, or open the file using the link below.')}
function mediaErrorMessage(e:unknown){const message=e instanceof Error?e.message:String(e);reconnectNeeded.value=message.includes('Google認証')||message.includes('Drive保存先')||message.includes('添付ファイル未転送');if(reconnectNeeded.value)return message.includes('Google認証')?t('Google認証の有効期限が切れました。再接続してからもう一度開いてください。','Google authorization expired. Reconnect and try again.'):t('添付ファイルのDrive保存先を確認できません。Googleへ再接続してもう一度開いてください。','The Drive location for this attachment is not available yet. Reconnect and try again.');return message||t('メディア取得失敗','Failed to load media')}
async function reconnectAndLoad(){reconnecting.value=true;try{await auth.ensureConnected(true);await load()}catch(e){error.value=mediaErrorMessage(e)}finally{reconnecting.value=false}}

let loadGeneration=0
async function load(localOnly=false){
 if(url.value)return
 const generation=++loadGeneration
 loading.value=true;downloading.value=false;error.value='';storageNotice.value='';reconnectNeeded.value=false;progress.value=0
 try{
  const result=localOnly?await notes.loadStoredMedia(props.media.RelativePath):await notes.loadMedia(props.media.RelativePath,(loaded,total)=>{if(generation===loadGeneration)progress.value=total>0?Math.min(99,Math.round(loaded*100/total)):progress.value},{userInitiated:true,onDownloadStart:()=>{if(generation===loadGeneration)downloading.value=true}})
  if(!result||generation!==loadGeneration)return
  storageNotice.value=result.storageWarning||''
  const mime=preferredMime(result.contentType),blob=result.blob.type===mime?result.blob:new Blob([result.blob],{type:mime})
  url.value=URL.createObjectURL(blob);progress.value=100;await nextTick()
  const element=isVideo.value?video.value:audio.value
  if(isVideo.value)video.value?.load()
  if(props.autoplay&&(isAudio.value||isVideo.value))await element?.play().catch(()=>{error.value=t('自動再生できません。再生ボタンを押してください。','Autoplay was blocked. Press the play button.')})
 }catch(e){if(generation===loadGeneration&&!localOnly)error.value=mediaErrorMessage(e)}
 finally{if(generation===loadGeneration){loading.value=false;downloading.value=false}}
}
watch(()=>[props.media.RelativePath,props.autoplay],()=>{++loadGeneration;if(url.value)URL.revokeObjectURL(url.value);url.value='';void load(!props.autoplay)},{immediate:true})
onBeforeUnmount(()=>{++loadGeneration;if(url.value)URL.revokeObjectURL(url.value)})

</script>
<template><section class="media-block"><button v-if="!url&&!loading" class="load-media" @click="load(false)">{{isAudio?t('▶ 音声を読み込む','▶ Load audio'):isVideo?t('▶ 動画を読み込む','▶ Load video'):t('添付を開く','Open attachment')}} · {{media.RelativePath.split('/').pop()}}</button><div v-if="downloading" class="media-loading">{{t('読み込み中…','Loading...')}} {{progress}}%</div><audio v-if="url&&isAudio" ref="audio" :src="url" controls preload="metadata" @play="mediaState('play')" @pause="mediaState('pause')" @ended="mediaState('ended')"></audio><video v-else-if="url&&isVideo" ref="video" :src="url" controls playsinline webkit-playsinline preload="metadata" @error="playbackError" @play="mediaState('play')" @pause="mediaState('pause')" @ended="mediaState('ended')"></video><img v-else-if="url&&isImage" :src="url" alt="添付画像"><a v-else-if="url" :href="url" :download="media.RelativePath.split('/').pop()" target="_blank">{{t('添付を表示／保存','View / save attachment')}}</a><a v-if="url&&isVideo&&error" class="video-fallback-link" :href="url" :download="media.RelativePath.split('/').pop()" target="_blank">{{t('動画ファイルを開く／保存','Open / save the video file')}}</a><p v-if="storageNotice" class="media-storage-notice" role="status">{{storageNotice}}</p><p v-if="error" class="error-box">{{error}}</p><button v-if="reconnectNeeded" class="media-reconnect-button" :disabled="reconnecting" @click="reconnectAndLoad">{{reconnecting?t('再接続中…','Reconnecting...'):t('Googleへ再接続して開く','Reconnect Google and open')}}</button></section></template>
