import { MobileCloudWriter, type MobileCloudUploadProgress } from './mobileCloudWriter'
import { deleteValue, getValue, putValue } from './storage'
import type { CloudNoteDocument } from '../models/cloud'

export const DEFAULT_SAMPLE_PACK_URL='/samples/mvsticky-demo-music-pack-001/sample-pack.json'
export const DEFAULT_SAMPLE_PACK_ID='mvsticky-demo-music-pack-001'
const SAMPLE_DEFINITION_TIMEOUT_MS=5000
const LEGACY_INLINE_LIMIT_BYTES=10*1024*1024
const INSTALLED_SAMPLE_KEY='installedExternalSampleNotes'

export interface ExternalSampleSource{kind:'external-sample';provider:'github-release';url:string;version:string;releaseTag?:string;sha256?:string;downloadMode?:'stream'}
export interface SamplePackMedia{title:string;type:'audio'|'video'|'image'|'file'|'other'|string;path?:string;fileName?:string;mimeType?:string;sizeBytes?:number;source?:'firebase-hosting'|'github-release';url?:string;provider?:'github-release';version?:string;releaseTag?:string;sha256?:string;downloadMode?:'stream'}
export interface SamplePackNote{sampleItemId:string;title:string;text:string;color?:string;media:SamplePackMedia[]}
export interface SamplePackDocument{schemaVersion:1|2|3;packageType?:'mvsticky-sample-pack-download';samplePackId:string;version:string;title:string;description?:string;generatedAtUtc?:string;releaseTag?:string;notes:SamplePackNote[];archive?:{fileName:string;sizeBytes:number;sha256:string;browserDownloadUrl:string};warnings?:string[]}
export interface SampleImportProgress{stage:string;percent:number;noteTitle?:string;fileName?:string;doneNotes?:number;totalNotes?:number}
export interface SamplePackSummary{noteCount:number;mediaCount:number;mediaBytes:number;mediaSizeText:string}
export interface InstalledExternalSampleNote extends CloudNoteDocument{sampleExternal:true;samplePackId:string;sampleItemId:string}

