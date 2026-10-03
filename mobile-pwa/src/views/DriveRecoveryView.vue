<script setup lang="ts">
import { computed,onBeforeUnmount,onMounted,ref } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import { useNotesStore } from '../stores/notes'
import { loadCachedBoard } from '../services/storage'
import { t } from '../services/i18n'
import { hashAccount } from '../services/mediaCache'
import { AppError } from '../services/errors'
import type { DriveRecoveryCommitResult,DriveRecoveryProgress,OrphanRecoveryResult } from '../services/driveRecovery'

const router=useRouter(),auth=useAuthStore(),notes=useNotesStore()
const loading=ref(true),restoring=ref(false),confirmOpen=ref(false),error=ref(''),notice=ref(''),result=ref<OrphanRecoveryResult|null>(null),thumbs=ref<Record<string,string>>({})
const checked=ref(0),total=ref(0),restoreProgress=ref<DriveRecoveryProgress|null>(null),restoreResult=ref<DriveRecoveryCommitResult|null>(null),reconnectNeeded=ref(false)
const validCount=computed(()=>result.value?.candidates.filter(x=>x.valid).length??0),online=computed(()=>navigator.onLine)
const checkingLabel=computed(()=>total.value>0?t(`${checked.value}/${total.value} 確認中`,`Checking ${checked.value}/${total.value}`):t('確認中','Checking'))
const summaryLine=computed(()=>result.value?t(`manifest ${result.value.summary.manifestEntries}件 / 実JSON ${result.value.summary.notesJsonFiles}件 / 復旧対象 ${validCount.value}件`,`manifest ${result.value.summary.manifestEntries} / JSON ${result.value.summary.notesJsonFiles} / recoverable ${validCount.value}`):'')
const restoreLabel=computed(()=>validCount.value?t(`有効な${validCount.value}件を全件復旧`,`Restore ${validCount.value} valid items`):t('全件復旧','Restore all'))
const accountDisplayName=computed(()=>auth.profile?.name||auth.accountLabel||auth.saved?.name||t('このアカウント','This account'))
const confirmationTitle=computed(()=>t(`${accountDisplayName.value} のデータ復旧`,`${accountDisplayName.value} data recovery`))
const canRestore=computed(()=>Boolean(result.value&&validCount.value&&online.value&&auth.authenticated&&!restoring.value&&!loading.value&&!reconnectNeeded.value))
const statusText=computed(()=>restoreProgress.value?.message||notice.value)
const statusDetail=computed(()=>{
  if(restoreResult.value)return t(`manifest ${restoreResult.value.manifestEntries}件 / 実JSON ${restoreResult.value.notesJsonFiles}件 / 解決 ${restoreResult.value.resolvedNotes}件 / 孤立 ${restoreResult.value.orphanJson}件`,`manifest ${restoreResult.value.manifestEntries} / JSON ${restoreResult.value.notesJsonFiles} / resolved ${restoreResult.value.resolvedNotes} / orphan ${restoreResult.value.orphanJson}`)
  if(restoreProgress.value?.total)return `${restoreProgress.value.done??0}/${restoreProgress.value.total}`
  return ''
})
function formatBytes(bytes:number){if(!bytes)return '0 B';const units=['B','KB','MB','GB'];let v=bytes,i=0;while(v>=1024&&i<units.length-1){v/=1024;i++}return `${v.toFixed(i?1:0)} ${units[i]}`}
function mediaLabel(kind:string){return({video:'🎬 動画',audio:'♫ 音声',image:'▣ 画像',document:'文書',url:'URL',text:'テキスト',mixed:'複合メディア',other:'その他'} as Record<string,string>)[kind]||'その他'}
function authProblem(e:unknown){return e instanceof AppError&&(e.code==='TOKEN_EXPIRED'||e.code==='NOT_AUTHENTICATED'||e.status===401)||/認証|ログイン|401|NOT_AUTHENTICATED|TOKEN_EXPIRED/i.test(e instanceof Error?e.message:String(e))}
function restoreFailureMessage(e:unknown){const base=e instanceof Error?e.message:String(e);if(authProblem(e))return t('Google認証の有効期限が切れました。復旧は完了していません。再接続してからもう一度実行してください。','Google authorization expired. Recovery has not completed. Reconnect and run it again.');return base.includes('復旧')?base:`${base}\n${t('復旧は完了していません。Drive診断をコピーして状態を確認してください。','Recovery has not completed. Copy Drive diagnostics to check the state.')}`}
async function accountHash(){return auth.saved?.accountHash||await hashAccount(auth.account?.sub||auth.saved?.sub||auth.account?.email||auth.saved?.email||'anonymous')}
async function load(){loading.value=true;error.value='';notice.value='';reconnectNeeded.value=false;checked.value=0;total.value=0;try{const hash=await accountHash();const cached=await loadCachedBoard(hash).catch(()=>null);result.value=await notes.reader.listOrphanRecoveryCandidates(cached,(done,count)=>{checked.value=done;total.value=count});void loadThumbnails()}catch(e){error.value=e instanceof Error?e.message:String(e);reconnectNeeded.value=authProblem(e)}finally{loading.value=false}}
async function loadThumbnails(){const list=result.value?.candidates??[];for(const item of list){if(!item.thumbnail)continue;try{const url=await notes.reader.resolveOrphanThumbnail(item);if(url)thumbs.value={...thumbs.value,[item.fileId]:url}}catch{}}
}
function requestRestore(){if(!canRestore.value)return;confirmOpen.value=true;error.value='';notice.value='';restoreResult.value=null;restoreProgress.value=null}
function closeConfirm(){if(restoring.value)return;confirmOpen.value=false}
async function restoreAll(){if(!result.value||!validCount.value||restoring.value)return;confirmOpen.value=false;restoring.value=true;error.value='';notice.value='';reconnectNeeded.value=false;restoreResult.value=null;restoreProgress.value={phase:'preparing',message:t('復旧処理を開始しています。','Starting recovery.'),done:0,total:6};let committed:DriveRecoveryCommitResult|null=null;try{committed=await notes.reader.restoreAllValidOrphans(result.value,(progress)=>{restoreProgress.value=progress});restoreResult.value=committed;notice.value=t(`復旧完了：${committed.restored}件をmanifestへ登録しました。`,`Recovery complete: ${committed.restored} items were registered in the manifest.`);restoreProgress.value={phase:'refreshing',message:t('復旧済みデータを読み込んでいます。','Loading restored data.'),done:6,total:6};try{await load();await notes.refresh();restoreProgress.value={phase:'complete',message:notice.value,done:6,total:6,completed:true};setTimeout(()=>void router.replace('/board'),900)}catch(refreshError){reconnectNeeded.value=authProblem(refreshError);error.value=t('Drive復旧は完了しましたが、画面更新に失敗しました。再接続してから更新してください。','Drive recovery completed, but refreshing the screen failed. Reconnect and refresh.')}}catch(e){reconnectNeeded.value=authProblem(e);error.value=restoreFailureMessage(e);if(!committed)restoreResult.value=null}finally{restoring.value=false}}
async function reconnect(){if(auth.busy)return;error.value='';notice.value=t('Googleへ再接続しています。','Reconnecting to Google.');try{await auth.ensureConnected(true);reconnectNeeded.value=false;notice.value=t('再接続しました。状態を再確認してください。','Reconnected. Check the state again.');await load();if(restoreResult.value){await notes.refresh().catch(()=>{})}}catch(e){error.value=e instanceof Error?e.message:String(e);reconnectNeeded.value=true}}
function cancel(){if(confirmOpen.value){closeConfirm();return}void router.replace('/settings')}
onMounted(load)
onBeforeUnmount(()=>{for(const url of Object.values(thumbs.value))URL.revokeObjectURL(url)})
</script>
<template>
<main class="drive-recovery-page route-overlay-page"><header class="drive-recovery-header"><div class="drive-recovery-title"><h1>{{t('データ復旧','Data recovery')}}</h1><p v-if="loading">{{checkingLabel}}</p><p v-else-if="result">{{summaryLine}}</p></div><button class="secondary-button drive-recovery-header-cancel" @click="cancel">{{t('キャンセル','Cancel')}}</button></header>
<section v-if="loading" class="settings-card drive-recovery-checking"><strong>{{checkingLabel}}</strong><span v-if="total">{{t('Drive上の復旧候補を確認しています。','Checking recovery candidates on Drive.')}}</span></section>
<section v-if="statusText||restoreProgress||restoreResult" class="settings-card drive-recovery-progress" :class="{success:restoreProgress?.completed,error:Boolean(error)}"><strong>{{statusText}}</strong><small v-if="statusDetail">{{statusDetail}}</small><button v-if="reconnectNeeded" class="primary reconnect-button" :disabled="auth.busy" @click="reconnect">{{auth.busy?t('再接続中…','Reconnecting...'):t('再接続','Reconnect')}}</button></section>
<section v-if="error" class="settings-card error-box drive-recovery-error"><strong>{{error}}</strong><p>{{restoreResult?t('Drive側の復旧結果は上の状態を確認してください。','Check the status above for the Drive recovery result.'):t('まだ復旧完了として扱っていません。','This is not treated as completed yet.')}}</p><button v-if="reconnectNeeded" class="primary reconnect-button" :disabled="auth.busy" @click="reconnect">{{auth.busy?t('再接続中…','Reconnecting...'):t('Googleへ再接続','Reconnect Google')}}</button></section>
<section v-else-if="result" class="drive-recovery-list" aria-label="データ復旧候補一覧">
  <article v-for="item in result.candidates" :key="item.fileId" class="drive-recovery-card" :class="{invalid:!item.valid}">
    <div class="drive-recovery-thumb"><img v-if="thumbs[item.fileId]" :src="thumbs[item.fileId]" alt=""><span v-else>{{mediaLabel(item.mediaKind).split(' ')[0]}}</span></div>
    <div class="drive-recovery-body"><strong>{{item.title}}</strong><small>{{mediaLabel(item.mediaKind)}} · {{new Date(item.updatedAt||item.modifiedTime).toLocaleString()}}</small><small>{{item.totalSizeBytes>item.jsonSizeBytes?formatBytes(item.totalSizeBytes):`JSON ${formatBytes(item.jsonSizeBytes)}`}}</small><p v-if="!item.valid" class="error-small">{{t('復旧不可','Cannot restore')}}: {{item.invalidReason}}</p></div>
  </article>
