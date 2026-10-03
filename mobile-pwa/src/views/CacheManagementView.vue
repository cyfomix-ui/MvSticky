<script setup lang="ts">
import { computed,onMounted,ref } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import { getValue } from '../services/storage'
import { LEGACY_AUDIO_CACHE_LIMIT_KEY,MEDIA_CACHE_LIMIT_KEY,hashAccount,mediaCacheService,type MediaCacheKind,type MediaCacheRecord } from '../services/mediaCache'
import { t } from '../services/i18n'

const router=useRouter(),auth=useAuthStore()
const rows=ref<MediaCacheRecord[]>([]),keepIds=ref(new Set<string>()),limitBytes=ref(1024*1024*1024),storageUsageBytes=ref(0),storageQuotaBytes=ref(0),loading=ref(true),deleting=ref(false),notice=ref(''),confirmOpen=ref(false)
const cachedRows=computed(()=>rows.value.filter(row=>row.offlineAvailable&&row.size>0&&['cached','stale'].includes(row.cacheState)).sort((a,b)=>a.mediaKind.localeCompare(b.mediaKind)||a.fileName.localeCompare(b.fileName,'ja')))
const currentBytes=computed(()=>cachedRows.value.reduce((total,row)=>total+row.size,0))
const thumbnailBytes=computed(()=>cachedRows.value.filter(row=>row.storageClass==='thumbnail-cache').reduce((total,row)=>total+row.size,0))
const keptRows=computed(()=>cachedRows.value.filter(row=>keepIds.value.has(row.cacheId)))
const keptBytes=computed(()=>keptRows.value.reduce((total,row)=>total+row.size,0))
const deleteRows=computed(()=>cachedRows.value.filter(row=>!keepIds.value.has(row.cacheId)))
const deleteBytes=computed(()=>deleteRows.value.reduce((total,row)=>total+row.size,0))
const currentFreePercent=computed(()=>storageQuotaBytes.value>0?Math.max(0,(storageQuotaBytes.value-storageUsageBytes.value)*100/storageQuotaBytes.value):0)
const projectedFreePercent=computed(()=>storageQuotaBytes.value>0?Math.max(0,(storageQuotaBytes.value-Math.max(0,storageUsageBytes.value-deleteBytes.value))*100/storageQuotaBytes.value):0)
const increasedPercent=computed(()=>Math.max(0,projectedFreePercent.value-currentFreePercent.value))
function formatBytes(value:number){if(value>=1024**3)return `${(value/1024**3).toFixed(2)} GB`;if(value>=1024**2)return `${(value/1024**2).toFixed(1)} MB`;if(value>=1024)return `${(value/1024).toFixed(1)} KB`;return `${value} B`}
function kindIcon(kind:MediaCacheKind){return({audio:'♫',video:'▶',image:'▣',thumbnail:'▤',subtitle:'SRT',other:'◆'} as Record<MediaCacheKind,string>)[kind]}
function kindLabel(kind:MediaCacheKind){return({audio:t('音声','Audio'),video:t('動画','Video'),image:t('画像','Image'),thumbnail:t('サムネイル','Thumbnail'),subtitle:t('字幕','Subtitle'),other:t('その他','Other')} as Record<MediaCacheKind,string>)[kind]}
function checked(id:string){return keepIds.value.has(id)}
function toggle(id:string,value:boolean){const next=new Set(keepIds.value);if(value)next.add(id);else next.delete(id);keepIds.value=next}
function toggleFromEvent(id:string,event:Event){toggle(id,(event.target as HTMLInputElement).checked)}
async function load(){
  loading.value=true;notice.value=''
  try{
    const accountHash=auth.saved?.accountHash||await hashAccount(auth.account?.sub||auth.saved?.sub||auth.saved?.email||'anonymous')
    rows.value=await mediaCacheService.list(accountHash)
    keepIds.value=new Set(cachedRows.value.map(row=>row.cacheId))
    limitBytes.value=(await getValue<number>('settings',MEDIA_CACHE_LIMIT_KEY))??(await getValue<number>('settings',LEGACY_AUDIO_CACHE_LIMIT_KEY))??1024*1024*1024
    const estimate=await navigator.storage?.estimate?.().catch(()=>undefined)
    storageUsageBytes.value=estimate?.usage??0
    storageQuotaBytes.value=estimate?.quota??0
  }catch(error){notice.value=error instanceof Error?error.message:t('端末データ一覧を読み込めませんでした。','Could not load the device data list.')}
  finally{loading.value=false}
}
function requestOk(){if(!deleteRows.value.length){void router.push('/settings');return}confirmOpen.value=true}
async function executeDelete(){
  if(deleting.value)return
  deleting.value=true;notice.value=''
  const failed:string[]=[]
  for(const row of [...deleteRows.value]){try{await mediaCacheService.remove(row)}catch{failed.push(row.fileName)}}
  confirmOpen.value=false;deleting.value=false;await load()
  notice.value=failed.length?t(`${failed.length}件の削除に失敗しました。`,`Failed to delete ${failed.length} item(s).`):t('選択した端末保存済みメディア／サムネイルキャッシュを削除しました。Google Drive上の元ファイルは削除していません。','Selected device-saved media / thumbnail cache items were deleted. Original files on Google Drive were not deleted.')
}
function cancel(){void router.push('/settings')}
onMounted(load)
</script>

