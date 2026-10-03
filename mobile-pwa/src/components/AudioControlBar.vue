<script setup lang="ts">
import { computed,ref } from 'vue'
import MediaTagThumb from './MediaTagThumb.vue'
import { t } from '../services/i18n'
import { isIOS,useAudioPlayerStore } from '../stores/audioPlayer'
import { useAuthStore } from '../stores/auth'

const player=useAudioPlayerStore(),auth=useAuthStore(),ios=isIOS(),mediaListOpen=ref(false),reconnecting=ref(false)
const visible=computed(()=>player.visible&&player.playlist.length>0)
const fmt=(value:number)=>`${Math.floor(value/60)}:${String(Math.floor(value%60)).padStart(2,'0')}`
function close(event:Event){event.stopPropagation();mediaListOpen.value=false;player.closePlayer()}
function toggleMediaList(){mediaListOpen.value=!mediaListOpen.value}
const noteMedia=computed(()=>player.activeNote?.Media??[])
const noteColor=computed(()=>player.activeNote?.Color||'#33413d')
function mediaName(path:string){return path.split('/').pop()||path}
function mediaIcon(category:string,mime=''){const c=category.toLowerCase();if(c.includes('audio')||mime.startsWith('audio/'))return '♫';if(c.includes('video')||mime.startsWith('video/'))return '▶';if(c.includes('image')||mime.startsWith('image/'))return '▣';return '📎'}

async function reconnectAndRetry(){
  reconnecting.value=true
  try{await auth.ensureConnected(true);await player.retryCurrent()}
  catch(error){player.error=error instanceof Error?error.message:String(error)}
  finally{reconnecting.value=false}
}
</script>

<template>
<section v-if="visible" class="audio-control-bar" :aria-label="t('音声再生操作','Audio playback controls')" data-no-pull @pointerdown.stop @touchstart.stop>
  <button class="audio-note-context" :title="player.noteTitle" :aria-expanded="mediaListOpen" @click="toggleMediaList">
    <span aria-hidden="true">▣</span><small>{{t('再生中の付箋','Playing note')}}</small><strong>{{player.noteTitle}}</strong>
  </button>
  <section v-if="mediaListOpen" class="audio-note-media-popover" :style="{'--note-color':noteColor}" aria-label="付箋内メディア一覧"><button class="audio-media-close" aria-label="一覧を閉じる" @click="mediaListOpen=false">×</button><strong>{{player.noteTitle}}</strong><ul><li v-for="media in noteMedia" :key="`${media.BlockId}:${media.RelativePath}`"><span>{{mediaIcon(media.Category,media.MimeType||'')}}</span><span>{{mediaName(media.RelativePath)}}</span></li></ul></section>
  <div class="audio-track">
    <span class="audio-track-thumb" aria-hidden="true"><i>♪</i><MediaTagThumb v-if="player.trackArtwork" :media="player.trackArtwork" :alt="player.trackName"/></span>
    <strong :title="player.trackName">{{player.trackName}}</strong>
    <span>{{player.index+1}} / {{player.playlist.length}}</span>
    <span class="audio-cache-state">{{player.cacheStatus==='cached'?'📱':player.cacheStatus==='offline'?'📴':player.cacheStatus==='stale'?'⚠':'☁'}}</span>
    <button class="audio-close" :aria-label="t('プレイヤーを閉じる','Close player')" :title="t('プレイヤーを閉じる','Close player')" @pointerdown.stop @touchstart.stop @click="close"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6.4 5 12 10.6 17.6 5 19 6.4 13.4 12 19 17.6 17.6 19 12 13.4 6.4 19 5 17.6 10.6 12 5 6.4z"/></svg></button>
  </div>
  <p v-if="player.subtitleLine" class="audio-subtitle-line" aria-live="polite">{{player.subtitleLine}}</p>
  <div class="audio-buttons"><button :aria-label="t('前の曲','Previous track')" @click="player.previous">⏮</button><button class="play-main" :aria-label="t('再生または一時停止','Play or pause')" @click="player.playing?player.pause():player.play()">{{player.playing?'⏸':'▶'}}</button><button :aria-label="t('停止','Stop')" @click="player.stop">⏹</button><button :aria-label="t('次の曲','Next track')" @click="player.next">⏭</button></div>
  <div class="audio-seek"><span>{{fmt(player.currentTime)}}</span><input :aria-label="t('再生位置','Playback position')" type="range" min="0" :max="Math.max(1,player.duration)" step="0.1" :value="player.currentTime" @input="player.seek(Number(($event.target as HTMLInputElement).value))"><span>{{fmt(player.duration)}}</span></div>
  <div v-if="!ios" class="audio-volume"><button :aria-label="t('ミュート','Mute')" @click="player.setMuted(!player.muted)">{{player.muted?'🔇':'🔊'}}</button><input :aria-label="t('音量','Volume')" type="range" min="0" max="1" step="0.01" :value="player.volume" @input="player.setVolume(Number(($event.target as HTMLInputElement).value))"><output>{{Math.round(player.volume*100)}}%</output></div>
  <div v-else class="ios-volume"><span aria-hidden="true">🔊</span><span>{{t('音量はiPhone本体の音量ボタンで調整してください','Use the iPhone volume buttons')}}</span></div>
  <p v-if="player.status" class="audio-cache-message">{{player.status}}<span v-if="player.totalBytes"> · {{(player.loadedBytes/1024/1024).toFixed(1)}} / {{(player.totalBytes/1024/1024).toFixed(1)}} MB</span></p>
  <p v-if="player.error" class="error-small">{{player.error}}</p><button v-if="player.requiresReconnect" class="audio-reconnect-button" :disabled="reconnecting" @click="reconnectAndRetry">{{reconnecting?t('再接続中…','Reconnecting...'):t('Googleへ再接続して再生','Reconnect Google and play')}}</button>
</section>
</template>
