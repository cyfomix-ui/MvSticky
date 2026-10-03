<script setup lang="ts">
import { computed, ref } from 'vue'

const props = withDefaults(defineProps<{ disabled?: boolean; onRefresh: () => Promise<string|void> }>(), { disabled:false })
const pulling = ref(false), refreshing = ref(false), distance = ref(0), message = ref('')
let startX = 0, startY = 0, eligible = false
const threshold = 72
const text = computed(() => refreshing.value ? (message.value || '更新しています…') : distance.value >= threshold ? '離して更新' : '下へ引いて更新')
const style = computed(() => ({ transform:`translate(-50%, ${Math.min(88, Math.max(-64, distance.value - 58))}px)`, opacity: pulling.value || refreshing.value || message.value ? '1' : '0' }))
function isInteractive(target: EventTarget|null) { return target instanceof Element && Boolean(target.closest('button,input,select,textarea,a,[role="button"],[data-no-pull],[data-draggable-note],.audio-control-bar')) }
function onStart(e: TouchEvent) {
  if (props.disabled || refreshing.value || e.touches.length !== 1 || isInteractive(e.target)) return
  const t=e.touches[0]; startX=t.clientX; startY=t.clientY
  eligible = startY <= 110 && window.scrollY <= 0 && !document.querySelector('[data-scroll-root][data-not-at-top="true"]')
}
function onMove(e: TouchEvent) {
  if (!eligible || e.touches.length !== 1) return
  const t=e.touches[0], dx=t.clientX-startX, dy=t.clientY-startY
  if (dy <= 0 || Math.abs(dx) > Math.abs(dy)*.65) { eligible=false; distance.value=0; pulling.value=false; return }
  pulling.value=true; distance.value=Math.min(120,dy*.58)
  if (distance.value > 8) e.preventDefault()
}
async function onEnd() {
  if (!eligible) { reset(); return }
  const shouldRefresh=distance.value>=threshold
  reset(false)
  if (!shouldRefresh) return
  refreshing.value=true; message.value='更新しています…'
  try { message.value=(await props.onRefresh()) || '更新しました' } catch { message.value='更新できませんでした' }
  finally { refreshing.value=false; setTimeout(()=>message.value='',1400); distance.value=0 }
}
function reset(clearMessage=true){eligible=false;pulling.value=false;distance.value=0;if(clearMessage)message.value=''}
</script>
<template>
  <div class="pull-refresh-host" @touchstart.passive="onStart" @touchmove="onMove" @touchend="onEnd" @touchcancel="reset()">
    <div class="pull-refresh-indicator" :class="{refreshing}" :style="style" role="status" aria-live="polite">
      <span class="pull-refresh-spinner" aria-hidden="true"></span><span>{{text}}</span>
    </div>
    <slot />
  </div>
</template>
