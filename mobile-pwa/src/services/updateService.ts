import { APP_VERSION } from '../version'
import { saveSessionState } from './storage'
export type UpdatePhase='idle'|'checking'|'downloading'|'applying'|'current'|'complete'|'failed'
export interface RemoteVersion{version:string;buildId:string;builtAt:string;schemaVersion:number}
const RELOAD_KEY='mvsticky.sw.reload.v1'
export async function fetchRemoteVersion():Promise<RemoteVersion>{
 const r=await fetch(`/version.json?t=${Date.now()}`,{cache:'no-store',headers:{'cache-control':'no-cache'}})
 if(!r.ok)throw new Error(`version.json HTTP ${r.status}`)
 return await r.json() as RemoteVersion
}
export function compareVersion(a:string,b:string){const aa=a.split('.').map(Number),bb=b.split('.').map(Number);for(let i=0;i<Math.max(aa.length,bb.length);i++){const d=(aa[i]||0)-(bb[i]||0);if(d)return d}return 0}
export async function applyPwaUpdate(registration:ServiceWorkerRegistration,remote:RemoteVersion,onPhase:(p:UpdatePhase,m:string)=>void){
 onPhase('downloading',`新しいバージョン v${remote.version} を取得しています`)
 await registration.update()
 const waiting=registration.waiting??await new Promise<ServiceWorker|null>(resolve=>{const timeout=setTimeout(()=>resolve(registration.waiting),8000);const installing=registration.installing;if(!installing){clearTimeout(timeout);resolve(registration.waiting);return}installing.addEventListener('statechange',()=>{if(installing.state==='installed'){clearTimeout(timeout);resolve(registration.waiting??installing)}})})
 if(!waiting){onPhase('current',`現在のv${APP_VERSION}が最新版です`);return false}
 onPhase('applying','更新を適用しています')
 await saveSessionState({mode:'board'})
 sessionStorage.setItem(RELOAD_KEY,remote.version)
 await new Promise<void>(resolve=>{let done=false;const finish=()=>{if(done)return;done=true;resolve()};navigator.serviceWorker.addEventListener('controllerchange',finish,{once:true});waiting.postMessage({type:'SKIP_WAITING'});setTimeout(finish,8000)})
 if(sessionStorage.getItem(RELOAD_KEY)===remote.version){sessionStorage.removeItem(RELOAD_KEY);location.reload()}
 return true
}
export async function checkAndApplyUpdate(onPhase:(p:UpdatePhase,m:string)=>void){
 onPhase('checking','更新を確認しています')
 try{const remote=await fetchRemoteVersion();if(compareVersion(remote.version,APP_VERSION)<=0){onPhase('current',`現在のv${APP_VERSION}が最新版です`);return false}const registration=await navigator.serviceWorker.getRegistration();if(!registration)throw new Error('Service Workerが登録されていません');return await applyPwaUpdate(registration,remote,onPhase)}catch(e){console.error('[MvSticky update]',e);onPhase('failed','更新に失敗しました。通信状態を確認して再試行してください');return false}
}
