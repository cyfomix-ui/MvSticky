<script setup lang="ts">
import type { CloudMediaReference } from '../models/cloud'
import MediaGestureViewer from './MediaGestureViewer.vue'
defineProps<{noteId:string;media:CloudMediaReference;title:string}>()
</script>
<template><MediaGestureViewer :note-id="noteId" :media="media" :title="title" kind="image"/></template>
