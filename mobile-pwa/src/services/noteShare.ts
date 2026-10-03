import type { CloudMediaReference, CloudNoteDocument } from '../models/cloud'
import type { DriveFile, DriveListResponse } from '../models/cloud'

const filesBase='https://www.googleapis.com/drive/v3/files'
const uploadBase='https://www.googleapis.com/upload/drive/v3/files'
const folderMime='application/vnd.google-apps.folder'

export interface ShareResult { url:string; name:string; fileId:string }
interface SharedDriveFile extends DriveFile { webViewLink?:string; webContentLink?:string }

function escapeQ(value:string){return value.replace(/\\/g,'\\\\').replace(/'/g,"\\'")}
function safeName(value:string){return (value||'MvSticky').replace(/[\\/:*?"<>|\u0000-\u001f]/g,'_').trim()||'MvSticky'}
function mediaName(media:CloudMediaReference){return safeName(media.RelativePath.split('/').pop()||'MvSticky media')}
function primaryMedia(note:CloudNoteDocument){return [...note.Media].filter(m=>!['Thumbnail','TagImage','Preview','Subtitle'].includes(m.Category)).sort((a,b)=>(a.Order??999)-(b.Order??999))[0]}

export class NoteShareService{
  constructor(private readonly token:()=>string|null,private readonly loadMedia:(path:string)=>Promise<{blob:Blob;contentType:string}>|Promise<any>){}
  private async request(url:string,init:RequestInit={}){
    const token=this.token();if(!token)throw new Error('Google Driveへ接続してください。')
    const headers=new Headers(init.headers);headers.set('Authorization',`Bearer ${token}`)
    const response=await fetch(url,{...init,headers,cache:'no-store'})
    if(!response.ok)throw new Error(`共有ファイルの作成に失敗しました (${response.status})`)
    return response
  }
  private async list(name:string,parentId?:string){
    const conditions=[`name = '${escapeQ(name)}'`,'trashed = false'];if(parentId)conditions.push(`'${escapeQ(parentId)}' in parents`)
    const q=new URLSearchParams({spaces:'drive',q:conditions.join(' and '),fields:'files(id,name,mimeType,modifiedTime,webViewLink,webContentLink,parents)',pageSize:'100'})
    return (((await (await this.request(`${filesBase}?${q}`)).json()) as DriveListResponse).files??[])
  }
  private async ensureFolder(){
    const existing=(await this.list('MvSticky Shared')).find(x=>x.mimeType===folderMime);if(existing)return existing
    return await (await this.request(`${filesBase}?fields=id,name,mimeType,webViewLink`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({name:'MvSticky Shared',mimeType:folderMime})})).json() as SharedDriveFile
  }
  private async upload(name:string,parentId:string,blob:Blob,mimeType:string){
    const metadata={name,parents:[parentId]},boundary=`mvsticky-${crypto.randomUUID()}`
    const head=`--${boundary}\r\nContent-Type: application/json; charset=UTF-8\r\n\r\n${JSON.stringify(metadata)}\r\n--${boundary}\r\nContent-Type: ${mimeType||'application/octet-stream'}\r\n\r\n`
    const body=new Blob([head,blob,`\r\n--${boundary}--`],{type:`multipart/related; boundary=${boundary}`})
    return await (await this.request(`${uploadBase}?uploadType=multipart&fields=id,name,mimeType,webViewLink,webContentLink`,{method:'POST',headers:{'Content-Type':`multipart/related; boundary=${boundary}`},body})).json() as SharedDriveFile
  }
  private async makePublic(fileId:string){
    await this.request(`${filesBase}/${encodeURIComponent(fileId)}/permissions?supportsAllDrives=true`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({type:'anyone',role:'reader',allowFileDiscovery:false})})
  }
  async create(note:CloudNoteDocument):Promise<ShareResult>{
    const folder=await this.ensureFolder(),media=primaryMedia(note);let blob:Blob,name:string,mime:string
    if(media){const result=await this.loadMedia(media.RelativePath);blob=result.blob;mime=media.MimeType||result.contentType||blob.type||'application/octet-stream';name=mediaName(media)}
    else{name=`${safeName(note.Title||'MvSticky note')}.txt`;mime='text/plain;charset=utf-8';blob=new Blob([`${note.Title||''}\n\n${note.Text||''}`],{type:mime})}
    const revision=safeName((note.UpdatedAt||note.CreatedAt||'revision').replace(/[:.]/g,'-')),stableName=`${safeName(note.NoteId)}_${revision}_${name}`,existing=(await this.list(stableName,folder.id))[0]
    if(existing){await this.makePublic(existing.id);const url=(existing as SharedDriveFile).webViewLink||`https://drive.google.com/file/d/${encodeURIComponent(existing.id)}/view?usp=sharing`;return{url,name:stableName,fileId:existing.id}}
    const uploaded=await this.upload(stableName,folder.id,blob,mime);await this.makePublic(uploaded.id)
    const url=uploaded.webViewLink||`https://drive.google.com/file/d/${encodeURIComponent(uploaded.id)}/view?usp=sharing`
    return{url,name:stableName,fileId:uploaded.id}
  }
}

type ContactNavigator=Navigator&{contacts?:{select:(properties:string[],options:{multiple:boolean})=>Promise<Array<{email?:string[]}>>}}
export async function emailShareLink(result:ShareResult,title:string){
  let recipient='';const nav=navigator as ContactNavigator
  if(nav.contacts?.select){try{const selected=await nav.contacts.select(['email'],{multiple:false});recipient=selected[0]?.email?.[0]||''}catch{/* user cancelled or unsupported */}}
  const subject=encodeURIComponent(`MvSticky: ${title||result.name}`),body=encodeURIComponent(`${title||result.name}\n\n${result.url}`)
  location.href=`mailto:${encodeURIComponent(recipient)}?subject=${subject}&body=${body}`
}
