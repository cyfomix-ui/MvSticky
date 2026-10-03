<script setup lang="ts">
import { computed,onMounted,ref } from 'vue'
import { useRouter } from 'vue-router'
import PreviewImage from '../components/PreviewImage.vue'
import { useAuthStore } from '../stores/auth'
import { useNotesStore } from '../stores/notes'
import { useAudioPlayerStore } from '../stores/audioPlayer'
import type { CloudMediaReference, CloudNoteDocument } from '../models/cloud'
import { formatDate } from '../services/ui'
import { t } from '../services/i18n'

const auth=useAuthStore(),notes=useNotesStore(),player=useAudioPlayerStore(),router=useRouter()
const mediaFilter=ref('')
const hasAudio=(note:CloudNoteDocument)=>note.Media.some((m:CloudMediaReference)=>m.Category==='Audio'||m.MimeType?.startsWith('audio/'))
const hasImage=(note:CloudNoteDocument)=>note.Media.some((m:CloudMediaReference)=>m.Category==='Image'||m.MimeType?.startsWith('image/'))
const hasVideo=(note:CloudNoteDocument)=>note.Media.some((m:CloudMediaReference)=>m.Category==='Video'||m.MimeType?.startsWith('video/'))
function inferredKind(note:CloudNoteDocument){
 const explicit=(note.SourceKind||'').toLowerCase()
 if(['text','audio','music','camera','video','movie','file'].includes(explicit))return explicit
 if(hasAudio(note))return'music'
 if(hasVideo(note))return'movie'
 if(hasImage(note))return'camera'
 if(note.Media.length)return'file'
 return'text'
}
function mediaIcon(note:CloudNoteDocument){return({text:'📝',audio:'🎙️',music:'🎧',camera:'📷',video:'🎦',movie:'🎞️',file:'📎'} as Record<string,string>)[inferredKind(note)]||'📝'}
const filteredNotes=computed(()=>mediaFilter.value?notes.filtered.filter(n=>inferredKind(n)===mediaFilter.value):notes.filtered)
async function openLikeBoard(note:CloudNoteDocument){if(hasAudio(note)){await player.toggleNote(note);return}if(hasImage(note)){await router.push(`/detail/${encodeURIComponent(note.NoteId)}?image=1`);return}if(hasVideo(note)){await router.push(`/detail/${encodeURIComponent(note.NoteId)}?play=video`);return}await router.push(`/detail/${encodeURIComponent(note.NoteId)}`)}
onMounted(async()=>{auth.clearExpired();if(!auth.authenticated)return router.replace('/login');if(!notes.lastFetchedAt)try{await notes.refresh()}catch{}})
</script>
<template>
<main class="app-shell search-page route-overlay-page">
 <header class="search-title-panel"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M10.5 3a7.5 7.5 0 1 1-4.7 13.3L2 20.1 3.9 22l3.8-3.8A7.5 7.5 0 0 1 10.5 3Zm0 2a5.5 5.5 0 1 0 0 11 5.5 5.5 0 0 0 0-11Z"/></svg><div><h1>{{t('付箋検索','Note search')}}</h1><p>MvSticky</p></div></header>
 <section class="toolbar search-toolbar note-search-toolbar">
  <div class="note-search-first-row">
   <select v-model="mediaFilter" class="search-media-filter" :aria-label="t('メディア種別','Media type')"><option value="">{{t('すべて','All')}}</option><option value="text">📝</option><option value="audio">🎙️</option><option value="music">🎧</option><option value="camera">📷</option><option value="video">🎦</option><option value="movie">🎞️</option><option value="file">📎</option></select>
   <select v-model="notes.order" class="note-search-order" :aria-label="t('並び順','Sort order')"><option value="newest">{{t('新しい順','Newest')}}</option><option value="oldest">{{t('古い順','Oldest')}}</option><option value="title">{{t('タイトル順','Title')}}</option></select>
  </div>
  <input v-model="notes.search" class="note-search-input" type="search" :placeholder="t('タイトル・本文を検索','Search title or body')" :aria-label="t('付箋検索','Search notes')">
  <button class="primary note-search-refresh" :disabled="notes.loading" @click="notes.refresh">{{t('更新','Refresh')}}</button>
 </section>
 <p class="last-fetch">{{t('最終取得','Last fetched')}}：{{notes.lastFetchedAt?formatDate(notes.lastFetchedAt.toISOString()):t('未取得','Not fetched')}}</p>
 <div v-if="notes.loading" class="loading">{{t('Google Driveから付箋を取得中…','Loading notes from Google Drive...')}}</div><div v-else-if="notes.error" class="error-box">{{notes.error}}</div><div v-else-if="filteredNotes.length===0" class="empty">{{t('一致する付箋はありません。','No matching notes.')}}</div>
 <section v-else class="search-result-list" :aria-label="t('検索結果','Search results')">
  <article v-for="note in filteredNotes" :key="note.NoteId" class="search-result-row">
   <button class="search-result-main" @click="openLikeBoard(note)"><span class="search-result-thumb"><PreviewImage :path="note.Preview?.SmallPath" :small-path="note.Preview?.SmallPath" :large-path="note.Preview?.LargePath" :preview-revision="note.Preview?.PreviewRevision" :alt="note.Title||t('無題','Untitled')"><span class="search-thumb-fallback" aria-hidden="true">{{mediaIcon(note)}}</span></PreviewImage></span><span class="search-note-title">{{note.Title||t('無題の付箋','Untitled note')}}</span></button>
   <button class="search-note-kind" :aria-label="t('再生または表示','Play or open')" @click="openLikeBoard(note)">{{mediaIcon(note)}}</button>
  </article>
 </section>
</main>
</template>
