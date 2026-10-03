import { getValue, putValue } from './storage'

export const WIFI_ONLY_LARGE_MEDIA_KEY='wifiOnlyLargeMediaBytes'
export const LARGE_MEDIA_THRESHOLD_BYTES=10*1024*1024

export interface MediaLoadOptions{userInitiated?:boolean;allowCellularLargeDownload?:boolean;onDownloadStart?:()=>void}

export async function loadWifiOnlyLargeMedia(){return (await getValue<boolean>('settings',WIFI_ONLY_LARGE_MEDIA_KEY))??true}
export async function saveWifiOnlyLargeMedia(value:boolean){await putValue('settings',WIFI_ONLY_LARGE_MEDIA_KEY,Boolean(value))}
export function isWifiLikeConnection(){
  const nav=navigator as Navigator&{connection?:{type?:string;effectiveType?:string;saveData?:boolean}}
  const c=nav.connection
  if(!c)return true
  if(c.saveData)return false
  const type=String(c.type||'').toLowerCase()
  if(['wifi','ethernet','wimax'].includes(type))return true
  if(['cellular','bluetooth','none'].includes(type))return false
  const effective=String(c.effectiveType||'').toLowerCase()
  return !['slow-2g','2g','3g'].includes(effective)
}
export async function shouldBlockLargeMediaAutoDownload(sizeBytes:number,options:MediaLoadOptions={}){
  if(options.userInitiated||options.allowCellularLargeDownload)return false
  if(!sizeBytes||sizeBytes<LARGE_MEDIA_THRESHOLD_BYTES)return false
  if(!await loadWifiOnlyLargeMedia())return false
  return !isWifiLikeConnection()
}
