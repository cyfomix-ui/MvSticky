<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, ref } from 'vue'
import { createYouTubeThumbnailUrl, sampleMedia } from '../config/sampleMedia'

defineProps<{ compact?: boolean }>()

type YouTubePlayerState = -1 | 0 | 1 | 2 | 3 | 5
interface YouTubePlayerEvent { data: number }
interface YouTubeErrorEvent { data: number }
interface YouTubePlayer {
  destroy(): void
  playVideo(): void
}
interface YouTubeNamespace {
  Player: new (element: HTMLElement, options: {
    host: string
    videoId: string
    width: string
    height: string
    playerVars: Record<string, number | string>
    events: {
      onReady: (event: { target: YouTubePlayer }) => void
      onStateChange: (event: YouTubePlayerEvent) => void
      onError: (event: YouTubeErrorEvent) => void
      onAutoplayBlocked?: () => void
    }
  }) => YouTubePlayer
  PlayerState: { PLAYING: YouTubePlayerState }
}

declare global {
  interface Window {
    YT?: YouTubeNamespace
    onYouTubeIframeAPIReady?: () => void
  }
}

const online = ref(navigator.onLine)
const message = ref('')
const playerOpen = ref(false)
const playerHost = ref<HTMLElement | null>(null)
const playbackState = ref<'idle' | 'loading' | 'playing' | 'blocked' | 'error'>('idle')
const fallbackRequired = ref(false)
const position = ref({ x: 0, y: 0 })
const dragging = ref<{ pointerId: number; startX: number; startY: number; originX: number; originY: number } | null>(null)
const thumbnailUrl = computed(() => sampleMedia.enabled ? createYouTubeThumbnailUrl(sampleMedia.youtubeVideoId) : null)
const available = computed(() => sampleMedia.enabled && !!thumbnailUrl.value)
const playerStyle = computed(() => ({ transform: `translate3d(${position.value.x}px,${position.value.y}px,0)` }))
let player: YouTubePlayer | null = null
let playbackTimer = 0
let apiPromise: Promise<YouTubeNamespace> | null = null

function loadYouTubeApi(): Promise<YouTubeNamespace> {
  if (window.YT?.Player) return Promise.resolve(window.YT)
  if (apiPromise) return apiPromise
  apiPromise = new Promise<YouTubeNamespace>((resolve, reject) => {
    const timeout = window.setTimeout(() => reject(new Error('YouTube Player APIの読み込みがタイムアウトしました')), 10000)
    const previousReady = window.onYouTubeIframeAPIReady
    window.onYouTubeIframeAPIReady = () => {
      previousReady?.()
      window.clearTimeout(timeout)
      if (window.YT?.Player) resolve(window.YT)
      else reject(new Error('YouTube Player APIを初期化できませんでした'))
    }
    if (!document.querySelector('script[data-mvsticky-youtube-api]')) {
      const script = document.createElement('script')
      script.src = 'https://www.youtube.com/iframe_api'
      script.async = true
      script.dataset.mvstickyYoutubeApi = '1'
      script.onerror = () => {
        window.clearTimeout(timeout)
        reject(new Error('YouTube Player APIを読み込めませんでした'))
      }
      document.head.appendChild(script)
    }
  }).finally(() => { apiPromise = null })
  return apiPromise
}

