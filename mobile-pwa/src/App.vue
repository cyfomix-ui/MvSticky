<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import OfflineBanner from './components/OfflineBanner.vue'
import BottomDrawer from './components/BottomDrawer.vue'
import AudioControlBar from './components/AudioControlBar.vue'
import PullToRefresh from './components/PullToRefresh.vue'
import { useAuthStore } from './stores/auth'
import { useNotesStore } from './stores/notes'
import { useAudioPlayerStore } from './stores/audioPlayer'
import { saveSessionState } from './services/storage'
import { checkAndApplyUpdate, type UpdatePhase } from './services/updateService'
import { t } from './services/i18n'
import { connectionTracker } from './services/connectionTracker'
import TransferStatusPanel from './components/TransferStatusPanel.vue'
import AccountToolbar from './components/AccountToolbar.vue'
import { cancelAllTransfers } from './services/transferProgress'
import { initializePwaInstall } from './services/pwaInstall'
initializePwaInstall()
const online=ref(navigator.onLine),switchMessage=ref(''),route=useRoute(),router=useRouter(),auth=useAuthStore(),notes=useNotesStore(),player=useAudioPlayerStore(),updatePhase=ref<UpdatePhase>('idle'),updateMessage=ref(''),updateAvailable=ref(false)
const videoPlaybackMode=computed(()=>route.path.startsWith('/note/')&&route.query.play==='video')
const backgroundBusy=computed(()=>auth.busy||notes.loading||['checking','downloading','applying'].includes(updatePhase.value))
const backgroundBusyText=computed(()=>notes.status||updateMessage.value||t('同期中…','Syncing...'))
const onSwitchStage=(event:Event)=>{const detail=(event as CustomEvent<{stage:string;message:string}>).detail;switchMessage.value=detail?.stage==='authenticating'?'':detail?.message||'';if(detail?.stage==='complete'||detail?.stage==='failed')setTimeout(()=>switchMessage.value='',detail?.message?1200:0)}
const updateOnline=()=>{online.value=navigator.onLine;if(!online.value)cancelAllTransfers(t('オフラインになりました','Went offline'))}
function setUpdate(p:UpdatePhase,m:string){updatePhase.value=p;updateMessage.value=m;updateAvailable.value=['downloading','applying','failed'].includes(p)||m.includes('新しいバージョン')}
async function finishPostUpdate(_interactive:boolean){await notes.loadCache().catch(()=>{});localStorage.removeItem('mvsticky.post-update-sync');await router.replace('/board')}
async function requestUpdate(){localStorage.setItem('mvsticky.post-update-sync','1');await saveSessionState({mode:route.path.startsWith('/flip')?'flip':route.path.startsWith('/settings')?'settings':route.path.startsWith('/add')?'add':'board',selectedNoteId:String(route.params.id??'')||undefined});const applied=await checkAndApplyUpdate(setUpdate);if(!applied&&updatePhase.value!=='failed')await finishPostUpdate(true);if(['current','failed'].includes(updatePhase.value))setTimeout(()=>{updatePhase.value='idle'},3500)}
async function refreshCurrentPage(){if(!navigator.onLine)return t('オフラインのため更新できません','Cannot refresh while offline');if(!auth.authenticated){auth.returnPath=route.fullPath;try{await auth.ensureConnected(true)}catch{return auth.error||t('Googleへの再ログインが必要です','Google sign-in is required')}}if(route.path==='/board'||route.path==='/'){let handled=false;await new Promise<void>((resolve,reject)=>{const detail={handled:false,resolve,reject};window.dispatchEvent(new CustomEvent('mvsticky-board-toolbar-refresh',{detail}));handled=detail.handled;if(!handled)resolve()});if(!handled)await notes.refresh();return t('同期して配置を更新しました','Synced and refreshed layout')}if(route.path==='/login'){await notes.refresh();await router.replace(auth.returnPath||'/board');return t('更新しました','Updated')}if(route.path.startsWith('/flip/')){const id=String(route.params.id??'');await notes.refresh();if(!notes.find(id))await router.replace('/board');return t('現在の付箋を更新しました','Updated the current note')}if(route.path==='/settings')return t('認証状態とキャッシュ情報を確認しました','Checked authentication and cache status');return t('ページの状態を更新しました','Updated page state')}
const retryTransfer=()=>{if(!navigator.onLine)return;window.dispatchEvent(new CustomEvent('mvsticky-local-upload-pending'));void refreshCurrentPage()}
const pageHide=()=>{cancelAllTransfers(t('画面を終了しました','Page hidden'));if(auth.accessToken)void connectionTracker.disconnected(auth.accessToken,true)}
onMounted(()=>{addEventListener('online',updateOnline);addEventListener('offline',updateOnline);addEventListener('pagehide',pageHide);addEventListener('mvsticky-transfer-retry',retryTransfer);addEventListener('mvsticky-account-switch-stage',onSwitchStage);auth.clearExpired();if(localStorage.getItem('mvsticky.post-update-sync')==='1'){localStorage.removeItem('mvsticky.post-update-sync');void notes.loadCache().catch(()=>{});void router.replace('/board')}})
function drawerChanged(open:boolean){if(open)player.hidePanel()}
onUnmounted(()=>{removeEventListener('online',updateOnline);removeEventListener('offline',updateOnline);removeEventListener('pagehide',pageHide);removeEventListener('mvsticky-transfer-retry',retryTransfer);removeEventListener('mvsticky-account-switch-stage',onSwitchStage)})
</script>
<template><OfflineBanner v-if="!online"/><div v-if="backgroundBusy" class="global-task-overlay" role="status" aria-live="polite"><div class="global-task-spinner"/><span>{{backgroundBusyText}}</span></div><TransferStatusPanel compact/><AccountToolbar :refresh="refreshCurrentPage" :hidden="videoPlaybackMode"/><div v-if="switchMessage" class="global-task-overlay account-switch-overlay" role="status" aria-live="assertive"><div class="global-task-spinner"/><span>{{switchMessage||t('Googleアカウントを切り替えています','Switching Google account')}}</span></div><div v-if="player.downloading" class="media-fetch-overlay" role="status" aria-live="polite"><div class="media-fetch-card"><div class="media-fetch-spinner"/><strong>{{t('取得中','Loading')}}</strong><span>{{player.trackName}}</span><progress v-if="player.totalBytes" :max="player.totalBytes" :value="player.loadedBytes"/><small v-if="player.totalBytes">{{player.progressPercent}}%</small></div></div><PullToRefresh :on-refresh="refreshCurrentPage" :disabled="$route.path.startsWith('/add')">
  <router-view v-slot="{ Component }">
    <KeepAlive include="BoardView" :max="2">
      <component :is="Component" :key="$route.name==='BoardView'?`board-${auth.boardGeneration}`:$route.fullPath" />
    </KeepAlive>
  </router-view>
</PullToRefresh><AudioControlBar v-if="$route.path!=='/login'&&$route.path!=='/cache-management'"/><BottomDrawer v-if="$route.path!=='/login'&&$route.path!=='/cache-management'&&!videoPlaybackMode&&!player.visible" :update-phase="updatePhase" :update-message="updateMessage" :update-available="updateAvailable" @update="requestUpdate" @open-change="drawerChanged"/><div v-if="updatePhase!=='idle'&&updatePhase!=='current'" class="update-toast" role="status"><span>{{updateMessage}}</span></div></template>
