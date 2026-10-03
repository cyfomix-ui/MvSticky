<script setup lang="ts">
import { computed,onMounted,onUnmounted,ref,watch } from 'vue'
import { useRoute,useRouter } from 'vue-router'
import type { UpdatePhase } from '../services/updateService'
import { t } from '../services/i18n'
import { type NativeCaptureKind } from '../services/nativeCapture'
import { isIOSDevice } from '../services/devicePlatform'

const props=defineProps<{updatePhase:UpdatePhase;updateMessage:string;updateAvailable:boolean}>()
const emit=defineEmits<{update:[];'open-change':[open:boolean]}>(),router=useRouter(),route=useRoute()
type AddMode='local'
const open=ref(true),addOpen=ref(false),noteToolsOpen=ref(false),speechPermissionBusy=ref(false),trashHover=ref(false),trashBusy=ref(false),ios=isIOSDevice(),addMode=ref<AddMode>('local')
const homeVisible=computed(()=>route.path==='/'||route.path==='/board')
let startY=0
let addAutoCloseTimer=0
let addLongPressTimer=0
let addLongPressHandled=false

function buildAddRoute(kind:string,options:{speech?:boolean;quick?:boolean}={}){
  const params=new URLSearchParams({kind})
  if(options.speech)params.set('speech','1')
  if(options.quick)params.set('quick','1')
  return `/add?${params.toString()}`
}

function clearAddAutoClose(){window.clearTimeout(addAutoCloseTimer);addAutoCloseTimer=0}
function armAddAutoClose(){clearAddAutoClose();if(addOpen.value)addAutoCloseTimer=window.setTimeout(()=>{addOpen.value=false},10000)}
function collapseMenus(){clearAddAutoClose();addOpen.value=false;noteToolsOpen.value=false}
function show(){if(open.value)return;open.value=true;emit('open-change',true)}
function hide(){if(!open.value)return;collapseMenus();open.value=false;emit('open-change',false)}
function toggleDrawer(){open.value?hide():show()}
function go(path:string){void router.push(path);collapseMenus()}
function openSpeechInput(){go(buildAddRoute('text',{speech:true}))}

