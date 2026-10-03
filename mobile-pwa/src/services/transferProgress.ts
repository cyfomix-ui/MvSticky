import { computed, reactive, ref } from 'vue'

export type TransferDirection='upload'|'download'
export type TransferCategory='json'|'manifest'|'thumbnail'|'image'|'audio'|'video'|'other'
export type TransferState='waiting'|'transferring'|'completed'|'failed'|'cancelled'|'cached'
export type TransferSource='drive'|'cache'
export interface TransferProgress{
 id:string;direction:TransferDirection;category:TransferCategory;fileName:string;noteId:string;loadedBytes:number;totalBytes:number;percent:number|null;bytesPerSecond:number;smoothedBytesPerSecond:number;estimatedRemainingSeconds:number|null;startedAt:number;updatedAt:number;state:TransferState;source:TransferSource;error?:string
}
export interface TransferHistoryBucket{key:string;labelJa:string;labelEn:string;downloadBytes:number;uploadBytes:number;downloadMs:number;uploadMs:number;samples:number;updatedAt:number}
const tasks=reactive(new Map<string,TransferProgress>())
export const historyRecordingEnabled=ref(typeof localStorage==='undefined'||localStorage.getItem('mvsticky.transfer.history.enabled')!=='0')
const history=reactive<TransferHistoryBucket[]>(loadHistory())
const completeTimers=new Map<string,number>()
const aborters=new Map<string,AbortController>()
function finite(n:number){return Number.isFinite(n)&&n>0?n:0}
function bucketAt(d=new Date()){
 const h=d.getHours();if(h<4)return['late-night','深夜','Late night'];if(h<7)return['early-morning','早朝','Early morning'];if(h<12)return['morning','午前中','Morning'];if(h<17)return['afternoon','午後','Afternoon'];if(h<20)return['evening','夕刻','Evening'];return['night','夜間','Night']
}
function loadHistory():TransferHistoryBucket[]{if(typeof localStorage==='undefined')return[];try{const raw=JSON.parse(localStorage.getItem('mvsticky.transfer.history.v1')||'[]');if(Array.isArray(raw))return raw}catch{}return[]}
function saveHistory(){if(typeof localStorage!=='undefined')localStorage.setItem('mvsticky.transfer.history.v1',JSON.stringify(history.slice(-36)))}
function recordHistory(t:TransferProgress){if(!historyRecordingEnabled.value||t.source!=='drive'||t.loadedBytes<=0)return;const elapsed=Math.max(1,t.updatedAt-t.startedAt);const [key,labelJa,labelEn]=bucketAt(new Date(t.updatedAt));let row=history.find(x=>x.key===key);if(!row){row={key,labelJa,labelEn,downloadBytes:0,uploadBytes:0,downloadMs:0,uploadMs:0,samples:0,updatedAt:0};history.push(row)}if(t.direction==='download'){row.downloadBytes+=t.loadedBytes;row.downloadMs+=elapsed}else{row.uploadBytes+=t.loadedBytes;row.uploadMs+=elapsed}row.samples++;row.updatedAt=t.updatedAt;saveHistory()}
export function transferCategory(fileName='',mime=''):TransferCategory{const n=fileName.toLowerCase(),m=mime.toLowerCase();if(n==='manifest.json')return'manifest';if(n.endsWith('.json'))return'json';if(n.includes('preview')||n.includes('thumbnail'))return'thumbnail';if(m.startsWith('image/')||/\.(png|jpe?g|webp|gif|heic)$/i.test(n))return'image';if(m.startsWith('audio/')||/\.(mp3|m4a|aac|wav|flac|ogg|opus)$/i.test(n))return'audio';if(m.startsWith('video/')||/\.(mp4|m4v|mov|webm|3gp|mkv)$/i.test(n))return'video';return'other'}
export function beginTransfer(input:Partial<TransferProgress>&Pick<TransferProgress,'direction'|'category'>){const now=Date.now(),id=input.id||crypto.randomUUID();const t:TransferProgress={id,direction:input.direction,category:input.category,fileName:input.fileName||'',noteId:input.noteId||'',loadedBytes:0,totalBytes:finite(input.totalBytes||0),percent:null,bytesPerSecond:0,smoothedBytesPerSecond:0,estimatedRemainingSeconds:null,startedAt:now,updatedAt:now,state:input.state||'waiting',source:input.source||'drive'};tasks.set(id,t);return id}
export function registerTransferAbort(id:string,controller:AbortController){aborters.set(id,controller)}
export function updateTransfer(id:string,loaded:number,total?:number){const t=tasks.get(id);if(!t)return;const now=Date.now(),dt=Math.max(1,(now-t.updatedAt)/1000),delta=Math.max(0,loaded-t.loadedBytes),instant=finite(delta/dt),alpha=1-Math.exp(-dt/3);t.bytesPerSecond=instant;t.smoothedBytesPerSecond=t.smoothedBytesPerSecond?finite(t.smoothedBytesPerSecond+(instant-t.smoothedBytesPerSecond)*alpha):instant;t.loadedBytes=Math.max(0,loaded);if(total!==undefined&&total>0)t.totalBytes=total;t.percent=t.totalBytes>0?Math.min(100,Math.max(0,t.loadedBytes*100/t.totalBytes)):null;t.estimatedRemainingSeconds=t.totalBytes>t.loadedBytes&&t.smoothedBytesPerSecond>1?Math.max(0,(t.totalBytes-t.loadedBytes)/t.smoothedBytesPerSecond):null;t.updatedAt=now;t.state='transferring'}
export function finishTransfer(id:string,state:TransferState='completed',error=''){const t=tasks.get(id);if(!t)return;aborters.delete(id);t.updatedAt=Date.now();t.state=state;t.error=error;if(state==='completed'&&t.totalBytes>0){t.loadedBytes=Math.max(t.loadedBytes,t.totalBytes);t.percent=100}if(state!=='completed'){t.bytesPerSecond=0;t.smoothedBytesPerSecond=0;t.estimatedRemainingSeconds=null}if(state==='completed')recordHistory(t);clearTimeout(completeTimers.get(id));completeTimers.set(id,window.setTimeout(()=>{tasks.delete(id);completeTimers.delete(id)},state==='failed'?6000:1800))}
export function markCached(input:{category:TransferCategory;fileName?:string;noteId?:string}){const id=beginTransfer({direction:'download',category:input.category,fileName:input.fileName,noteId:input.noteId,source:'cache',state:'cached'});finishTransfer(id,'cached');return id}
export function cancelAllTransfers(reason=''){for(const [id,t] of tasks)if(t.state==='waiting'||t.state==='transferring'){aborters.get(id)?.abort();finishTransfer(id,'cancelled',reason)}}
export function setHistoryRecording(enabled:boolean){historyRecordingEnabled.value=enabled;if(typeof localStorage!=='undefined')localStorage.setItem('mvsticky.transfer.history.enabled',enabled?'1':'0')}
export function clearTransferHistory(){history.splice(0,history.length);saveHistory()}
export function resetTransferProgressForTests(){for(const timer of completeTimers.values())clearTimeout(timer);completeTimers.clear();aborters.clear();tasks.clear();history.splice(0,history.length)}
const active=computed(()=>[...tasks.values()].filter(x=>x.state==='waiting'||x.state==='transferring'))
const recent=computed(()=>[...tasks.values()].sort((a,b)=>b.updatedAt-a.updatedAt))
const totals=computed(()=>{const result={upload:0,download:0,uploadCount:0,downloadCount:0};for(const t of active.value){if(t.source!=='drive')continue;if(t.direction==='upload'){result.upload+=finite(t.smoothedBytesPerSecond);result.uploadCount++}else{result.download+=finite(t.smoothedBytesPerSecond);result.downloadCount++}}return result})
export const transferProgressStore={tasks,active,recent,totals,history}
export function formatTransferSpeed(v:number){v=finite(v);if(v>=1024**3)return`${(v/1024**3).toFixed(2)} GB/s`;if(v>=1024**2)return`${(v/1024**2).toFixed(2)} MB/s`;if(v>=1024)return`${(v/1024).toFixed(1)} KB/s`;return`${Math.round(v)} B/s`}
export function formatTransferBytes(v:number){v=finite(v);if(v>=1024**3)return`${(v/1024**3).toFixed(2)} GB`;if(v>=1024**2)return`${(v/1024**2).toFixed(1)} MB`;if(v>=1024)return`${(v/1024).toFixed(1)} KB`;return`${Math.round(v)} B`}
