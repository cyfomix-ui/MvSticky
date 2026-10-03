<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import type { CloudMediaReference } from '../models/cloud'
import { useNotesStore } from '../stores/notes'

const props = defineProps<{ media?: CloudMediaReference | null; alt?: string }>()
const notes = useNotesStore()
const url = ref('')
const loading = ref(false)

function clearUrl()
{
  if (url.value)
  {
    URL.revokeObjectURL(url.value)
    url.value = ''
  }
}

async function load()
{
  if (!props.media || loading.value || url.value) return
  loading.value = true
  try
  {
    const result = await notes.loadMedia(props.media.RelativePath)
    const mime = result.contentType || props.media.MimeType || 'image/jpeg'
    const blob = result.blob.type === mime ? result.blob : new Blob([result.blob], { type: mime })
    url.value = URL.createObjectURL(blob)
  }
  catch
  {
    clearUrl()
  }
  finally
  {
    loading.value = false
  }
}

watch(() => props.media?.RelativePath, async () =>
{
  clearUrl()
  await load()
}, { immediate: true })

onBeforeUnmount(clearUrl)
</script>

<template>
  <span v-if="url" class="media-tag-thumb">
    <img :src="url" :alt="alt || ''">
  </span>
</template>
