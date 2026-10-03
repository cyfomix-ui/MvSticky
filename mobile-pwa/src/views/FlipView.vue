<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import PreviewImage from '../components/PreviewImage.vue'
import { useNotesStore } from '../stores/notes'
import { useAuthStore } from '../stores/auth'
import { useAudioPlayerStore } from '../stores/audioPlayer'
import { saveSessionState } from '../services/storage'
const notes=useNotesStore(),auth=useAuthStore(),player=useAudioPlayerStore(),router=useRouter(),route=useRoute()
const index=ref(0),face=ref(0),startY=ref(0),startX=ref(0),offsetY=ref(0),gestureStart=ref(0),selectedInfo=ref<string>('')
const current=computed(()=>notes.filtered[index.value])
const faces=computed(()=>{const n=current.value;if(!n)return ['note'];const result=['note'];if(n.Media.length)result.push('media');if(n.Text||n.CreatedAt||n.UpdatedAt)result.push('details');return result})
function persist(){void saveSessionState({mode:'flip',selectedNoteId:current.value?.NoteId,detailFace:face.value,selectedMediaPath:selectedInfo.value,volume:player.volume})}
function changeNote(d:number){index.value=Math.max(0,Math.min(notes.filtered.length-1,index.value+d));offsetY.value=0;face.value=0;selectedInfo.value='';persist()}
function changeFace(d:number){const count=faces.value.length;face.value=(face.value+d+count)%count;persist()}
function touchStart(e:TouchEvent){if((e.target as HTMLElement).closest('.audio-control-bar,input,button,a,.scroll-area'))return;const t=e.touches[0];startY.value=t.clientY;startX.value=t.clientX;gestureStart.value=performance.now();offsetY.value=0}
function touchMove(e:TouchEvent){const t=e.touches[0],dy=t.clientY-startY.value,dx=t.clientX-startX.value;if(Math.abs(dy)>Math.abs(dx)*1.25){e.preventDefault();offsetY.value=Math.max(-innerHeight*.35,Math.min(innerHeight*.35,dy))}}
function touchEnd(e:TouchEvent){const t=e.changedTouches[0],dy=t.clientY-startY.value,dx=t.clientX-startX.value,elapsed=Math.max(1,performance.now()-gestureStart.value);if(Math.abs(dx)>Math.abs(dy)*1.25&&Math.abs(dx)>55)changeFace(dx<0?1:-1);else if(Math.abs(dy)>Math.abs(dx)*1.25&&(Math.abs(dy)>70||Math.abs(dy)/elapsed>.55))changeNote(dy<0?1:-1);else offsetY.value=0}
let mediaClickTimer=0
function mediaTap(path:string){clearTimeout(mediaClickTimer);mediaClickTimer=window.setTimeout(async()=>{const n=current.value,m=n?.Media.find(x=>x.RelativePath===path);if(!n||!m)return;if(m.Category==='Audio'||m.MimeType?.startsWith('audio/')){player.setNote(n);const i=player.playlist.findIndex(x=>x.RelativePath===path);if(player.noteId===n.NoteId&&player.index===i&&player.playing)player.stop();else await player.loadAndPlay(Math.max(0,i))}},250)}
function mediaDouble(path:string){clearTimeout(mediaClickTimer);selectedInfo.value=path;persist()}
watch(current,()=>persist())
onMounted(async()=>{await notes.loadCache();if(!auth.authenticated&&!(await auth.silentReconnect()))return router.replace('/login');if(navigator.onLine)notes.refresh().catch(()=>{});const id=String(route.params.id||'');const found=notes.filtered.findIndex(n=>n.NoteId===id);if(found>=0)index.value=found;else return router.replace('/board');persist()})
</script>
<template><main class="flip-page immersive-page"><section class="flip-stage" @touchstart="touchStart" @touchmove="touchMove" @touchend="touchEnd"><div v-if="notes.filtered[index-1]" class="paper-edge edge-top"></div><article v-if="current" class="single-flip-card" :style="{transform:`translate3d(0,${offsetY}px,0)`,background:current.Color||'#fff1a8'}">
<div v-if="faces[face]==='note'" class="note-content"><PreviewImage v-if="current.Preview?.LargePath" :path="current.Preview.LargePath" :alt="current.Title"><div class="fallback-note"></div></PreviewImage><header><h1>{{current.Title||'無題'}}</h1><small>{{current.UpdatedAt}}</small></header><p class="note-body">{{current.Text}}</p></div>
<div v-else-if="faces[face]==='media'" class="face-panel scroll-area"><h2>メディア</h2><button v-for="m in current.Media" :key="m.BlockId+m.RelativePath" class="media-row" :class="{active:player.noteId===current.NoteId&&player.current?.RelativePath===m.RelativePath}" @click="mediaTap(m.RelativePath)" @dblclick.prevent="mediaDouble(m.RelativePath)"><span>{{m.Category}}</span><strong>{{m.RelativePath.split('/').pop()}}</strong><small>{{Math.ceil(m.SizeBytes/1024)}} KB</small></button><section v-if="selectedInfo" class="file-info"><h3>ファイル情報</h3><template v-for="m in current.Media.filter(x=>x.RelativePath===selectedInfo)" :key="m.RelativePath"><p>ファイル名: {{m.RelativePath.split('/').pop()}}</p><p>MIME type: {{m.MimeType||'不明'}}</p><p>サイズ: {{m.SizeBytes}} bytes</p><p>付箋ID: {{current.NoteId}}</p><p>相対パス: {{m.RelativePath}}</p></template></section></div>
<div v-else class="face-panel scroll-area"><h2>詳細</h2><dl><dt>作成日時</dt><dd>{{current.CreatedAt||'不明'}}</dd><dt>更新日時</dt><dd>{{current.UpdatedAt||'不明'}}</dd><dt>Schema</dt><dd>{{current.SchemaVersion}}</dd><dt>サイズ</dt><dd>{{current.Width}} × {{current.Height}}</dd><dt>添付数</dt><dd>{{current.Media.length}}</dd></dl><p class="note-body">{{current.Text}}</p></div>
</article><div v-if="notes.filtered[index+1]" class="paper-edge edge-bottom"></div></section><div class="flip-position">{{notes.filtered.length?index+1:0}} / {{notes.filtered.length}} · {{face+1}} / {{faces.length}}</div></main></template>
