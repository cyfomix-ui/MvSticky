import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { fetchAccount, requestAccessToken, revokeToken, diagnosticMessage, type GoogleAccount } from '../services/googleIdentity'
import { connectionTracker } from '../services/connectionTracker'
import { cancelAccountActivity, announceSwitchStage } from '../services/accountSwitchCoordinator'
import { diagnoseDriveError } from '../services/driveDiagnostics'
import { hashAccount } from '../services/mediaCache'
import { setActiveStorageAccount } from '../services/storage'
import { withTimeout } from '../services/asyncGuard'

const PROFILE='mvsticky.google.profile'
const SESSION='mvsticky.google.session-token'
export interface SavedProfile{email:string;name:string;picture?:string;sub:string;accountHash:string;lastLoginAt:string}
function readSavedProfile():SavedProfile|null{try{return JSON.parse(localStorage.getItem(PROFILE)||'null') as SavedProfile|null}catch{return null}}
interface SavedSession{token:string;expiresAt:number;sub:string}
function readSavedSession():SavedSession|null{try{const value=JSON.parse(sessionStorage.getItem(SESSION)||'null') as SavedSession|null;return value&&value.token&&value.expiresAt>Date.now()+30_000?value:null}catch{return null}}
function messageFor(error:unknown){const code=String((error as{code?:string})?.code??'');return diagnosticMessage(code)||(error instanceof Error?error.message:'Google Driveへ接続できませんでした。')}

