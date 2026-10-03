import { APP_VERSION } from '../version'
import { getCanonicalDriveRoot } from './canonicalRoot'

const filesBase='https://www.googleapis.com/drive/v3/files'
const uploadBase='https://www.googleapis.com/upload/drive/v3/files'
const folderMime='application/vnd.google-apps.folder'
const DEVICE_KEY='mvsticky.device.id'
const SESSION_KEY='mvsticky.connection.session'
const CONNECTED_KEY='mvsticky.connection.connectedAt'
const FILE_KEY='mvsticky.connection.fileId'
const RECORD_KEY='mvsticky.connection.record'

interface ConnectionRecord {
  SchemaVersion:number
  DeviceId:string
  DeviceName:string
  Platform:string
  Client:string
  ClientVersion:string
  ConnectedAtUtc:string
  LastSeenAtUtc:string
  DisconnectedAtUtc:string|null
}
function id(key:string){
  const storage=key===SESSION_KEY?sessionStorage:localStorage
  let value=storage.getItem(key)
  if(!value){value=crypto.randomUUID();storage.setItem(key,value)}
  return value
}
function escapeQ(value:string){return value.replace(/\\/g,'\\\\').replace(/'/g,"\\'")}
export function getDeviceDisplayName(){
  const ua=navigator.userAgent
  const platform=/Android/i.test(ua)?'Android':/iPhone|iPad|iPod/i.test(ua)?'iPhone / iPad':/Windows/i.test(ua)?'Windows':/Macintosh/i.test(ua)?'macOS':'Web device'
  const browser=/Edg\//.test(ua)?'Edge':/Chrome\//.test(ua)?'Chrome':/Safari\//.test(ua)?'Safari':'Browser'
  return `${platform} ${browser}`
}
async function request(token:string,url:string,init:RequestInit={}){
  const headers=new Headers(init.headers)
  headers.set('Authorization',`Bearer ${token}`)
  const response=await fetch(url,{...init,headers,cache:'no-store'})
  if(!response.ok)throw new Error(`CONNECTION_LOG_HTTP_${response.status}`)
  return response
}
async function list(token:string,parent:string,name:string){
  const query=new URLSearchParams({spaces:'appDataFolder',q:`name = '${escapeQ(name)}' and '${escapeQ(parent)}' in parents and trashed = false`,fields:'files(id,name,mimeType)',pageSize:'10'})
  return ((await (await request(token,`${filesBase}?${query}`)).json()) as {files:{id:string;name:string;mimeType?:string}[]}).files??[]
}
async function ensure(token:string,name:string,parent:string,mimeType?:string){
  const found=(await list(token,parent,name)).find(x=>!mimeType||x.mimeType===mimeType)
  if(found)return found.id
  const body:{name:string;parents:string[];mimeType?:string}={name,parents:[parent]}
  if(mimeType)body.mimeType=mimeType
  return String((await (await request(token,`${filesBase}?fields=id`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)})).json() as {id:string}).id)
}
function buildRecord(disconnected:boolean):ConnectionRecord{
  const deviceId=id(DEVICE_KEY),connectedAt=sessionStorage.getItem(CONNECTED_KEY)||new Date().toISOString()
  sessionStorage.setItem(CONNECTED_KEY,connectedAt)
  const now=new Date().toISOString(),nav=navigator as Navigator & {userAgentData?:{platform?:string}}
  return {SchemaVersion:1,DeviceId:deviceId.slice(0,12),DeviceName:getDeviceDisplayName(),Platform:nav.userAgentData?.platform||navigator.platform||'Web',Client:'Mobile PWA',ClientVersion:APP_VERSION,ConnectedAtUtc:connectedAt,LastSeenAtUtc:now,DisconnectedAtUtc:disconnected?now:null}
}
async function write(token:string,disconnected:boolean){
  if(!token||!navigator.onLine)return
  const deviceId=id(DEVICE_KEY),sessionId=id(SESSION_KEY)
  const root=getCanonicalDriveRoot().rootId||await ensure(token,'MvSticky','appDataFolder',folderMime)
  const folder=await ensure(token,'connections',root,folderMime)
  const file=await ensure(token,`${deviceId}_${sessionId}.json`,folder)
  const body=buildRecord(disconnected)
  await request(token,`${uploadBase}/${encodeURIComponent(file)}?uploadType=media`,{method:'PATCH',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)})
  sessionStorage.setItem(FILE_KEY,file)
  sessionStorage.setItem(RECORD_KEY,JSON.stringify(body))
}
async function disconnect(token:string,keepalive=false){
  if(!token||!navigator.onLine)return
  const file=sessionStorage.getItem(FILE_KEY),saved=sessionStorage.getItem(RECORD_KEY)
  if(keepalive&&file&&saved){
    try{
      const body={...(JSON.parse(saved) as ConnectionRecord),LastSeenAtUtc:new Date().toISOString(),DisconnectedAtUtc:new Date().toISOString()}
      await fetch(`${uploadBase}/${encodeURIComponent(file)}?uploadType=media`,{method:'PATCH',headers:{Authorization:`Bearer ${token}`,'Content-Type':'application/json'},body:JSON.stringify(body),keepalive:true})
      return
    }catch{}
  }
  await write(token,true)
}
export const connectionTracker={
  connected:(token:string)=>write(token,false),
  heartbeat:(token:string)=>write(token,false),
  disconnected:(token:string,keepalive=false)=>disconnect(token,keepalive).catch(()=>{})
}
