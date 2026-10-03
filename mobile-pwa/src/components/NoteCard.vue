<script setup lang="ts">
import type { CloudNoteDocument } from '../models/cloud'
import { noteBackground, readableTextColor, formatDate, excerpt } from '../services/ui'
defineProps<{ note: CloudNoteDocument }>()
</script>
<template><router-link class="note-card" :to="`/notes/${note.NoteId}`" :style="{ background: noteBackground(note.Color, note.Opacity), color: readableTextColor(note.Color) }">
  <h2>{{ note.Title || '無題の付箋' }}</h2><p>{{ excerpt(note.Text, 160) || '（本文なし）' }}</p>
  <dl><div><dt>更新</dt><dd>{{ formatDate(note.UpdatedAt) }}</dd></div><div><dt>Cloud転送</dt><dd>{{ formatDate(note.TransferredAtUtc) }}</dd></div><div><dt>添付</dt><dd>{{ note.Media.length }}件</dd></div><div><dt>Version</dt><dd>{{ note.ApplicationVersion || '-' }}</dd></div></dl>
</router-link></template>