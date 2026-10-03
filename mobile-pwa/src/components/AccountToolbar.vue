<script setup lang="ts">
import { computed,onMounted,onUnmounted,ref,watch } from 'vue'
import { useAuthStore } from '../stores/auth'
const props=defineProps<{refresh:()=>Promise<string>;hidden?:boolean}>()
const auth=useAuthStore(),refreshing=ref(false),message=ref(''),online=ref(navigator.onLine),avatarLoaded=ref(false),failedPicture=ref('')
const profile=computed(()=>auth.profile)
const picture=computed(()=>{const value=profile.value?.picture?.trim()||'';if(!value)return '';return value.replace(/=s\d+(?:-c)?$/,'=s96-c')})
const initial=computed(()=>(profile.value?.name||profile.value?.email||'?').trim().charAt(0).toUpperCase())
const connectionClass=computed(()=>!online.value?'offline':auth.authenticated?'online':'reconnect')
watch(picture,()=>{avatarLoaded.value=false;failedPicture.value=''},{immediate:true})
async function chooseAccount(){
 if(auth.switching||!online.value)return
 if(auth.saved||auth.account)await auth.switchAccount()
 else try{await auth.connect(true,true)}catch{/* Google画面を閉じた場合は現在画面を維持 */}
}
async function refresh(){if(refreshing.value||auth.switching||!online.value)return;refreshing.value=true;message.value='Google Driveを更新しています';try{message.value=await props.refresh()}catch{message.value='Google Driveを更新できませんでした'}finally{refreshing.value=false;setTimeout(()=>message.value='',2400)}}
const onlineHandler=()=>online.value=true,offlineHandler=()=>online.value=false
onMounted(()=>{addEventListener('online',onlineHandler);addEventListener('offline',offlineHandler)})
onUnmounted(()=>{removeEventListener('online',onlineHandler);removeEventListener('offline',offlineHandler)})
</script>
<template><aside v-if="!hidden" class="account-toolbar" aria-label="Google Drive操作">
<button class="account-avatar-button" aria-label="Googleアカウントを選択" :disabled="auth.switching||!online" @click="chooseAccount">
  <img v-if="picture&&failedPicture!==picture" :key="picture" :src="picture" alt="" referrerpolicy="no-referrer" :class="{loaded:avatarLoaded}" @load="avatarLoaded=true" @error="avatarLoaded=false;failedPicture=picture">
  <span v-if="!avatarLoaded" class="account-initial">{{profile?initial:'♙'}}</span>
  <i class="account-state" :class="connectionClass"/>
</button>
<button class="account-refresh-button legacy-refresh-look" aria-label="Google Driveを更新" :disabled="refreshing||auth.switching||!online" @click="refresh">
  <svg :class="{spinning:refreshing}" viewBox="0 0 24 24" aria-hidden="true"><path d="M19.1 4.9A9 9 0 1 0 21 14h-2.2a6.8 6.8 0 1 1-1.25-7.85L14 9.7h8V1.7l-2.9 3.2Z"/></svg>
</button>
<p class="sr-only" aria-live="polite">{{message||auth.notice||auth.error}}</p></aside></template>
