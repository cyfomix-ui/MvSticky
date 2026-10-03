<script setup lang="ts">
import { nextTick, onBeforeUnmount, ref, watch } from 'vue'
import type { SamplePackMedia } from '../services/samplePack'
import { externalSampleUrl } from '../services/samplePack'
import { t } from '../services/i18n'
const props=defineProps<{media:SamplePackMedia|null;packUrl?:string}>(),emit=defineEmits<{close:[]}>()
const video=ref<HTMLVideoElement>(),audio=ref<HTMLAudioElement>(),started=ref(false),error=ref('')
function release(){for(const el of [video.value,audio.value]){if(!el)continue;try{el.pause();el.removeAttribute('src');el.load()}catch{}}started.value=false}
async function start(){if(!props.media)return;error.value='';started.value=true;await nextTick();const el=props.media.type==='video'?video.value:audio.value;try{await el?.play()}catch{error.value=t('自動再生が制限されました。再生ボタンを押してください。','Autoplay was blocked. Press play.') }}
function close(){release();emit('close')}
function failed(){error.value=t('外部サンプルを再生できません。ネットワーク、GitHub配信、CSPまたはRange対応を確認してください。','External sample playback failed. Check the network, GitHub delivery, CSP, or Range support.')}
function openExternal(){const url=props.media?externalSampleUrl(props.media,props.packUrl):'';if(url)window.open(url,'_blank','noopener,noreferrer')}
watch(()=>props.media,()=>{release();error.value=''})
onBeforeUnmount(release)
</script>
<template><section v-if="media" class="external-sample-overlay" role="dialog" aria-modal="true" :aria-label="media.title" @click.self="close"><div class="external-sample-card"><button class="external-sample-close" @click="close">←</button><h2>{{media.title}}</h2><p v-if="!started">{{t('動画本体はまだ取得していません。再生を押した時だけGitHub Releasesへ接続します。','The media has not been requested yet. GitHub Releases is contacted only after pressing play.')}}</p><button v-if="!started" class="primary external-sample-start" @click="start">▶ {{t('サンプルを観る','Watch sample')}}</button><video v-if="started&&media.type==='video'" ref="video" :src="externalSampleUrl(media,packUrl)" controls playsinline webkit-playsinline preload="metadata" @error="failed"></video><audio v-else-if="started&&media.type==='audio'" ref="audio" :src="externalSampleUrl(media,packUrl)" controls preload="metadata" @error="failed"></audio><p v-if="error" class="error-box">{{error}}</p><button v-if="error" class="secondary" @click="openExternal">{{t('外部URLを開く','Open external URL')}}</button><small>{{t('通常再生ではGoogle Driveへ保存しません。画面を閉じると再生と読み込みを停止します。','Normal playback does not save to Google Drive. Closing this view stops playback and loading.')}}</small></div></section></template>
