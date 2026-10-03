import type { CloudManifest, CloudManifestNote, CloudMediaReference, CloudNoteBlock, CloudNoteDocument, DriveFile, DriveListResponse } from '../models/cloud'
import { cloudOverlay, type LocalOverlayItem } from './overlayModel'
import { APP_VERSION } from '../version'
import { extractAudioTagImage } from './audioTagImage'
import { beginTransfer,finishTransfer,registerTransferAbort,transferCategory,updateTransfer } from './transferProgress'
import { getCanonicalDriveRoot } from './canonicalRoot'

const filesBase='https://www.googleapis.com/drive/v3/files'
const uploadBase='https://www.googleapis.com/upload/drive/v3/files'
const folderMime='application/vnd.google-apps.folder'

export interface MobileCloudUploadProgress { stage:string; percent:number; fileName?:string }
export interface MobileCloudNoteInput { title:string; text:string; files:File[]; color?:string; noteId?:string; sourceKind?:string; overlays?:LocalOverlayItem[] }

function safeName(value:string,index:number){
  const cleaned=(value||`attachment-${index}`).replace(/[\\/:*?"<>|\u0000-\u001f]/g,'_').trim()
  return cleaned||`attachment-${index}`
}
function extensionOf(name:string){return name.split('.').pop()?.toLowerCase()??''}
function normalizedMime(file:File){
  const declared=(file.type||'').toLowerCase(),ext=extensionOf(file.name)
  if(declared&&declared!=='application/octet-stream')return declared
  return ({mp4:'video/mp4',m4v:'video/mp4',mov:'video/quicktime',webm:'video/webm','3gp':'video/3gpp',avi:'video/x-msvideo',mkv:'video/x-matroska',jpg:'image/jpeg',jpeg:'image/jpeg',png:'image/png',webp:'image/webp',heic:'image/heic',heif:'image/heif',mp3:'audio/mpeg',m4a:'audio/mp4',aac:'audio/aac',wav:'audio/wav',ogg:'audio/ogg',flac:'audio/flac',pdf:'application/pdf',md:'text/markdown',markdown:'text/markdown'} as Record<string,string>)[ext]||declared||'application/octet-stream'
}
function categoryFor(file:File){
  const mime=normalizedMime(file),ext=extensionOf(file.name)
  if(mime.startsWith('image/'))return 'Image'
  if(mime.startsWith('audio/'))return 'Audio'
  if(mime.startsWith('video/')||['mp4','m4v','mov','webm','avi','mkv','3gp'].includes(ext))return 'Video'
  return 'Document'
}
function blockTypeFor(file:File){const c=categoryFor(file);return c==='Image'?'Image':c==='Audio'?'Audio':c==='Video'?'Video':'File'}
function uuid(){return crypto.randomUUID()}
function now(){return new Date().toISOString()}
function escapeQ(value:string){return value.replace(/\\/g,'\\\\').replace(/'/g,"\\'")}

export class MobileCloudWriter{
  constructor(private readonly token:()=>string|null){}

  private async request(url:string,init:RequestInit={}){
    const token=this.token();if(!token)throw new Error('Google Driveへ接続してください。')
    const headers=new Headers(init.headers);headers.set('Authorization',`Bearer ${token}`)
    const response=await fetch(url,{...init,headers,cache:'no-store'})
    if(!response.ok){const text=await response.text().catch(()=>'');throw new Error(`Google Drive API ${response.status}${text?`: ${text.slice(0,180)}`:''}`)}
    return response
  }

  private async listFiles(query:URLSearchParams){
    const files:DriveFile[]=[];let pageToken:string|undefined
    do{if(pageToken)query.set('pageToken',pageToken);const page=await(await this.request(`${filesBase}?${query}`)).json() as DriveListResponse;files.push(...(page.files??[]));pageToken=page.nextPageToken}while(pageToken)
    return files
  }
  private async list(parentId:string,name?:string){
    const clauses=[`'${escapeQ(parentId)}' in parents`,'trashed = false']
    if(name)clauses.push(`name = '${escapeQ(name)}'`)
    const q=new URLSearchParams({spaces:'appDataFolder',q:clauses.join(' and '),fields:'nextPageToken,files(id,name,mimeType,modifiedTime,md5Checksum,size,parents)',pageSize:'1000'})
    return await this.listFiles(q)
  }
  private async listRoot(name:string){
    const q=new URLSearchParams({spaces:'appDataFolder',q:`name = '${escapeQ(name)}' and 'appDataFolder' in parents and trashed = false`,fields:'nextPageToken,files(id,name,mimeType,modifiedTime,size,parents)',pageSize:'100'})
    return await this.listFiles(q)
  }
  private async createMetadata(name:string,parentId:string,mimeType?:string){
    const metadata:{name:string;parents:string[];mimeType?:string}={name,parents:[parentId]};if(mimeType)metadata.mimeType=mimeType
    return await (await this.request(`${filesBase}?fields=id,name,mimeType,modifiedTime,size`,{method:'POST',headers:{'Content-Type':'application/json; charset=UTF-8'},body:JSON.stringify(metadata)})).json() as DriveFile
  }
  private async ensureFolder(name:string,parentId:string){
    const found=(await this.list(parentId,name)).find(x=>x.mimeType===folderMime);return found??await this.createMetadata(name,parentId,folderMime)
  }
  private async ensureRoot(){
    const remembered=getCanonicalDriveRoot().rootId;const roots=(await this.listRoot('MvSticky')).filter(x=>x.mimeType===folderMime).sort((a,b)=>a.id.localeCompare(b.id));const found=roots.find(x=>x.id===remembered)??roots[0]
    if(found)return found
    return await this.createMetadata('MvSticky','appDataFolder',folderMime)
  }
  private async ensureFile(name:string,parentId:string){return (await this.list(parentId,name)).find(x=>x.mimeType!==folderMime)??await this.createMetadata(name,parentId)}
  private async putBlob(fileId:string,blob:Blob,contentType:string,fileName='data.bin',noteId=''){const task=beginTransfer({direction:'upload',category:transferCategory(fileName,contentType),fileName,noteId,totalBytes:blob.size});try{updateTransfer(task,0,blob.size);const result=await this.request(`${uploadBase}/${encodeURIComponent(fileId)}?uploadType=media&fields=id,name,size,modifiedTime,md5Checksum`,{method:'PATCH',headers:{'Content-Type':contentType||'application/octet-stream'},body:blob});updateTransfer(task,blob.size,blob.size);finishTransfer(task);return result}catch(error){finishTransfer(task,(error as DOMException)?.name==='AbortError'?'cancelled':'failed',error instanceof Error?error.message:String(error));throw error}}
  private async putJson(name:string,parentId:string,value:unknown){
    const file=await this.ensureFile(name,parentId);await this.putBlob(file.id,new Blob([JSON.stringify(value,null,2)],{type:'application/json'}),'application/json',name);return file
  }
  private async uploadResumable(fileId:string,file:File,onProgress:(loaded:number,total:number)=>void,noteId=''){
    const init=await this.request(`${uploadBase}/${encodeURIComponent(fileId)}?uploadType=resumable&fields=id,name,size,modifiedTime,md5Checksum`,{method:'PATCH',headers:{'Content-Type':'application/json; charset=UTF-8','X-Upload-Content-Type':file.type||'application/octet-stream','X-Upload-Content-Length':String(file.size)},body:'{}'})
    const location=init.headers.get('Location');if(!location)throw new Error('Driveの再開アップロードURLを取得できませんでした。')
    const task=beginTransfer({direction:'upload',category:transferCategory(file.name,file.type),fileName:file.name,noteId,totalBytes:file.size}),controller=new AbortController();registerTransferAbort(task,controller);const chunkSize=5*1024*1024;let offset=0,last:DriveFile={id:fileId,name:file.name}
    try{while(offset<file.size){const end=Math.min(file.size,offset+chunkSize),part=file.slice(offset,end);const token=this.token();if(!token)throw new Error('Google Driveへの再接続が必要です。');const r=await fetch(location,{method:'PUT',headers:{Authorization:`Bearer ${token}`,'Content-Length':String(part.size),'Content-Range':`bytes ${offset}-${end-1}/${file.size}`},body:part,signal:controller.signal});if(!(r.ok||r.status===308))throw new Error(`Driveへの送信に失敗しました (${r.status})`);offset=end;onProgress(offset,file.size);updateTransfer(task,offset,file.size);if(r.ok)last=await r.json() as DriveFile}finishTransfer(task);return last}catch(error){finishTransfer(task,(error as DOMException)?.name==='AbortError'?'cancelled':'failed',error instanceof Error?error.message:String(error));throw error}
  }

  private async verifyUploadedNote(noteId:string,expectedMedia:number,notesFolderId:string){
    // Verify the folder just written, rather than scanning every historical Drive root.
    for(let attempt=0;attempt<5;attempt++){
      const json=(await this.list(notesFolderId,`${noteId}.json`))[0]
      if(json)try{
        const note=await(await this.request(`${filesBase}/${encodeURIComponent(json.id)}?alt=media&cacheBust=${Date.now()}`)).json() as CloudNoteDocument
        if(note.NoteId.toLowerCase()===noteId.toLowerCase()&&(note.Media?.length??0)>=expectedMedia)return true
      }catch{}
      if(attempt<4)await new Promise(resolve=>setTimeout(resolve,400*(attempt+1)))
    }
    return false
  }

  async send(input:MobileCloudNoteInput,onProgress:(p:MobileCloudUploadProgress)=>void=()=>{}){
    if(!navigator.onLine)throw new Error('オフラインではドライブへ送信できません。')
    const noteId=input.noteId||uuid(),created=now(),root=await this.ensureRoot();onProgress({stage:'フォルダを確認しています',percent:3})
    const children=await this.list(root.id)
    const notesFolder=children.find(x=>x.name==='notes'&&x.mimeType===folderMime)??await this.ensureFolder('notes',root.id)
    const mediaRoot=children.find(x=>x.name==='media'&&x.mimeType===folderMime)??await this.ensureFolder('media',root.id)
    const previewsRoot=children.find(x=>x.name==='previews'&&x.mimeType===folderMime)??await this.ensureFolder('previews',root.id)
    const mediaFolder=await this.ensureFolder(noteId,mediaRoot.id),previewFolder=await this.ensureFolder(noteId,previewsRoot.id)
    const blocks:CloudNoteBlock[]=[],media:CloudMediaReference[]=[]
    for(let i=0;i<input.files.length;i++){
      const source=input.files[i],blockId=uuid(),name=safeName(source.name,i+1),relative=`media/${noteId}/${name}`,file=await this.ensureFile(name,mediaFolder.id)
      onProgress({stage:'ファイルを送信しています',percent:5+Math.round(i/Math.max(1,input.files.length)*65),fileName:name})
      const sourceMime=normalizedMime(source)
      const uploaded=await this.uploadResumable(file.id,new File([source],name,{type:sourceMime,lastModified:source.lastModified}),loaded=>onProgress({stage:'ファイルを送信しています',percent:5+Math.round(((i+loaded/Math.max(1,source.size))/Math.max(1,input.files.length))*65),fileName:name}),noteId)
      const category=categoryFor(source)
      blocks.push({Id:blockId,Type:blockTypeFor(source),Source:relative,Title:name,BrowserInlineMode:true,BrowserThumbnailMode:false,MediaWidth:0,MediaHeight:0,MediaFillNote:false})
      media.push({BlockId:blockId,RelativePath:relative,Category:category,SizeBytes:source.size,MimeType:sourceMime,DriveFileId:uploaded.id||file.id,ModifiedTime:uploaded.modifiedTime,Md5Checksum:uploaded.md5Checksum,Order:i})
    }
    const overlayItems=(input.overlays??[]).map(cloudOverlay)
    const overlayImages=(input.overlays??[]).filter(x=>x.Kind==='Image'&&x.ImageBlob)
    for(let i=0;i<overlayImages.length;i++){
      const source=overlayImages[i],blob=source.ImageBlob!;const ext=(blob.type.split('/')[1]||'png').replace('jpeg','jpg'),name=`overlay-${source.Id}.${ext}`,relative=`media/${noteId}/${name}`,file=await this.ensureFile(name,mediaFolder.id)
      const uploadFile=new File([blob],name,{type:blob.type||'image/png',lastModified:Date.now()})
      const uploaded=await this.uploadResumable(file.id,uploadFile,loaded=>onProgress({stage:'図形イメージを送信しています',percent:68+Math.round((i+loaded/Math.max(1,blob.size))/Math.max(1,overlayImages.length)*6),fileName:name}),noteId)
      media.push({BlockId:source.Id,RelativePath:relative,Category:'OverlayImage',SizeBytes:blob.size,MimeType:blob.type||'image/png',DriveFileId:uploaded.id||file.id,ModifiedTime:uploaded.modifiedTime,Md5Checksum:uploaded.md5Checksum,Order:input.files.length+i})
      const target=overlayItems.find(x=>x.Id===source.Id);if(target)target.ImagePath=relative
    }
    onProgress({stage:'プレビューを作成しています',percent:74})
    const title=input.title.trim()||input.files[0]?.name||'Mobile note'
    const previews=await createNotePreviews(title,input.text,input.files,input.color||'#d8f5e8')
    let previewInfo:CloudNoteDocument['Preview']|undefined
    if(previews){
      const small=await this.ensureFile('preview-small.png',previewFolder.id),large=await this.ensureFile('preview-large.png',previewFolder.id)
      await this.putBlob(small.id,previews.small,'image/png','preview-small.png',noteId);await this.putBlob(large.id,previews.large,'image/png','preview-large.png',noteId)
      previewInfo={SmallPath:`previews/${noteId}/preview-small.png`,LargePath:`previews/${noteId}/preview-large.png`,Width:previews.width,Height:previews.height,GeneratedAtUtc:now()}
    }
    const note:CloudNoteDocument={SchemaVersion:2,NoteId:noteId,Title:title,Text:input.text,Color:input.color||'#d8f5e8',FontFamily:'Yu Gothic UI',FontSize:15,FontColor:'#202020',TitleFontSize:24,TitleFontColor:'#ffffff',CardFontSize:14,CardFontColor:'#ffffff',TimestampFontSize:11,TimestampFontColor:'#606060',Opacity:1,Topmost:false,CreatedAt:created,UpdatedAt:created,TransferredAtUtc:created,Width:360,Height:520,Preview:previewInfo,Layout:{OriginalWidth:360,OriginalHeight:520,PreferredAspectRatio:360/520},Blocks:blocks,Media:media,MissingMedia:[],ApplicationVersion:APP_VERSION,SourceClient:'PWA',SourceKind:input.sourceKind||'',OverlayItems:overlayItems}
    onProgress({stage:'付箋情報を更新しています',percent:88})
    await this.putJson(`${noteId}.json`,notesFolder.id,note)
    const entry:CloudManifestNote={NoteId:noteId,NotePath:`notes/${noteId}.json`,UpdatedAtUtc:created}
    for(let attempt=0;attempt<3;attempt++){
      const manifestFile=(await this.list(root.id,'manifest.json'))[0];let manifest:CloudManifest={SchemaVersion:1,UpdatedAtUtc:created,Notes:[]}
      if(manifestFile){try{manifest=await (await this.request(`${filesBase}/${encodeURIComponent(manifestFile.id)}?alt=media&cacheBust=${Date.now()}`)).json() as CloudManifest}catch{}}
      manifest={SchemaVersion:Math.max(1,manifest.SchemaVersion||1),UpdatedAtUtc:now(),Notes:[...(manifest.Notes||[]).filter(x=>x.NoteId.toLowerCase()!==noteId.toLowerCase()),entry]}
      await this.putJson('manifest.json',root.id,manifest)
      const verifyFile=(await this.list(root.id,'manifest.json'))[0]
      if(!verifyFile)continue
      try{const verified=await (await this.request(`${filesBase}/${encodeURIComponent(verifyFile.id)}?alt=media&cacheBust=${Date.now()}`)).json() as CloudManifest;if((verified.Notes||[]).some(x=>x.NoteId.toLowerCase()===noteId.toLowerCase()))break}catch{}
    }
    onProgress({stage:'Drive反映を確認しています',percent:96})
    if(!await this.verifyUploadedNote(noteId,media.length,notesFolder.id))throw new Error('Driveへの反映を確認できませんでした。端末内データを保持して再送します。')
    onProgress({stage:'送信完了',percent:100})
    return note
  }

  private async readManifest(rootId:string){
    const manifestFile=(await this.list(rootId,'manifest.json'))[0]
    let manifest:CloudManifest={SchemaVersion:1,UpdatedAtUtc:now(),Notes:[]}
    if(manifestFile){try{manifest=await (await this.request(`${filesBase}/${encodeURIComponent(manifestFile.id)}?alt=media&cacheBust=${Date.now()}`)).json() as CloudManifest}catch{}}
    return manifest
  }

  private async writeNoteAndManifest(note:CloudNoteDocument,onProgress:(p:MobileCloudUploadProgress)=>void=()=>{}){
    const root=await this.ensureRoot();onProgress({stage:'フォルダを確認しています',percent:8})
    const children=await this.list(root.id)
    const notesFolder=children.find(x=>x.name==='notes'&&x.mimeType===folderMime)??await this.ensureFolder('notes',root.id)
    onProgress({stage:'付箋情報を保存しています',percent:48,fileName:`${note.NoteId}.json`})
    await this.putJson(`${note.NoteId}.json`,notesFolder.id,note)
    const entry:CloudManifestNote={NoteId:note.NoteId,NotePath:`notes/${note.NoteId}.json`,UpdatedAtUtc:note.UpdatedAt}
    onProgress({stage:'manifestを更新しています',percent:76,fileName:'manifest.json'})
    for(let attempt=0;attempt<3;attempt++){
      let manifest=await this.readManifest(root.id)
      manifest={SchemaVersion:Math.max(1,manifest.SchemaVersion||1),UpdatedAtUtc:now(),Notes:[...(manifest.Notes||[]).filter(x=>x.NoteId.toLowerCase()!==note.NoteId.toLowerCase()),entry]}
      await this.putJson('manifest.json',root.id,manifest)
      const verified=await this.readManifest(root.id)
      if((verified.Notes||[]).some(x=>x.NoteId.toLowerCase()===note.NoteId.toLowerCase()))break
    }
    onProgress({stage:'Drive反映を確認しています',percent:94})
    if(!await this.verifyUploadedNote(note.NoteId,note.Media?.length??0,notesFolder.id))throw new Error('Driveへの反映を確認できませんでした。')
    return note
  }

  async syncOverlayDraft(note:CloudNoteDocument,baseUpdatedAt:string,onProgress:(p:MobileCloudUploadProgress)=>void=()=>{}){
    if(!navigator.onLine)throw new Error('オフラインではドライブへ同期できません。端末内の図形編集は保持しています。')
    if(!note.NoteId)throw new Error('同期対象の付箋IDがありません。')
    const root=await this.ensureRoot()
    const manifest=await this.readManifest(root.id)
    const remote=(manifest.Notes||[]).find(x=>x.NoteId.toLowerCase()===note.NoteId.toLowerCase())
    const baseTime=Date.parse(baseUpdatedAt||'')||0,remoteTime=Date.parse(remote?.UpdatedAtUtc||'')||0
    const conflict=Boolean(remote&&remoteTime>baseTime)
    const changedAt=now()
    if(conflict){
      const cloneId=uuid()
      const clone:CloudNoteDocument={...note,NoteId:cloneId,CreatedAt:changedAt,UpdatedAt:changedAt,TransferredAtUtc:changedAt,ApplicationVersion:APP_VERSION,SourceClient:'PWA',SourceKind:'PWAOverlayConflictCopy'}
      onProgress({stage:'Drive側更新を検出・新規付箋として保存します',percent:18,fileName:`${cloneId}.json`})
      await this.writeNoteAndManifest(clone,onProgress)
      onProgress({stage:'競合コピーを保存しました',percent:100})
      return{note:clone,conflictCopy:true,remoteUpdatedAt:remote?.UpdatedAtUtc||''}
    }
    const updated:CloudNoteDocument={...note,UpdatedAt:changedAt,TransferredAtUtc:changedAt,ApplicationVersion:APP_VERSION,SourceClient:note.SourceClient||'PWA'}
    await this.writeNoteAndManifest(updated,onProgress)
    onProgress({stage:'同期完了',percent:100})
    return{note:updated,conflictCopy:false,remoteUpdatedAt:remote?.UpdatedAtUtc||''}
  }

  async syncExistingNote(note:CloudNoteDocument,onProgress:(p:MobileCloudUploadProgress)=>void=()=>{}){
    if(!navigator.onLine)throw new Error('オフラインではドライブへ同期できません。')
    const noteId=note.NoteId
    if(!noteId)throw new Error('同期対象の付箋IDがありません。')
    const root=await this.ensureRoot();onProgress({stage:'フォルダを確認しています',percent:8})
    const children=await this.list(root.id)
    const notesFolder=children.find(x=>x.name==='notes'&&x.mimeType===folderMime)??await this.ensureFolder('notes',root.id)
    const updatedAt=now()
    const updated:CloudNoteDocument={...note,UpdatedAt:updatedAt,TransferredAtUtc:updatedAt,ApplicationVersion:APP_VERSION,SourceClient:note.SourceClient||'PWA'}
    onProgress({stage:'付箋情報を保存しています',percent:42,fileName:`${noteId}.json`})
    await this.putJson(`${noteId}.json`,notesFolder.id,updated)
    const entry:CloudManifestNote={NoteId:noteId,NotePath:`notes/${noteId}.json`,UpdatedAtUtc:updatedAt}
    onProgress({stage:'manifestを更新しています',percent:72,fileName:'manifest.json'})
    for(let attempt=0;attempt<3;attempt++){
      const manifestFile=(await this.list(root.id,'manifest.json'))[0]
      let manifest:CloudManifest={SchemaVersion:1,UpdatedAtUtc:updatedAt,Notes:[]}
      if(manifestFile){try{manifest=await (await this.request(`${filesBase}/${encodeURIComponent(manifestFile.id)}?alt=media&cacheBust=${Date.now()}`)).json() as CloudManifest}catch{}}
      manifest={SchemaVersion:Math.max(1,manifest.SchemaVersion||1),UpdatedAtUtc:now(),Notes:[...(manifest.Notes||[]).filter(x=>x.NoteId.toLowerCase()!==noteId.toLowerCase()),entry]}
      await this.putJson('manifest.json',root.id,manifest)
      const verifyFile=(await this.list(root.id,'manifest.json'))[0]
      if(!verifyFile)continue
      try{const verified=await (await this.request(`${filesBase}/${encodeURIComponent(verifyFile.id)}?alt=media&cacheBust=${Date.now()}`)).json() as CloudManifest;if((verified.Notes||[]).some(x=>x.NoteId.toLowerCase()===noteId.toLowerCase()))break}catch{}
    }
    onProgress({stage:'Drive反映を確認しています',percent:92})
    if(!await this.verifyUploadedNote(noteId,updated.Media?.length??0,notesFolder.id))throw new Error('Driveへの反映を確認できませんでした。')
    onProgress({stage:'同期完了',percent:100})
    return updated
  }
}

async function createNotePreviews(title:string,text:string,files:File[],color:string){
  try{
    let source=files.find(x=>x.type.startsWith('image/')||x.type.startsWith('video/'))
    if(!source){const audio=files.find(x=>x.type.startsWith('audio/'));const artwork=audio?await extractAudioTagImage(audio):undefined;if(artwork)source=new File([artwork],'audio-tag-image',{type:artwork.type||'image/jpeg'})}
    const large=await drawPreview(900,1200,title,text,color,source),small=await drawPreview(360,480,title,text,color,source)
    return{large,small,width:900,height:1200}
  }catch{return undefined}
}
async function canvasBlob(canvas:HTMLCanvasElement){return await new Promise<Blob>((resolve,reject)=>canvas.toBlob(x=>x?resolve(x):reject(new Error('プレビューを作成できませんでした。')),'image/png'))}
async function mediaFrame(file?:File):Promise<{source:CanvasImageSource;close:()=>void}|undefined>{
  if(!file)return undefined
  const mime=normalizedMime(file)
  if(mime.startsWith('image/')){const bitmap=await createImageBitmap(file);return{source:bitmap,close:()=>bitmap.close()}}
  if(mime.startsWith('video/')){
    const url=URL.createObjectURL(new Blob([file],{type:mime})),video=document.createElement('video')
    video.muted=true;video.playsInline=true;video.preload='auto';video.src=url
    await new Promise<void>((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error('動画サムネイルの読込がタイムアウトしました。')),8000);video.onloadedmetadata=()=>{clearTimeout(timer);resolve()};video.onerror=()=>{clearTimeout(timer);reject(new Error('動画を開けませんでした。'))};video.load()})
    const target=Number.isFinite(video.duration)&&video.duration>0.12?Math.min(0.15,video.duration/3):0
    if(target>0){video.currentTime=target;await new Promise<void>(resolve=>{const timer=setTimeout(resolve,1500);video.onseeked=()=>{clearTimeout(timer);resolve()}})}
    else await new Promise<void>(resolve=>{if(video.readyState>=2)resolve();else{const timer=setTimeout(resolve,1200);video.onloadeddata=()=>{clearTimeout(timer);resolve()}}})
    return{source:video,close:()=>{video.removeAttribute('src');video.load();URL.revokeObjectURL(url)}}
  }
  return undefined
}
async function drawPreview(width:number,height:number,title:string,text:string,color:string,file?:File){
  const canvas=document.createElement('canvas');canvas.width=width;canvas.height=height;const ctx=canvas.getContext('2d');if(!ctx)throw new Error('Canvas unavailable')
  ctx.fillStyle=color;ctx.fillRect(0,0,width,height);const frame=await mediaFrame(file)
  if(frame){const source=frame.source as CanvasImageSource&{videoWidth?:number;videoHeight?:number;width?:number;height?:number};const sw=source.videoWidth||source.width||width,sh=source.videoHeight||source.height||height;const ratio=Math.max(width/sw,height/sh),w=sw*ratio,h=sh*ratio;ctx.drawImage(frame.source,(width-w)/2,(height-h)/2,w,h);frame.close()}
  else{const gradient=ctx.createLinearGradient(0,0,0,height);gradient.addColorStop(0,'#213832');gradient.addColorStop(1,'#111b19');ctx.fillStyle=gradient;ctx.fillRect(0,0,width,height);ctx.fillStyle='rgba(255,255,255,.82)';ctx.font=`${Math.max(28,width/12)}px sans-serif`;ctx.textAlign='center';ctx.fillText('MvSticky',width/2,height/2)}
  const overlay=ctx.createLinearGradient(0,height*.55,0,height);overlay.addColorStop(0,'rgba(0,0,0,0)');overlay.addColorStop(1,'rgba(0,0,0,.82)');ctx.fillStyle=overlay;ctx.fillRect(0,height*.5,width,height*.5)
  ctx.fillStyle='#fff';ctx.textAlign='left';ctx.font=`bold ${Math.max(30,width/12)}px sans-serif`;ctx.fillText(title.slice(0,40),width*.06,height*.86,width*.88);if(text){ctx.font=`${Math.max(18,width/22)}px sans-serif`;ctx.fillStyle='rgba(255,255,255,.82)';ctx.fillText(text.replace(/\s+/g,' ').slice(0,60),width*.06,height*.93,width*.88)}
  return await canvasBlob(canvas)
}
