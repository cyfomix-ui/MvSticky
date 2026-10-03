<script setup lang="ts">
import { onMounted } from 'vue'
import { useRouter } from 'vue-router'
import NoteCard from '../components/NoteCard.vue'
import { useAuthStore } from '../stores/auth'
import { useNotesStore } from '../stores/notes'
import { formatDate } from '../services/ui'
const auth=useAuthStore(); const notes=useNotesStore(); const router=useRouter()
onMounted(async()=>{ auth.clearExpired(); if(!auth.authenticated) return router.replace('/login'); if(!notes.lastFetchedAt) { try{await notes.refresh()}catch{/*shown*/} } })
async function logout(){ await auth.logout(); notes.notes=[]; await router.replace('/login') }
</script>
<template><main class="app-shell"><header class="topbar"><div><h1>MvSticky</h1><p>{{ auth.account?.email }}</p></div><button class="secondary" @click="logout">ログアウト</button></header>
<section class="toolbar"><input v-model="notes.search" type="search" placeholder="タイトル・本文を検索" aria-label="付箋検索"><select v-model="notes.order" aria-label="並び順"><option value="newest">新しい順</option><option value="oldest">古い順</option></select><button class="primary" :disabled="notes.loading" @click="notes.refresh">更新</button></section>
<p class="last-fetch">最終取得：{{ notes.lastFetchedAt ? formatDate(notes.lastFetchedAt.toISOString()) : '未取得' }}</p>
<div v-if="notes.loading" class="loading">Google Driveから付箋を取得中…</div><div v-else-if="notes.error" class="error-box">{{ notes.error }}</div>
<div v-else-if="notes.filtered.length===0" class="empty">Cloudへ転送された付箋はありません。Windows版MvStickyで付箋を右クリックし、「Cloudへ転送」を実行してください。</div>
<section v-else class="notes-grid"><NoteCard v-for="note in notes.filtered" :key="note.NoteId" :note="note" /></section></main></template>