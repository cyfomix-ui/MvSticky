<script setup lang="ts">
import { useRoute, useRouter } from 'vue-router'
const router=useRouter(), route=useRoute()
function settings(){router.push(route.path.startsWith('/flip/')?`/settings?note=${encodeURIComponent(String(route.params.id||''))}`:'/settings')}
</script>
<template><nav class="floating-dock" aria-label="主要操作">
<button class="dock-button dock-settings" aria-label="設定" title="設定" @click="settings"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M19.4 13a7.5 7.5 0 0 0 .1-1 7.5 7.5 0 0 0-.1-1l2-1.6-2-3.4-2.4 1a8 8 0 0 0-1.8-1L15 3.5h-4L10.7 6a8 8 0 0 0-1.8 1L6.5 6l-2 3.4 2 1.6a7.5 7.5 0 0 0-.1 1 7.5 7.5 0 0 0 .1 1l-2 1.6 2 3.4 2.4-1a8 8 0 0 0 1.8 1l.3 2.5h4l.3-2.5a8 8 0 0 0 1.8-1l2.4 1 2-3.4-2.1-1.6ZM13 15.5a3.5 3.5 0 1 1 0-7 3.5 3.5 0 0 1 0 7Z"/></svg></button>
<button class="dock-button dock-home" aria-label="ホーム" title="ホーム" @click="router.push('/board')"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="m3 11 9-8 9 8v10h-6v-6H9v6H3V11Z"/></svg></button>
<button class="dock-button dock-add" aria-label="追加" title="追加" @click="router.push('/add')"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M10 3h4v7h7v4h-7v7h-4v-7H3v-4h7V3Z"/></svg></button>
</nav></template>