function toggleAdd(){const next=!addOpen.value;show();noteToolsOpen.value=false;addOpen.value=next;if(next)armAddAutoClose();else clearAddAutoClose()}
function clearAddLongPress(){window.clearTimeout(addLongPressTimer);addLongPressTimer=0}
function addPointerDown(){addLongPressHandled=false}
function addPointerUp(){clearAddLongPress()}
function addPointerCancel(){clearAddLongPress()}
function onAddClick(){toggleAdd()}
function toggleNoteTools(){const next=!noteToolsOpen.value;show();clearAddAutoClose();addOpen.value=false;noteToolsOpen.value=next}
function applyLayout(mode:'date'|'name'|'random'|'custom'){
  sessionStorage.setItem('mvsticky.layout.command',mode)
  window.dispatchEvent(new CustomEvent('mvsticky-layout-command',{detail:{mode}}))
  go('/board')
}
function openNative(kind:NativeCaptureKind){go(buildAddRoute(kind))}
function trashState(e:Event){const detail=(e as CustomEvent<{hover?:boolean;busy?:boolean}>).detail??{};if(typeof detail.hover==='boolean')trashHover.value=detail.hover;if(typeof detail.busy==='boolean')trashBusy.value=detail.busy}
function key(e:KeyboardEvent){if(e.key==='Escape')hide()}
function touchStart(e:TouchEvent){startY=e.touches[0]?.clientY??0}
function touchEnd(e:TouchEvent){const y=e.changedTouches[0]?.clientY??startY;if(startY>innerHeight-110&&startY-y>35)show()}
watch(()=>props.updateAvailable,v=>{if(v)show()})
onMounted(()=>{addEventListener('keydown',key);addEventListener('touchstart',touchStart,{passive:true});addEventListener('touchend',touchEnd,{passive:true});addEventListener('mvsticky-trash-state',trashState as EventListener)})
onUnmounted(()=>{clearAddAutoClose();clearAddLongPress();removeEventListener('keydown',key);removeEventListener('touchstart',touchStart);removeEventListener('touchend',touchEnd);removeEventListener('mvsticky-trash-state',trashState as EventListener)})
</script>
<template>
<div class="bottom-drawer" :class="{open,'add-open':addOpen,'note-tools-open':noteToolsOpen,'ios-device':ios,'capture-mode-local':addMode==='local'}">
  <button class="drawer-handle" :aria-expanded="open" :aria-label="open?t('下部メニューを隠す','Hide bottom menu'):t('下部メニューを開く','Open bottom menu')" @click="toggleDrawer"><span/><b v-if="updateAvailable" class="update-badge" :aria-label="t('更新あり','Update available')"/></button>
  <section class="drawer-panel" :aria-label="t('主要操作','Main actions')">
    <div v-if="updateAvailable||updatePhase!=='idle'" class="drawer-update" role="status"><strong>{{updateMessage||t('更新があります','An update is available')}}</strong><button :aria-label="t('アプリ更新','Update app')" @click="emit('update')">↻</button></div>

    <section v-if="noteToolsOpen" class="note-tool-strip" :aria-label="t('付箋配置','Note layout')">
      <button :title="t('日付順','Date order')" :aria-label="t('日付順','Date order')" @click="applyLayout('date')">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 3h2v2h10V3h2v2h2v16H3V5h2V3Zm14 7H5v9h14v-9ZM7 12h3v3H7v-3Z"/></svg><small>Date</small>
      </button>
      <button :title="t('名前順','Name order')" :aria-label="t('名前順','Name order')" @click="applyLayout('name')">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 4h10v2H5V4Zm0 5h14v2H5V9Zm0 5h9v2H5v-2Zm0 5h14v2H5v-2Z"/></svg><small>Name</small>
      </button>
      <button :title="t('ランダム順','Random order')" :aria-label="t('ランダム順','Random order')" @click="applyLayout('random')">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M17 3h4v4h-2V6.4l-4.8 4.8-1.4-1.4L17.6 5H17V3ZM3 5h4.2l11.4 11.4V15H21v6h-6v-2h1.6L6.4 7H3V5Zm0 12h3.4l3.1-3.1 1.4 1.4L7.2 19H3v-2Z"/></svg><small>Random</small>
      </button>
      <button :title="t('カスタム','Custom')" :aria-label="t('カスタム','Custom')" @click="applyLayout('custom')">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m4 15 7.5-7.5 5 5L9 20H4v-5Zm9-9 2-2a1.4 1.4 0 0 1 2 0l3 3a1.4 1.4 0 0 1 0 2l-2 2-5-5Z"/><path d="M4 22h16v-2H4v2Z"/></svg><small>Custom</small>
      </button>
    </section>

    <div class="drawer-actions">
      <button class="dock-settings" :aria-label="t('設定','Settings')" @click="go('/settings')"><span aria-hidden="true">⚙</span></button>
      <button class="dock-notes drawer-mini-action" :class="{active:noteToolsOpen}" :aria-expanded="noteToolsOpen" :aria-label="t('付箋配置','Note layout')" @click="toggleNoteTools">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M3 4h8v8H3V4Zm10 0h8v8h-8V4ZM3 14h8v7H3v-7Zm10 0h8v7h-8v-7Z"/><path d="m6 2 2 2-2 2V5H2V3h4V2Zm12 11 2 2-2 2v-1h-4v-2h4v-1Z"/></svg>
      </button>
      <button class="dock-home" :aria-label="t('ホーム','Home')" @click="go('/board')"><span aria-hidden="true">⌂</span></button>
      <button class="dock-search drawer-mini-action" :aria-label="t('検索','Search')" @click="go('/organize')">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M10.5 3a7.5 7.5 0 1 1-4.7 13.3L2 20.1 3.9 22l3.8-3.8A7.5 7.5 0 0 1 10.5 3Zm0 2a5.5 5.5 0 1 0 0 11 5.5 5.5 0 0 0 0-11Z"/></svg>
      </button>
      <button class="dock-add" :aria-expanded="addOpen" :aria-label="t('ローカルへ追加','Add locally')" @pointerdown="addPointerDown" @pointerup="addPointerUp" @pointerleave="addPointerCancel" @pointercancel="addPointerCancel" @click="onAddClick"><span aria-hidden="true">{{addOpen?'×':'＋'}}</span></button>
    </div>

    <div v-if="homeVisible" id="mvsticky-trash-target" class="drawer-trash-target" :class="{hover:trashHover,busy:trashBusy}" role="img" :aria-label="trashBusy?t('ゴミ箱へ移動中','Moving to trash'):t('付箋をここへドラッグしてゴミ箱へ移動','Drag a note here to move it to trash')" :title="t('付箋をゴミ箱へ移動','Move note to trash')">
      <svg viewBox="0 0 64 72" aria-hidden="true"><g class="trash-lid"><path d="M18 14h28l4 8H14l4-8Z"/><path d="M25 7h14l3 7H22l3-7Z"/></g><path class="trash-body" d="M17 24h30l-3 39H20l-3-39Zm8 7 2 25h4l-1-25h-5Zm10 0-1 25h4l2-25h-5Z"/></svg>
    </div>

    <section class="add-fan" :class="{open:addOpen,'mode-local':addMode==='local'}" :aria-label="t('追加する種類','Add type')">
      <button style="--i:0" :aria-label="t('テキストを追加','Add text')" @click="go(buildAddRoute('text'))"><span class="add-fan-icon">📝</span><small>{{t('文章','Text')}}</small></button>
      <button style="--i:1" class="speech-fan-button" :disabled="speechPermissionBusy" :title="t('音声入力を開始','Start voice input')" :aria-label="t('音声入力を開始','Start voice input')" @click="openSpeechInput">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 14a4 4 0 0 0 4-4V6a4 4 0 1 0-8 0v4a4 4 0 0 0 4 4Zm-2-8a2 2 0 1 1 4 0v4a2 2 0 1 1-4 0V6Zm-5 4h2a5 5 0 0 0 10 0h2a7 7 0 0 1-6 6.9V20h4v2H7v-2h4v-3.1A7 7 0 0 1 5 10Z"/></svg><small>{{t('認識','Dictation')}}</small>
      </button>
      <button style="--i:2" class="add-record-audio" :aria-label="t('録音を追加','Add voice recording')" @click="openNative('audio')"><span class="add-fan-icon">🎙️</span><small>{{t('録音','Record audio')}}</small></button>
      <button style="--i:3" class="add-music-file" :aria-label="t('音楽ファイルを追加','Add music file')" @click="openNative('music')"><span class="add-fan-icon">🎧</span><small>{{t('音楽','Audio file')}}</small></button>
      <button style="--i:4" class="add-camera-photo" :aria-label="t('カメラ画像を追加','Add camera image')" @click="openNative('camera')"><span class="add-fan-icon">📷</span><small>{{t('写真','Photo')}}</small></button>
      <button style="--i:5" class="add-record-video" :aria-label="t('録画を追加','Add camera video')" @click="openNative('video')"><span class="add-fan-icon">🎦</span><small>{{t('録画','Record video')}}</small></button>
      <button style="--i:6" class="add-movie-file" :aria-label="t('動画ファイルを追加','Add video file')" @click="openNative('movie')"><span class="add-fan-icon">🎞️</span><small>{{t('動画','Video file')}}</small></button>
      <button style="--i:7" :aria-label="t('ファイルを追加','Add file')" @click="openNative('file')"><span class="add-fan-icon">📎</span><small>添付</small></button>
    </section>
  </section>

</div>
</template>
