export interface ShareTargetFile {
  name: string
  type: string
  lastModified: number
  blob: Blob
}

export interface ShareTargetPayload {
  id: string
  createdAt: string
  title: string
  text: string
  url: string
  files: ShareTargetFile[]
}

const DB_NAME='mvsticky-share-target-v1'
const STORE='inbox'

function openDb():Promise<IDBDatabase>{
  return new Promise((resolve,reject)=>{
    const request=indexedDB.open(DB_NAME,1)
    request.onupgradeneeded=()=>{const db=request.result;if(!db.objectStoreNames.contains(STORE))db.createObjectStore(STORE,{keyPath:'id'})}
    request.onsuccess=()=>resolve(request.result)
    request.onerror=()=>reject(request.error??new Error('共有データを開けませんでした。'))
  })
}

export async function listShareTargetPayloads():Promise<ShareTargetPayload[]>{
  const db=await openDb()
  const rows=await new Promise<ShareTargetPayload[]>((resolve,reject)=>{const tx=db.transaction(STORE,'readonly'),request=tx.objectStore(STORE).getAll();request.onsuccess=()=>resolve(request.result as ShareTargetPayload[]);request.onerror=()=>reject(request.error)})
  db.close()
  return rows.sort((a,b)=>Date.parse(a.createdAt)-Date.parse(b.createdAt))
}

export async function removeShareTargetPayload(id:string){
  const db=await openDb()
  await new Promise<void>((resolve,reject)=>{const tx=db.transaction(STORE,'readwrite');tx.objectStore(STORE).delete(id);tx.oncomplete=()=>resolve();tx.onerror=()=>reject(tx.error)})
  db.close()
}
