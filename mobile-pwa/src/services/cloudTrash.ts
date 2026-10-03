import type { CloudManifest, CloudNoteDocument, DriveFile, DriveListResponse } from '../models/cloud'
import { getCanonicalDriveRoot } from './canonicalRoot'

const filesBase='https://www.googleapis.com/drive/v3/files'
const uploadBase='https://www.googleapis.com/upload/drive/v3/files'
const folderMime='application/vnd.google-apps.folder'

export interface CloudTrashMetadata {
  SchemaVersion:number
  NoteId:string
  Title:string
  DeletedAtUtc:string
  PurgeAfterUtc:string
  Source:'PWA'|'Windows'
}

function escapeQ(value:string){return value.replace(/\\/g,'\\\\').replace(/'/g,"\\'")}

export class CloudTrashService {
  constructor(private readonly token:()=>string|null){}

  private async request(url:string,init:RequestInit={}){
    const token=this.token()
    if(!token)throw new Error('Google Driveへ接続してください。')
    const headers=new Headers(init.headers)
    headers.set('Authorization',`Bearer ${token}`)
    const response=await fetch(url,{...init,headers,cache:'no-store'})
    if(!response.ok){
      const text=await response.text().catch(()=>'')
      throw new Error(`Google Drive API ${response.status}${text?`: ${text.slice(0,220)}`:''}`)
    }
    return response
  }

  private async list(parentId:string,name?:string){
    const clauses=[`'${escapeQ(parentId)}' in parents`,'trashed = false']
    if(name)clauses.push(`name = '${escapeQ(name)}'`)
    const q=new URLSearchParams({spaces:'appDataFolder',q:clauses.join(' and '),fields:'files(id,name,mimeType,modifiedTime,size,parents)',pageSize:'1000'})
    return ((await (await this.request(`${filesBase}?${q}`)).json()) as DriveListResponse).files??[]
  }

  private async listRoot(name:string){
    const q=new URLSearchParams({spaces:'appDataFolder',q:`name = '${escapeQ(name)}' and 'appDataFolder' in parents and trashed = false`,fields:'files(id,name,mimeType,modifiedTime,size,parents)',pageSize:'100'})
    return ((await (await this.request(`${filesBase}?${q}`)).json()) as DriveListResponse).files??[]
  }

  private async createMetadata(name:string,parentId:string,mimeType?:string){
    const metadata:{name:string;parents:string[];mimeType?:string}={name,parents:[parentId]}
    if(mimeType)metadata.mimeType=mimeType
    return await (await this.request(`${filesBase}?fields=id,name,mimeType,modifiedTime,size,parents`,{method:'POST',headers:{'Content-Type':'application/json; charset=UTF-8'},body:JSON.stringify(metadata)})).json() as DriveFile
  }

  private async ensureFolder(name:string,parentId:string){
    return (await this.list(parentId,name)).find(x=>x.mimeType===folderMime)??await this.createMetadata(name,parentId,folderMime)
  }

  private async ensureFile(name:string,parentId:string){
    return (await this.list(parentId,name)).find(x=>x.mimeType!==folderMime)??await this.createMetadata(name,parentId)
  }

  private async putJson(name:string,parentId:string,value:unknown){
    const file=await this.ensureFile(name,parentId)
    await this.request(`${uploadBase}/${encodeURIComponent(file.id)}?uploadType=media&fields=id,name,size,modifiedTime`,{method:'PATCH',headers:{'Content-Type':'application/json'},body:new Blob([JSON.stringify(value,null,2)],{type:'application/json'})})
  }

  private async move(file:DriveFile|undefined,oldParent:string,newParent:string){
    if(!file)return
    const query=new URLSearchParams({addParents:newParent,removeParents:oldParent,fields:'id,name,parents'})
    await this.request(`${filesBase}/${encodeURIComponent(file.id)}?${query}`,{method:'PATCH',headers:{'Content-Type':'application/json; charset=UTF-8'},body:'{}'})
  }

  private async downloadJson<T>(fileId:string){
    return await (await this.request(`${filesBase}/${encodeURIComponent(fileId)}?alt=media`)).json() as T
  }

  private async permanentlyDelete(fileId:string){
    await this.request(`${filesBase}/${encodeURIComponent(fileId)}`,{method:'DELETE'})
  }

  async purgeExpired(){
    if(!navigator.onLine)return 0
    const remembered=getCanonicalDriveRoot().rootId;const roots=(await this.listRoot('MvSticky')).filter(x=>x.mimeType===folderMime).sort((a,b)=>a.id.localeCompare(b.id));const root=roots.find(x=>x.id===remembered)??roots[0]
    if(!root)return 0
    const trashRoot=(await this.list(root.id,'trash')).find(x=>x.mimeType===folderMime)
    if(!trashRoot)return 0
    const now=Date.now()
    let purged=0
    for(const folder of (await this.list(trashRoot.id)).filter(x=>x.mimeType===folderMime)){
      try{
        const metadataFile=(await this.list(folder.id,'_trash.json')).find(x=>x.mimeType!==folderMime)
        if(!metadataFile)continue
        const metadata=await this.downloadJson<CloudTrashMetadata>(metadataFile.id)
        if(Date.parse(metadata.PurgeAfterUtc)>now)continue
        await this.permanentlyDelete(folder.id)
        purged++
      }catch{/* One damaged trash entry must not prevent the remaining cleanup. */}
    }
    return purged
  }

  async moveNoteToTrash(note:CloudNoteDocument){
    if(!navigator.onLine)throw new Error('オフラインではゴミ箱へ移動できません。')
    const remembered=getCanonicalDriveRoot().rootId;const roots=(await this.listRoot('MvSticky')).filter(x=>x.mimeType===folderMime).sort((a,b)=>a.id.localeCompare(b.id));const root=roots.find(x=>x.id===remembered)??roots[0]
    if(!root)throw new Error('MvStickyのDriveフォルダが見つかりません。')
    const children=await this.list(root.id)
    const notesFolder=children.find(x=>x.name==='notes'&&x.mimeType===folderMime)
    if(!notesFolder)throw new Error('付箋フォルダが見つかりません。')
    const mediaRoot=children.find(x=>x.name==='media'&&x.mimeType===folderMime)
    const previewsRoot=children.find(x=>x.name==='previews'&&x.mimeType===folderMime)
    const trashRoot=children.find(x=>x.name==='trash'&&x.mimeType===folderMime)??await this.ensureFolder('trash',root.id)
    const trashNote=await this.ensureFolder(note.NoteId,trashRoot.id)
    const deletedAt=new Date(),purgeAfter=new Date(deletedAt.getTime()+30*24*60*60*1000)
    const metadata:CloudTrashMetadata={SchemaVersion:1,NoteId:note.NoteId,Title:note.Title||'無題',DeletedAtUtc:deletedAt.toISOString(),PurgeAfterUtc:purgeAfter.toISOString(),Source:'PWA'}
    await this.putJson('_trash.json',trashNote.id,metadata)

    const noteFile=(await this.list(notesFolder.id,`${note.NoteId}.json`))[0]
    const mediaFolder=mediaRoot?(await this.list(mediaRoot.id,note.NoteId)).find(x=>x.mimeType===folderMime):undefined
    const previewFolder=previewsRoot?(await this.list(previewsRoot.id,note.NoteId)).find(x=>x.mimeType===folderMime):undefined
    await this.move(noteFile,notesFolder.id,trashNote.id)
    if(mediaRoot)await this.move(mediaFolder,mediaRoot.id,trashNote.id)
    if(previewsRoot)await this.move(previewFolder,previewsRoot.id,trashNote.id)

    const manifestFile=children.find(x=>x.name==='manifest.json'&&x.mimeType!==folderMime)
    if(manifestFile){
      let manifest:CloudManifest={SchemaVersion:1,UpdatedAtUtc:deletedAt.toISOString(),Notes:[]}
      try{manifest=await (await this.request(`${filesBase}/${encodeURIComponent(manifestFile.id)}?alt=media`)).json() as CloudManifest}catch{}
      manifest={SchemaVersion:Math.max(1,manifest.SchemaVersion||1),UpdatedAtUtc:deletedAt.toISOString(),Notes:(manifest.Notes||[]).filter(x=>x.NoteId.toLowerCase()!==note.NoteId.toLowerCase())}
      await this.putJson('manifest.json',root.id,manifest)
    }
    return metadata
  }
}
