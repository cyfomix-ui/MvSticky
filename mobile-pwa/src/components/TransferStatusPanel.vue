<script setup lang="ts">
import { computed } from 'vue'
import { clearTransferHistory,formatTransferBytes,formatTransferSpeed,historyRecordingEnabled,setHistoryRecording,transferProgressStore,type TransferProgress } from '../services/transferProgress'
import { t } from '../services/i18n'
const props=withDefaults(defineProps<{compact?:boolean;showHistory?:boolean}>(),{compact:false,showHistory:false})
const current=computed(()=>transferProgressStore.recent.value[0])
const compactVisible=computed(()=>{const x=current.value;if(!x)return active.value.length>0;if(x.source==='cache'||x.state==='cached')return active.value.length>0;if(!['json','manifest'].includes(x.category))return true;return x.updatedAt-x.startedAt>=400||x.state==='failed'})
const totals=computed(()=>transferProgressStore.totals.value)
const active=computed(()=>transferProgressStore.active.value)
function toggleHistory(event:Event){setHistoryRecording((event.target as HTMLInputElement).checked)}
function categoryLabel(x:TransferProgress['category']){return({json:t('JSON','JSON'),manifest:t('manifest','manifest'),thumbnail:t('サムネイル','Thumbnail'),image:t('画像','Image'),audio:t('音声','Audio'),video:t('動画','Video'),other:t('その他','Other')} as Record<string,string>)[x]}
function stateText(x:TransferProgress){if(x.source==='cache'||x.state==='cached')return t('端末キャッシュから表示','Loaded from device cache');if(x.state==='failed')return t('転送失敗','Transfer failed');if(x.state==='cancelled')return t('転送中止','Transfer cancelled');if(x.state==='completed')return t('転送完了','Transfer completed');return x.direction==='upload'?t('Driveへ送信中','Uploading to Drive'):t('Driveから取得中','Downloading from Drive')}
function eta(x:TransferProgress){const value=x.estimatedRemainingSeconds;if(value==null||!Number.isFinite(value)||value<1||value>86400)return'';return t(`残り約${Math.ceil(value)}秒`,`About ${Math.ceil(value)} sec remaining`)}
function historySpeed(bytes:number,ms:number){return ms>0?formatTransferSpeed(bytes/(ms/1000)):'—'}
function retry(){window.dispatchEvent(new CustomEvent('mvsticky-transfer-retry'))}
</script>
<template>
<section v-if="props.compact ? compactVisible : true" class="transfer-status-panel" :class="{compact:props.compact,'settings-card':!props.compact}">
 <header><strong>{{t('Drive転送速度','Drive transfer speed')}}</strong><span v-if="active.length">{{active.length}}{{t('件',' active')}}</span></header>
 <div class="transfer-summary">
  <span>Drive ↓ <b>{{totals.downloadCount?formatTransferSpeed(totals.download):'—'}}</b><small v-if="totals.downloadCount">{{totals.downloadCount}}{{t('件','')}}</small></span>
  <span>Drive ↑ <b>{{totals.uploadCount?formatTransferSpeed(totals.upload):'—'}}</b><small v-if="totals.uploadCount">{{totals.uploadCount}}{{t('件','')}}</small></span>
 </div>
 <article v-if="current" class="transfer-current" :class="[`state-${current.state}`,`source-${current.source}`]">
  <div class="transfer-current-title"><strong>{{stateText(current)}}</strong><span>{{categoryLabel(current.category)}}</span></div>
  <p v-if="current.fileName" class="transfer-file" :title="current.fileName">{{current.fileName}}</p>
  <progress v-if="current.totalBytes>0" max="100" :value="current.percent??0"/>
  <div class="transfer-metrics">
   <span v-if="current.totalBytes>0">{{Math.round(current.percent??0)}}%</span>
   <span>{{formatTransferBytes(current.loadedBytes)}}<template v-if="current.totalBytes>0"> / {{formatTransferBytes(current.totalBytes)}}</template><template v-else> · {{t('サイズ確認中','Checking size')}}</template></span>
   <span v-if="current.source==='drive'&&current.smoothedBytesPerSecond>0">{{formatTransferSpeed(current.smoothedBytesPerSecond)}}</span>
   <span v-if="eta(current)">{{eta(current)}}</span>
  </div>
  <p v-if="current.error" class="transfer-error">{{current.error}}</p><button v-if="current.state==='failed'" type="button" class="transfer-retry" @click="retry">{{t('再試行','Retry')}}</button>
 </article>
 <div v-else class="transfer-idle">{{t('現在Drive転送はありません','No Drive transfer is active')}}</div>
 <div v-if="props.showHistory" class="transfer-history">
  <div class="transfer-history-head"><h3>{{t('時間帯別の実測速度','Measured speed by time period')}}</h3><label><input type="checkbox" :checked="historyRecordingEnabled" @change="toggleHistory">{{t('実測を記録','Record measurements')}}</label><button type="button" @click="clearTransferHistory">{{t('履歴を消去','Clear history')}}</button></div>
  <div v-for="row in transferProgressStore.history" :key="row.key" class="transfer-history-row">
   <strong>{{t(row.labelJa,row.labelEn)}}</strong><span>↓ {{historySpeed(row.downloadBytes,row.downloadMs)}}</span><span>↑ {{historySpeed(row.uploadBytes,row.uploadMs)}}</span><small>{{row.samples}}{{t('回',' samples')}}</small>
  </div>
  <p v-if="!transferProgressStore.history.length">{{t('実測データはまだありません。実際のDrive送受信時に自動記録されます。','No measurements yet. Real Drive transfers are recorded automatically.')}}</p>
 </div>
</section>
</template>