export const useAuthStore=defineStore('auth',()=>{
 const saved=ref<SavedProfile|null>(readSavedProfile()),restoredSession=readSavedSession()
 const accessToken=ref<string|null>(restoredSession?.token??null),expiresAt=ref(restoredSession?.expiresAt??0),account=ref<GoogleAccount|null>(restoredSession&&saved.value?.sub===restoredSession.sub?{sub:saved.value.sub,email:saved.value.email,name:saved.value.name,picture:saved.value.picture}:null),busy=ref(false),switching=ref(false),error=ref(''),notice=ref(''),reconnectRequired=ref(false),returnPath=ref('/board'),boardGeneration=ref(0),diagnostic=ref(diagnoseDriveError(null))
 if(saved.value?.accountHash)setActiveStorageAccount(saved.value.accountHash)
 const authenticated=computed(()=>Boolean(accessToken.value&&expiresAt.value>Date.now()))
 const accountLabel=computed(()=>account.value?.email||(saved.value?.email?`${saved.value.email}（再接続が必要）`:'未接続'))
 const profile=computed(()=>account.value??saved.value)
 async function finalizeToken(token:string,tokenExpiresAt:number,newAccount:GoogleAccount){accessToken.value=token;expiresAt.value=tokenExpiresAt;account.value=newAccount;sessionStorage.setItem(SESSION,JSON.stringify({token,expiresAt:tokenExpiresAt,sub:newAccount.sub} satisfies SavedSession));const accountHash=await hashAccount(newAccount.sub);setActiveStorageAccount(accountHash);saved.value={email:newAccount.email,name:newAccount.name,picture:newAccount.picture,sub:newAccount.sub,accountHash,lastLoginAt:new Date().toISOString()};localStorage.setItem(PROFILE,JSON.stringify(saved.value));reconnectRequired.value=false;diagnostic.value={code:'connected',message:'Google Driveへ接続済みです。',suggestion:''};await connectionTracker.connected(token).catch(()=>{})}
 async function connect(interactive=false,useDifferentAccount=false){if(!navigator.onLine)throw new Error('オフラインのため接続できません。');if(busy.value||switching.value)throw new Error('Googleへの接続処理中です。');busy.value=true;error.value='';notice.value='';try{let response;try{response=await requestAccessToken({mode:useDifferentAccount?'switch-account':'reconnect',hint:useDifferentAccount?undefined:saved.value?.email,consent:interactive&&!saved.value})}catch(first){const code=String((first as{code?:string})?.code??'');if(!interactive||code==='access_denied'||code==='popup_closed')throw first;response=await requestAccessToken({mode:useDifferentAccount?'switch-account':'reconnect',hint:useDifferentAccount?undefined:saved.value?.email,consent:code==='consent_required'||code==='insufficient_scope'})}const newAccount=await fetchAccount(response.token);await finalizeToken(response.token,response.expiresAt,newAccount);return true}catch(e){error.value=messageFor(e);diagnostic.value=diagnoseDriveError(e);reconnectRequired.value=true;throw e}finally{busy.value=false}}
 async function switchAccount(){
  if(!navigator.onLine){error.value='アカウント切替にはオンライン接続が必要です。';return false}
  if(switching.value)return false
  switching.value=true;error.value='';notice.value=''
  announceSwitchStage('authenticating','Googleアカウントを選択してください')
  const old={token:accessToken.value,expiresAt:expiresAt.value,account:account.value,saved:saved.value}
  let accountCommitted=false
  try{
    const response=await requestAccessToken({mode:'switch-account'})
    const next=await fetchAccount(response.token)
    const {useNotesStore}=await import('./notes')
    const notes=useNotesStore()
    if(old.account?.sub===next.sub){
      await finalizeToken(response.token,response.expiresAt,next)
      announceSwitchStage('loading-drive','Google Driveから付箋を取得しています')
      await withTimeout(notes.refresh(),20000,'Google Drive再接続').catch(()=>notes.loadCache())
      boardGeneration.value++
      notice.value='同じアカウントで再接続しました。'
      announceSwitchStage('complete','切替が完了しました')
      return true
    }
    announceSwitchStage('clearing','Googleアカウントを切り替えています')
    cancelAccountActivity()
    const {useAudioPlayerStore}=await import('./audioPlayer')
    useAudioPlayerStore().closePlayer()
    notes.resetForAccountSwitch()
    accessToken.value=null;expiresAt.value=0;account.value=null
    await finalizeToken(response.token,response.expiresAt,next)
    accountCommitted=true
    announceSwitchStage('loading-cache','保存済みデータを確認しています')
    const cacheLoaded=await withTimeout(notes.loadCache(),6000,'アカウント別キャッシュ読込').catch(()=>false)
    announceSwitchStage('loading-drive','Google Driveから付箋を取得しています')
    try{await withTimeout(notes.refresh(),25000,'Google Drive付箋取得')}catch(fetchError){
      if(!cacheLoaded)notes.status='Drive取得に失敗しました。右上の更新ボタンから再試行できます。'
      diagnostic.value=diagnoseDriveError(fetchError)
    }
    const {default:router}=await import('../router')
    await router.replace('/board')
    boardGeneration.value++
    notice.value='Googleアカウントを切り替えました。'
    announceSwitchStage('complete','切替が完了しました')
    return true
  }catch(e){
    const code=String((e as{code?:string})?.code??'')
    const cancelled=code==='popup_closed'||code==='access_denied'
    if(!accountCommitted){
      accessToken.value=old.token;expiresAt.value=old.expiresAt;account.value=old.account;saved.value=old.saved
      if(old.saved?.accountHash)setActiveStorageAccount(old.saved.accountHash)
    }
    notice.value=cancelled?'アカウント切替をキャンセルしました。':''
    error.value=cancelled?'':messageFor(e)
    if(!cancelled)diagnostic.value=diagnoseDriveError(e)
    announceSwitchStage('failed',cancelled?'':error.value)
    return false
  }finally{
    switching.value=false
    window.setTimeout(()=>announceSwitchStage('failed',''),0)
  }
 }
 async function ensureConnected(interactive=true){clearExpired();if(authenticated.value)return true;return await connect(interactive)}
 async function silentReconnect(){try{await connect(false);return true}catch{return false}}
 function invalidate(path=location.pathname){accessToken.value=null;expiresAt.value=0;account.value=null;sessionStorage.removeItem(SESSION);reconnectRequired.value=true;returnPath.value=path||'/board'}
 async function clearLocalSession(){const token=accessToken.value;cancelAccountActivity('この端末で接続を終了しました');accessToken.value=null;expiresAt.value=0;account.value=null;sessionStorage.removeItem(SESSION);reconnectRequired.value=false;if(token)await connectionTracker.disconnected(token).catch(()=>{})}
 async function disconnectGoogle(){const token=accessToken.value;await clearLocalSession();if(token)try{await revokeToken(token)}catch{}notice.value='Google連携を解除しました。'}
 async function logout(){await clearLocalSession()}
 function clearExpired(){if(accessToken.value&&expiresAt.value<=Date.now())invalidate()}
 return{accessToken,expiresAt,account,busy,switching,error,notice,saved,profile,boardGeneration,diagnostic,reconnectRequired,returnPath,authenticated,accountLabel,connect,switchAccount,ensureConnected,silentReconnect,invalidate,clearLocalSession,disconnectGoogle,logout,clearExpired}
})
