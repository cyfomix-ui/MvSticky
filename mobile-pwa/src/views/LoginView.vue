<script setup lang="ts">
import { onBeforeUnmount,onMounted,ref } from 'vue'
import { useRoute,useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import { isWebClientConfigured,webClientIdDiagnostic } from '../services/googleIdentity'
import { APP_DISPLAY_NAME } from '../version'
const auth=useAuthStore(),router=useRouter(),route=useRoute(),autoConnecting=ref(false),online=ref(navigator.onLine),clientDiagnostic=webClientIdDiagnostic()
async function finish(){await router.replace(String(route.query.returnTo||auth.returnPath||'/board'))}
async function login(){try{await auth.connect(true,false);await finish()}catch{}}
async function different(){try{await auth.connect(true,true);await finish()}catch{}}
async function restoreSavedSession(){if(!auth.saved||auth.authenticated||!online.value)return;autoConnecting.value=true;try{if(await auth.silentReconnect())await finish()}finally{autoConnecting.value=false}}
const onlineHandler=()=>online.value=true,offlineHandler=()=>online.value=false
onMounted(()=>{addEventListener('online',onlineHandler);addEventListener('offline',offlineHandler);void restoreSavedSession()})
onBeforeUnmount(()=>{removeEventListener('online',onlineHandler);removeEventListener('offline',offlineHandler)})
</script>
<template><main class="login-page"><section class="login-panel compact-login-panel"><img src="/icons/pwa-192x192.png" alt="MvSticky" class="logo"><h1>MvSticky Mobile</h1><p v-if="!isWebClientConfigured()" class="error-box">{{clientDiagnostic.message}}</p><section v-if="auth.saved" class="saved-google-profile"><div class="saved-profile-avatar"><img v-if="auth.saved.picture" :src="auth.saved.picture" alt="" referrerpolicy="no-referrer"><span>{{(auth.saved.name||auth.saved.email).charAt(0)}}</span></div><strong>{{auth.saved.name}}</strong><small>{{auth.saved.email}}</small><button class="primary" :disabled="auth.busy||autoConnecting||!online||!isWebClientConfigured()" @click="login">{{auth.busy||autoConnecting?'Googleアカウントを確認中…':'このGoogleアカウントで続ける'}}</button><button class="secondary login-switch-button" :disabled="auth.busy||autoConnecting||!online||!isWebClientConfigured()" @click="different">別のGoogleアカウントを選択</button></section><button v-else class="primary" :disabled="auth.busy||!isWebClientConfigured()" @click="login">{{auth.busy?'Googleへ接続中…':'Googleアカウントでログイン'}}</button><details class="login-help"><summary aria-label="接続についての説明">?</summary><p>Windows版MvStickyがGoogle Driveの専用領域へ保存した付箋を表示します。この領域は通常のGoogle Drive画面には表示されません。</p><p>Googleのパスワードは取得しません。アクセストークンはメモリ内だけに保持します。</p></details><p v-if="auth.error" class="error-box">{{auth.error}}<br>{{auth.diagnostic.suggestion}}</p><p class="status">接続状態：{{auth.authenticated?'ログイン済み':online?'未ログイン':'オフライン'}}</p><p class="pwa-version" aria-label="PWAバージョン">{{APP_DISPLAY_NAME}}</p></section></main></template>
