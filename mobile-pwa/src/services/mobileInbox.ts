import { useAuthStore } from '../stores/auth'
import { beginTransfer,finishTransfer,registerTransferAbort,transferCategory,updateTransfer } from './transferProgress'
const uploadBase='https://www.googleapis.com/upload/drive/v3/files'
export interface UploadProgress { loaded:number; total:number; percent:number }
export class MobileInboxUploader {
  constructor(private token:()=>string|null){}
  async resumable(file:File,parentId:string,onProgress:(p:UploadProgress)=>void,signal?:AbortSignal){
    const token=this.token();if(!token)throw new Error('Google Drive未接続です。')
    const metadata={name:file.name,parents:[parentId]}
    const init=await fetch(`${uploadBase}?uploadType=resumable&fields=id,name,size`,{method:'POST',headers:{Authorization:`Bearer ${token}`,'Content-Type':'application/json; charset=UTF-8','X-Upload-Content-Type':file.type||'application/octet-stream','X-Upload-Content-Length':String(file.size)},body:JSON.stringify(metadata),signal})
    if(!init.ok)throw new Error(`アップロード開始失敗 (${init.status})`)
    const location=init.headers.get('Location');if(!location)throw new Error('再開URLを取得できません。')
    const task=beginTransfer({direction:'upload',category:transferCategory(file.name,file.type),fileName:file.name,totalBytes:file.size}),controller=new AbortController();registerTransferAbort(task,controller);if(signal)signal.addEventListener('abort',()=>controller.abort(),{once:true});const chunkSize=5*1024*1024;let offset=0,last:any=null
    try{while(offset<file.size){const end=Math.min(file.size,offset+chunkSize),part=file.slice(offset,end);const r=await fetch(location,{method:'PUT',headers:{'Content-Length':String(part.size),'Content-Range':`bytes ${offset}-${end-1}/${file.size}`},body:part,signal:controller.signal});if(!(r.ok||r.status===308))throw new Error(`アップロード失敗 (${r.status})`);offset=end;onProgress({loaded:offset,total:file.size,percent:Math.round(offset/file.size*100)});updateTransfer(task,offset,file.size);if(r.ok)last=await r.json()}finishTransfer(task);return last}catch(error){finishTransfer(task,(error as DOMException)?.name==='AbortError'?'cancelled':'failed',error instanceof Error?error.message:String(error));throw error}
  }
}
export function createMobileInboxUploader(){const auth=useAuthStore();return new MobileInboxUploader(()=>auth.accessToken)}