<template>
<main class="cache-manager-page">
  <header class="cache-manager-header"><button class="cache-manager-back" :disabled="deleting" @click="cancel" :aria-label="t('戻る','Back')">←</button><div><h1>{{t('端末データ管理','Device data management')}}</h1><strong>{{t('端末保存データ合計','Total device data')}} {{formatBytes(currentBytes)}}<template v-if="storageQuotaBytes>0"> · {{t('ブラウザ空き','Browser free')}} {{currentFreePercent.toFixed(1)}}%</template></strong><span>{{t('サムネイルキャッシュ','Thumbnail cache')}} {{formatBytes(thumbnailBytes)}} / {{formatBytes(limitBytes)}}</span><span>{{t('保持ファイル数','Files kept')}} {{keptRows.length}} / {{cachedRows.length}} · {{t('削除予定','To delete')}} {{deleteRows.length}}</span><small v-if="deleteRows.length">{{t('削除予定容量','Space to delete')}} {{formatBytes(deleteBytes)}}<template v-if="storageQuotaBytes>0"> · {{t('削除後のブラウザ空き','Browser free after deletion')}} {{projectedFreePercent.toFixed(1)}}%</template></small></div></header>
  <section class="cache-manager-list" aria-live="polite">
    <div class="cache-manager-grid cache-manager-grid-head"><span>{{t('項番','No.')}}</span><span>{{t('保持','Keep')}}</span><span>{{t('ファイル名','File name')}}</span></div>
    <p v-if="loading" class="cache-manager-empty">{{t('読み込み中…','Loading...')}}</p>
    <p v-else-if="!cachedRows.length" class="cache-manager-empty">{{t('端末保存済みメディア／サムネイルキャッシュはありません。','There is no device-saved media or thumbnail cache.')}}</p>
    <label v-for="(row,index) in cachedRows" :key="row.cacheId" class="cache-manager-grid cache-manager-row" :class="{remove:!checked(row.cacheId)}"><span>{{index+1}}</span><span><input type="checkbox" :checked="checked(row.cacheId)" :disabled="deleting" @change="toggleFromEvent(row.cacheId,$event)"></span><span :title="row.fileName"><strong><b class="cache-kind-badge">{{kindIcon(row.mediaKind)}}</b>{{row.fileName}}</strong><small>{{kindLabel(row.mediaKind)}} · {{row.storageClass==='device-media'?t('端末保存済み本データ','Device-saved media'):t('サムネイルキャッシュ','Thumbnail cache')}} · {{formatBytes(row.size)}} · {{row.storageBackend}}</small></span></label>
  </section>
  <p v-if="notice" class="cache-manager-notice" role="status">{{notice}}</p>
  <footer class="cache-manager-footer"><button class="primary" :disabled="loading||deleting" @click="requestOk">{{t('OK','OK')}}</button><button :disabled="deleting" @click="cancel">{{t('キャンセル','Cancel')}}</button></footer>
  <div v-if="confirmOpen" class="cache-confirm-overlay" role="presentation"><section class="cache-confirm-dialog" role="dialog" aria-modal="true" :aria-label="t('端末データ削除の確認','Confirm device data deletion')"><h2>{{t('端末データを削除','Delete device data')}}</h2><p>{{t(`${deleteRows.length}件の端末保存データを削除します。${storageQuotaBytes>0?` ブラウザ空き容量が約${increasedPercent.toFixed(1)}%増えます。`:''}`, `Delete ${deleteRows.length} device data item(s).${storageQuotaBytes>0?` Browser free capacity will increase by about ${increasedPercent.toFixed(1)}%.`:''}`)}}</p><p>{{t(`削除容量：${formatBytes(deleteBytes)}`,`Space to free: ${formatBytes(deleteBytes)}`)}}</p><p class="cache-confirm-warning">{{t('Google Drive上の音声・動画・画像・サムネイルは削除されません。','Audio, video, images and thumbnails on Google Drive will not be deleted.')}}</p><div><button class="primary" :disabled="deleting" @click="executeDelete">{{deleting?t('削除中…','Deleting...'):t('OK','OK')}}</button><button :disabled="deleting" @click="confirmOpen=false">{{t('キャンセル','Cancel')}}</button></div></section></div>
</main>
</template>