export function summarizeSamplePack(pack:SamplePackDocument|null|undefined):SamplePackSummary{
  const notes=pack?.notes??[],media=notes.flatMap(note=>note.media??[])
  const mediaBytes=media.reduce((total,item)=>total+Math.max(0,Number(item.sizeBytes||0)),0)
  return{noteCount:notes.length,mediaCount:media.length,mediaBytes,mediaSizeText:formatSampleBytes(mediaBytes)}
}
export function formatSampleBytes(bytes:number){if(!Number.isFinite(bytes)||bytes<=0)return'0 B';const units=['B','KB','MB','GB'];let value=bytes,index=0;while(value>=1024&&index<units.length-1){value/=1024;index++}return`${value>=100||index===0?value.toFixed(0):value.toFixed(1)} ${units[index]}`}
function baseUrl(packUrl:string){return new URL(packUrl,location.href)}
function resolvePackPath(packUrl:string,path:string){return new URL(path,baseUrl(packUrl)).toString()}
function safeFileName(media:SamplePackMedia,index:number){return (media.fileName||media.path?.split('/').pop()||`sample-media-${index}`).replace(/[\\/:*?"<>|\u0000-\u001f]/g,'_').trim()||`sample-media-${index}`}
function normalizeMime(media:SamplePackMedia,blob:Blob){if(media.mimeType)return media.mimeType;if(blob.type)return blob.type;const ext=safeFileName(media,0).split('.').pop()?.toLowerCase()||'';return({mp3:'audio/mpeg',m4a:'audio/mp4',wav:'audio/wav',ogg:'audio/ogg',flac:'audio/flac',mp4:'video/mp4',m4v:'video/mp4',mov:'video/quicktime',webm:'video/webm',png:'image/png',jpg:'image/jpeg',jpeg:'image/jpeg',webp:'image/webp'}as Record<string,string>)[ext]||'application/octet-stream'}
export function externalSampleUrl(media:SamplePackMedia,packUrl=DEFAULT_SAMPLE_PACK_URL){if(media.source==='github-release'&&media.url)return media.url;if(media.url)return media.url;if(media.path)return resolvePackPath(packUrl,media.path);return''}
export function isExternalSampleMedia(media:SamplePackMedia){return media.source==='github-release'||media.provider==='github-release'||Boolean(media.url)}

export async function loadSamplePack(packUrl=DEFAULT_SAMPLE_PACK_URL,timeoutMs=SAMPLE_DEFINITION_TIMEOUT_MS){
  const controller=new AbortController(),timer=window.setTimeout(()=>controller.abort(),timeoutMs)
  try{
    const response=await fetch(packUrl,{cache:'no-store',signal:controller.signal})
    if(!response.ok)throw new Error(`サンプル定義を取得できませんでした (${response.status})`)
    const pack=await response.json() as SamplePackDocument
    if(!pack||![1,2,3].includes(pack.schemaVersion)||!pack.samplePackId||!Array.isArray(pack.notes))throw new Error('サンプル定義の形式が不正です。')
    return pack
  }catch(error){if(error instanceof DOMException&&error.name==='AbortError')throw new Error('サンプル定義の取得がタイムアウトしました。');throw error}
  finally{window.clearTimeout(timer)}
}

function toInstalledNote(pack:SamplePackDocument,note:SamplePackNote):InstalledExternalSampleNote{
  const now=new Date().toISOString()
  return{SchemaVersion:3,NoteId:`sample:${pack.samplePackId}:${note.sampleItemId}`,Title:note.title,Text:note.text,Color:note.color||'#d8f5e8',FontFamily:'',FontSize:14,FontColor:'',TitleFontSize:16,TitleFontColor:'',CardFontSize:13,CardFontColor:'',TimestampFontSize:11,TimestampFontColor:'',Opacity:1,Topmost:false,CreatedAt:now,UpdatedAt:now,TransferredAtUtc:'',Width:280,Height:220,Layout:{OriginalWidth:280,OriginalHeight:220,PreferredAspectRatio:1.27},Blocks:[],Media:(note.media??[]).map((m,i)=>({BlockId:`sample-${i}`,RelativePath:m.fileName||m.url||m.path||`sample-${i}`,Category:m.type==='video'?'Video':m.type==='audio'?'Audio':m.type==='image'?'Image':'Document',SizeBytes:Number(m.sizeBytes||0),MimeType:m.mimeType,Order:i,ExternalSource:isExternalSampleMedia(m)?{kind:'external-sample',provider:'github-release',url:externalSampleUrl(m),version:m.version||pack.version,releaseTag:m.releaseTag||pack.releaseTag,sha256:m.sha256,downloadMode:'stream'}:undefined})),MissingMedia:[],ApplicationVersion:'0.5.69',SourceClient:'PWA',SourceKind:`ExternalSample:${pack.samplePackId}:${note.sampleItemId}`,sampleExternal:true,samplePackId:pack.samplePackId,sampleItemId:note.sampleItemId}
}
export async function installSampleReferenceNotes(pack:SamplePackDocument){const notes=pack.notes.map(note=>toInstalledNote(pack,note));await putValue('settings',INSTALLED_SAMPLE_KEY,notes);return notes}
export async function loadInstalledSampleReferenceNotes(){return (await getValue<InstalledExternalSampleNote[]>('settings',INSTALLED_SAMPLE_KEY))??[]}
export async function removeInstalledSampleReferenceNote(noteId:string){const current=await loadInstalledSampleReferenceNotes(),next=current.filter(n=>n.NoteId!==noteId);if(next.length)await putValue('settings',INSTALLED_SAMPLE_KEY,next);else await deleteValue('settings',INSTALLED_SAMPLE_KEY);return next}
export async function clearInstalledSampleReferenceNotes(){await deleteValue('settings',INSTALLED_SAMPLE_KEY)}

// Legacy schema v1 only. Large assets are intentionally rejected so normal sample viewing never creates a large Blob/File copy.
export async function importSamplePackToDrive(writer:MobileCloudWriter,packUrl=DEFAULT_SAMPLE_PACK_URL,onProgress:(p:SampleImportProgress)=>void=()=>{}){
  onProgress({stage:'サンプル定義を確認しています',percent:1});const pack=await loadSamplePack(packUrl),created:string[]=[]
  if(pack.schemaVersion!==1)throw new Error('schemaVersion 2の外部サンプルは通常再生ではDriveへコピーしません。PC版のサンプル管理ツールを使用してください。')
  for(let i=0;i<pack.notes.length;i++){
    const note=pack.notes[i],files:File[]=[];const noteMedia=note.media??[]
    for(let j=0;j<noteMedia.length;j++){
      const media=noteMedia[j],declared=Number(media.sizeBytes||0)
      if(declared>LEGACY_INLINE_LIMIT_BYTES)throw new Error('大容量サンプルはモバイル端末からDriveへコピーできません。サンプル視聴またはPC版管理ツールを使用してください。')
      if(!media.path)continue
      const response=await fetch(resolvePackPath(packUrl,media.path),{cache:'no-store'})
      if(!response.ok)throw new Error(`サンプルメディアを取得できませんでした: ${media.title||media.path} (${response.status})`)
      const contentLength=Number(response.headers.get('content-length')||0)
      if(!contentLength||contentLength>LEGACY_INLINE_LIMIT_BYTES)throw new Error('サイズ不明または10MBを超える旧サンプルのBlob化を中止しました。')
      const blob=await response.blob()
      files.push(new File([blob],safeFileName(media,j+1),{type:normalizeMime(media,blob),lastModified:Date.now()}))
    }
    const uploaded=await writer.send({title:note.title,text:note.text,files,color:note.color,sourceKind:`SamplePack:${pack.samplePackId}:${note.sampleItemId}`},(p:MobileCloudUploadProgress)=>onProgress({stage:p.stage,percent:Math.round((i+p.percent/100)/pack.notes.length*100),noteTitle:note.title,fileName:p.fileName,doneNotes:i,totalNotes:pack.notes.length}))
    created.push(uploaded.NoteId)
  }
  onProgress({stage:'サンプル取り込み完了',percent:100,doneNotes:pack.notes.length,totalNotes:pack.notes.length});return{pack,created}
}