</section>
<footer class="drive-recovery-footer"><p v-if="notice||restoreProgress">{{notice||restoreProgress?.message}}</p><button class="secondary-button" :disabled="restoring" @click="cancel">{{t('キャンセル','Cancel')}}</button><button class="primary" :disabled="!canRestore" @click="requestRestore">{{restoring?t('処理中…','Processing...'):restoreLabel}}</button></footer>

<section v-if="confirmOpen" class="data-recovery-confirm-overlay" role="dialog" aria-modal="true" aria-labelledby="data-recovery-confirm-title">
  <div class="data-recovery-confirm-card">
    <h2 id="data-recovery-confirm-title">{{confirmationTitle}}</h2>
    <strong>{{t('データを復旧しますか','Restore data?')}}</strong>
    <p>{{t(`有効な${validCount}件をmanifest.jsonへ復旧します。`,`Restore ${validCount} valid items to manifest.json.`)}}</p>
    <p>{{t('この処理は現在接続中のGoogleアカウントのDriveデータだけを対象にします。','This only affects Drive data for the currently connected Google account.')}}</p>
    <p>{{t('付箋JSON、メディア、プレビューは削除しません。複数rootも統合しません。','Note JSON, media and previews will not be deleted. Multiple roots will not be merged.')}}</p>
    <div class="data-recovery-confirm-actions">
      <button class="secondary-button" :disabled="restoring" @click="closeConfirm">{{t('キャンセル','Cancel')}}</button>
      <button class="primary" :disabled="restoring" @click="restoreAll">{{t('復旧する','Restore')}}</button>
    </div>
  </div>
</section>
</main>
</template>