function clearPlaybackTimer() {
  window.clearTimeout(playbackTimer)
  playbackTimer = 0
}
function destroyPlayer() {
  clearPlaybackTimer()
  player?.destroy()
  player = null
}
function showFallback(text: string, state: 'blocked' | 'error' = 'blocked') {
  playbackState.value = state
  fallbackRequired.value = true
  message.value = text
}
function openExternalYouTube(): boolean {
  const opened = window.open(sampleMedia.watchUrl, '_blank', 'noopener,noreferrer')
  return !!opened
}
function closeAndOpenExternal(reason: string) {
  destroyPlayer()
  dragging.value = null
  playbackState.value = 'error'
  fallbackRequired.value = true
  message.value = reason
  playerOpen.value = false
  const opened = openExternalYouTube()
  if (!opened) {
    message.value = `${reason} 外部起動がブロックされました。「YouTubeで開く」を押してください。`
    playerOpen.value = true
  }
}
function handlePlayerError(code: number) {
  closeAndOpenExternal(`埋め込み再生エラー（${code}）。YouTubeで開きます。`)
}
function handleAutoplayBlocked() {
  clearPlaybackTimer()
  showFallback('自動再生がブロックされました。プレイヤー内で再生するか、YouTubeで開いてください。')
}
function handleStateChange(event: YouTubePlayerEvent) {
  if (event.data === window.YT?.PlayerState.PLAYING) {
    clearPlaybackTimer()
    playbackState.value = 'playing'
    fallbackRequired.value = false
    message.value = ''
  }
}
async function createPlayer() {
  playbackState.value = 'loading'
  fallbackRequired.value = false
  message.value = 'YouTubeプレイヤーを準備しています…'
  await nextTick()
  if (!playerHost.value || !playerOpen.value) return
  try {
    const yt = await loadYouTubeApi()
    if (!playerHost.value || !playerOpen.value) return
    destroyPlayer()
    player = new yt.Player(playerHost.value, {
      host: 'https://www.youtube-nocookie.com',
      videoId: sampleMedia.youtubeVideoId,
      width: '100%',
      height: '100%',
      playerVars: { autoplay: 1, playsinline: 1, rel: 0, controls: 1, enablejsapi: 1 },
      events: {
        onReady: event => {
          message.value = '再生を開始しています…'
          event.target.playVideo()
          clearPlaybackTimer()
          playbackTimer = window.setTimeout(() => {
            if (playbackState.value !== 'playing') showFallback('再生を確認できません。「YouTubeで開く」から再生してください。')
          }, 6000)
        },
        onStateChange: handleStateChange,
        onError: event => handlePlayerError(event.data),
        onAutoplayBlocked: handleAutoplayBlocked
      }
    })
  } catch (error) {
    const reason = error instanceof Error ? error.message : 'YouTubeプレイヤーを読み込めませんでした。'
    closeAndOpenExternal(`${reason} YouTubeで開きます。`)
  }
}
function openSample(event?: Event) {
  event?.preventDefault()
  message.value = ''
  fallbackRequired.value = false
  if (!online.value) {
    message.value = 'YouTube動画の再生にはインターネット接続が必要です'
    return
  }
  playerOpen.value = true
  void createPlayer()
}
function closePlayer() {
  destroyPlayer()
  playerOpen.value = false
  dragging.value = null
  playbackState.value = 'idle'
  fallbackRequired.value = false
  message.value = ''
}
function openYouTube() {
  if (!online.value) {
    message.value = 'YouTube動画の再生にはインターネット接続が必要です'
    return
  }
  if (!openExternalYouTube()) {
    showFallback('外部起動がブロックされました。もう一度「YouTubeで開く」を押してください。', 'error')
    playerOpen.value = true
  }
}
function startDrag(event: PointerEvent) {
  if ((event.target as Element | null)?.closest('button,a')) return
  dragging.value = { pointerId: event.pointerId, startX: event.clientX, startY: event.clientY, originX: position.value.x, originY: position.value.y }
  ;(event.currentTarget as HTMLElement).setPointerCapture(event.pointerId)
}
function moveDrag(event: PointerEvent) {
  const drag = dragging.value
  if (!drag || drag.pointerId !== event.pointerId) return
  const maxX = Math.max(0, window.innerWidth - 220)
  const maxY = Math.max(0, window.innerHeight - 220)
  position.value = {
    x: Math.max(-maxX, Math.min(maxX, drag.originX + event.clientX - drag.startX)),
    y: Math.max(-maxY, Math.min(maxY, drag.originY + event.clientY - drag.startY))
  }
}
function endDrag(event: PointerEvent) {
  if (dragging.value?.pointerId === event.pointerId) dragging.value = null
}
function onKeydown(event: KeyboardEvent) { if (event.key === 'Escape') closePlayer() }
function onOnline() { online.value = true }
function onOffline() { online.value = false; if (playerOpen.value) showFallback('インターネット接続が切断されました。') }

onMounted(() => {
  addEventListener('online', onOnline)
  addEventListener('offline', onOffline)
  addEventListener('keydown', onKeydown)
})
onUnmounted(() => {
  removeEventListener('online', onOnline)
  removeEventListener('offline', onOffline)
  removeEventListener('keydown', onKeydown)
  closePlayer()
})
</script>

<template>
  <section v-if="available" class="sample-media-launcher" :class="{ compact }" aria-label="サンプル動画">
    <button v-if="compact" type="button" class="sample-media-operator" aria-label="Operator サンプル動画を再生" title="Operator" @click="openSample">Operator</button>
    <button v-else type="button" class="sample-media-card" @click="openSample">
      <span class="sample-media-thumb"><img :src="thumbnailUrl || ''" :alt="sampleMedia.title" loading="lazy" decoding="async"><span class="sample-media-play" aria-hidden="true">▶</span></span>
      <span class="sample-media-copy"><strong>{{ sampleMedia.title }}</strong><small>{{ sampleMedia.description }}</small><b>サンプルを観る</b></span>
    </button>
    <p v-if="message && !playerOpen" class="sample-media-message" role="status">{{ message }}</p>

    <aside v-if="playerOpen" class="sample-media-mini-player" :class="{ 'needs-fallback': fallbackRequired }" :style="playerStyle" role="dialog" aria-modal="false" :aria-label="sampleMedia.title">
      <header class="sample-media-mini-header" @pointerdown="startDrag" @pointermove="moveDrag" @pointerup="endDrag" @pointercancel="endDrag">
        <strong>Operator</strong><span>ドラッグで移動</span><button type="button" aria-label="閉じる" title="閉じる" @click="closePlayer">×</button>
      </header>
      <div class="sample-media-mini-frame"><div ref="playerHost" class="sample-media-youtube-host" :aria-label="sampleMedia.title"></div></div>
      <p v-if="message" class="sample-media-mini-status" role="status">{{ message }}</p>
      <footer><span>{{ fallbackRequired ? '外部再生を利用できます' : '再生できない場合' }}</span><button type="button" :class="{ primary: fallbackRequired }" @click="openYouTube">YouTubeで開く</button></footer>
    </aside>
  </section>
</template>
