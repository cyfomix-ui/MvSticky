import type { LocalNoteKind } from './localNotes'

interface ZipModule { BlobReader: new (blob:Blob)=>unknown; BlobWriter: new (type?:string)=>unknown; TextWriter: new ()=>unknown; ZipReader: new (reader:unknown,options?:Record<string,unknown>)=>{getEntries():Promise<any[]>;close():Promise<void>}; configure?:(options:Record<string,unknown>)=>void }
let zipModulePromise:Promise<ZipModule>|null=null
async function loadZipModule(){
  if(!zipModulePromise)zipModulePromise=import('@zip.js/zip.js').then(module=>module as unknown as ZipModule)
  return await zipModulePromise
}
export class SamplePackImportError extends Error{
  constructor(public stage:string,message:string,public fileName='',public detail:Record<string,unknown>={}){super(message);this.name='SamplePackImportError'}
}
function importFailure(stage:string,error:unknown,fileName='',detail:Record<string,unknown>={}){
  if(error instanceof SamplePackImportError)return error
  const message=error instanceof Error&&error.message&&error.message!=='error'?error.message:'パックを開けませんでした。'
  return new SamplePackImportError(stage,message,fileName,{...detail,errorName:error instanceof Error?error.name:typeof error,errorMessage:error instanceof Error?error.message:String(error??''),stack:error instanceof Error?error.stack:''})
}

export const SAMPLE_PACK_LIMITS={archiveMaxBytes:300*1024*1024,expandedMaxBytes:350*1024*1024,singleEntryMaxBytes:250*1024*1024,maxEntries:50,maxCompressionRatio:120} as const
export const SAMPLE_PACK_ID='mvsticky-demo-music-pack-001'
export const SAMPLE_PACK_OWNER='cyfomix-ui'
export const SAMPLE_PACK_REPOSITORY='MvSticky'
export const SAMPLE_PACK_RELEASE_TAG='sample-pack-v1.0.0'
export const SAMPLE_PACK_ARCHIVE='MvSticky-SamplePack-v1.0.0.mvstickypack'
export const SAMPLE_PACK_DOWNLOAD_URL=`https://github.com/${SAMPLE_PACK_OWNER}/${SAMPLE_PACK_REPOSITORY}/releases/download/${SAMPLE_PACK_RELEASE_TAG}/${SAMPLE_PACK_ARCHIVE}`
const ALLOWED_EXT=new Set(['.mp3','.m4a','.aac','.wav','.flac','.ogg','.mp4','.m4v','.mov','.webm','.png','.jpg','.jpeg','.webp'])
const FORBIDDEN_EXT=new Set(['.exe','.dll','.com','.bat','.cmd','.ps1','.js','.mjs','.html','.htm','.svg','.msi','.scr','.jar','.apk'])
const MIME_BY_EXT:Record<string,string>={'.mp3':'audio/mpeg','.m4a':'audio/mp4','.aac':'audio/aac','.wav':'audio/wav','.flac':'audio/flac','.ogg':'audio/ogg','.mp4':'video/mp4','.m4v':'video/mp4','.mov':'video/quicktime','.webm':'video/webm','.png':'image/png','.jpg':'image/jpeg','.jpeg':'image/jpeg','.webp':'image/webp'}

export interface SampleArchiveMedia{title:string;type:string;fileName:string;archivePath:string;mimeType:string;sizeBytes:number;sha256:string}
export interface SampleArchiveNote{sampleItemId:string;title:string;text:string;color?:string;media:SampleArchiveMedia[]}
export interface SampleArchiveManifest{schemaVersion:3;packageType:'mvsticky-sample-pack';samplePackId:string;version:string;releaseTag:string;title:string;description?:string;archiveFileName:string;notes:SampleArchiveNote[]}
export interface PublicSamplePack{schemaVersion:3;packageType:'mvsticky-sample-pack-download';samplePackId:string;version:string;releaseTag:string;archive:{fileName:string;sizeBytes:number;sha256:string;browserDownloadUrl:string}}
export interface ArchiveImportProgress{stage:string;percent:number;fileName?:string}
export interface ArchiveImportedMetadata{samplePackId:string;samplePackVersion:string;sampleItemId:string;importedFromArchive:true;archiveFileName:string;importedAt:string}

function ext(path:string){const i=path.lastIndexOf('.');return i<0?'':path.slice(i).toLowerCase()}
function normalizePath(path:string){return path.replace(/\\/g,'/')}
function assertSafePath(path:string){const p=normalizePath(path);if(!p||p.includes('\0')||p.startsWith('/')||p.startsWith('//')||/^[a-z]:/i.test(p)||p.split('/').includes('..'))throw new Error(`安全でないパスです: ${path}`);return p}
function assertDownloadUrl(url:string){const expected=SAMPLE_PACK_DOWNLOAD_URL;if(url!==expected)throw new Error('許可されていないダウンロードURLです。');return url}
export function validatePublicSamplePack(pack:PublicSamplePack){if(pack?.schemaVersion!==3||pack.packageType!=='mvsticky-sample-pack-download'||pack.samplePackId!==SAMPLE_PACK_ID||pack.releaseTag!==SAMPLE_PACK_RELEASE_TAG)throw new Error('サンプル定義が不正です。');if(pack.archive.fileName!==SAMPLE_PACK_ARCHIVE)throw new Error('サンプルファイル名が不正です。');assertDownloadUrl(pack.archive.browserDownloadUrl);return pack}
export function startSamplePackDownload(url=SAMPLE_PACK_DOWNLOAD_URL){const safe=assertDownloadUrl(url);const anchor=document.createElement('a');anchor.href=safe;anchor.target='_blank';anchor.rel='noopener noreferrer';anchor.setAttribute('aria-label','Download sample pack');document.body.appendChild(anchor);anchor.click();anchor.remove()}

class Sha256{
 private h=new Uint32Array([0x6a09e667,0xbb67ae85,0x3c6ef372,0xa54ff53a,0x510e527f,0x9b05688c,0x1f83d9ab,0x5be0cd19]);private buf=new Uint8Array(64);private len=0;private total=0
 private static k=new Uint32Array([0x428a2f98,0x71374491,0xb5c0fbcf,0xe9b5dba5,0x3956c25b,0x59f111f1,0x923f82a4,0xab1c5ed5,0xd807aa98,0x12835b01,0x243185be,0x550c7dc3,0x72be5d74,0x80deb1fe,0x9bdc06a7,0xc19bf174,0xe49b69c1,0xefbe4786,0x0fc19dc6,0x240ca1cc,0x2de92c6f,0x4a7484aa,0x5cb0a9dc,0x76f988da,0x983e5152,0xa831c66d,0xb00327c8,0xbf597fc7,0xc6e00bf3,0xd5a79147,0x06ca6351,0x14292967,0x27b70a85,0x2e1b2138,0x4d2c6dfc,0x53380d13,0x650a7354,0x766a0abb,0x81c2c92e,0x92722c85,0xa2bfe8a1,0xa81a664b,0xc24b8b70,0xc76c51a3,0xd192e819,0xd6990624,0xf40e3585,0x106aa070,0x19a4c116,0x1e376c08,0x2748774c,0x34b0bcb5,0x391c0cb3,0x4ed8aa4a,0x5b9cca4f,0x682e6ff3,0x748f82ee,0x78a5636f,0x84c87814,0x8cc70208,0x90befffa,0xa4506ceb,0xbef9a3f7,0xc67178f2])
 update(data:Uint8Array){this.total+=data.length;let o=0;while(o<data.length){const n=Math.min(64-this.len,data.length-o);this.buf.set(data.subarray(o,o+n),this.len);this.len+=n;o+=n;if(this.len===64){this.block(this.buf);this.len=0}}}
 private block(b:Uint8Array){const w=new Uint32Array(64);for(let i=0;i<16;i++)w[i]=(b[i*4]<<24)|(b[i*4+1]<<16)|(b[i*4+2]<<8)|b[i*4+3];for(let i=16;i<64;i++){const x=w[i-15],y=w[i-2],s0=((x>>>7)|(x<<25))^((x>>>18)|(x<<14))^(x>>>3),s1=((y>>>17)|(y<<15))^((y>>>19)|(y<<13))^(y>>>10);w[i]=(w[i-16]+s0+w[i-7]+s1)>>>0}let[a,b0,c,d,e,f,g,h]=this.h;for(let i=0;i<64;i++){const S1=((e>>>6)|(e<<26))^((e>>>11)|(e<<21))^((e>>>25)|(e<<7)),ch=(e&f)^(~e&g),t1=(h+S1+ch+Sha256.k[i]+w[i])>>>0,S0=((a>>>2)|(a<<30))^((a>>>13)|(a<<19))^((a>>>22)|(a<<10)),maj=(a&b0)^(a&c)^(b0&c),t2=(S0+maj)>>>0;h=g;g=f;f=e;e=(d+t1)>>>0;d=c;c=b0;b0=a;a=(t1+t2)>>>0}this.h[0]=(this.h[0]+a)>>>0;this.h[1]=(this.h[1]+b0)>>>0;this.h[2]=(this.h[2]+c)>>>0;this.h[3]=(this.h[3]+d)>>>0;this.h[4]=(this.h[4]+e)>>>0;this.h[5]=(this.h[5]+f)>>>0;this.h[6]=(this.h[6]+g)>>>0;this.h[7]=(this.h[7]+h)>>>0}
 digest(){const bits=this.total*8;this.buf[this.len++]=0x80;if(this.len>56){this.buf.fill(0,this.len);this.block(this.buf);this.len=0}this.buf.fill(0,this.len,56);const hi=Math.floor(bits/0x100000000),lo=bits>>>0;for(let i=0;i<4;i++)this.buf[56+i]=(hi>>>(24-i*8))&255;for(let i=0;i<4;i++)this.buf[60+i]=(lo>>>(24-i*8))&255;this.block(this.buf);return Array.from(this.h).map(x=>x.toString(16).padStart(8,'0')).join('')}
}
async function hashBlob(blob:Blob){const hash=new Sha256(),reader=blob.stream().getReader();while(true){const{done,value}=await reader.read();if(done)break;if(value)hash.update(value)}return hash.digest()}
function validateManifest(raw:unknown):SampleArchiveManifest{const m=raw as SampleArchiveManifest;if(!m||m.schemaVersion!==3||m.packageType!=='mvsticky-sample-pack'||m.samplePackId!==SAMPLE_PACK_ID||m.releaseTag!==SAMPLE_PACK_RELEASE_TAG||m.archiveFileName!==SAMPLE_PACK_ARCHIVE||!/^\d+\.\d+\.\d+$/.test(m.version)||!Array.isArray(m.notes))throw new Error('マニフェストが不正です。');const noteIds=new Set<string>(),paths=new Set<string>();for(const note of m.notes){if(!note.sampleItemId||noteIds.has(note.sampleItemId))throw new Error('付箋IDが重複しています。');noteIds.add(note.sampleItemId);if(!Array.isArray(note.media))throw new Error('メディア定義が不正です。');for(const media of note.media){const p=assertSafePath(media.archivePath),e=ext(p);if(paths.has(p.toLowerCase()))throw new Error(`ファイルが重複しています: ${p}`);paths.add(p.toLowerCase());if(!ALLOWED_EXT.has(e)||FORBIDDEN_EXT.has(e))throw new Error(`許可されていない形式です: ${p}`);if(media.fileName!==p.split('/').pop()||!Number.isSafeInteger(media.sizeBytes)||media.sizeBytes<=0||media.sizeBytes>SAMPLE_PACK_LIMITS.singleEntryMaxBytes||!/^[0-9a-f]{64}$/.test(media.sha256)||MIME_BY_EXT[e]!==media.mimeType)throw new Error(`メディア定義が不正です: ${p}`)}}return m}
function noteKind(note:SampleArchiveNote):LocalNoteKind{const type=note.media[0]?.type;return type==='video'?'movie':type==='audio'?'music':type==='image'?'camera':note.media.length?'file':'text'}
export async function importSamplePackArchive(file:File,onProgress:(p:ArchiveImportProgress)=>void,createNote:(kind:LocalNoteKind,title:string,text:string,files:File[],metadata:ArchiveImportedMetadata)=>Promise<{localNoteId:string}>,removeNote:(id:string)=>Promise<void>){
 if(!/\.(mvstickypack|zip)$/i.test(file.name)||file.size<=0||file.size>SAMPLE_PACK_LIMITS.archiveMaxBytes)throw new SamplePackImportError('validate-file','選択したパックのサイズまたは形式が不正です。',file.name,{fileSize:file.size})
 const created:string[]=[]
 let reader:{getEntries():Promise<any[]>;close():Promise<void>}|null=null
 let stage='load-zip-library'
 try{
  onProgress({stage:'パックを確認しています',percent:1})
  const zip=await loadZipModule()
  // Android PWAではzip.jsの既定Worker URLが解決できない端末があるため、
  // Workerを使わずBlobReaderで逐次展開する。ライブラリ本体は取り込み時だけ遅延読込する。
  zip.configure?.({useWebWorkers:false})
  stage='open-archive'
  reader=new zip.ZipReader(new zip.BlobReader(file),{useWebWorkers:false})
  onProgress({stage:'パックを確認しています',percent:2})
  stage='read-entries'
  const entries=await reader.getEntries()
  if(entries.length>SAMPLE_PACK_LIMITS.maxEntries)throw new Error('パック内のファイル数が多すぎます。')
  const map=new Map<string,any>();let expanded=0
  for(const entry of entries){if(entry.directory)continue;const p=assertSafePath(entry.filename),key=p.toLowerCase();if(map.has(key))throw new Error(`ファイルが重複しています: ${p}`);if(entry.encrypted)throw new Error('暗号化パックには対応していません。');const usize=Number(entry.uncompressedSize);const csize=Number(entry.compressedSize);if(!Number.isSafeInteger(usize)||usize<0||usize>SAMPLE_PACK_LIMITS.singleEntryMaxBytes)throw new Error(`ファイルサイズが不正です: ${p}`);if(csize>0&&usize/csize>SAMPLE_PACK_LIMITS.maxCompressionRatio)throw new Error(`圧縮率が異常です: ${p}`);expanded+=usize;if(expanded>SAMPLE_PACK_LIMITS.expandedMaxBytes)throw new Error('展開後サイズが上限を超えています。');map.set(key,entry)}
  const manifestEntry=map.get('sample-pack.json');if(!manifestEntry)throw new Error('sample-pack.jsonがありません。')
  stage='read-manifest';onProgress({stage:'マニフェストを確認しています',percent:6})
  const text=await manifestEntry.getData?.(new zip.TextWriter())
  let manifest:SampleArchiveManifest
  try{stage='validate-manifest';manifest=validateManifest(JSON.parse(String(text)))}catch(e){if(e instanceof SyntaxError)throw new Error('sample-pack.jsonを読めません。');throw e}
  stage='validate-entries';onProgress({stage:'ファイル一覧を確認しています',percent:10})
  const declared=new Set(['sample-pack.json']);let total=0
  for(const note of manifest.notes)for(const media of note.media){const p=normalizePath(media.archivePath).toLowerCase();declared.add(p);const entry=map.get(p);if(!entry)throw new Error(`ファイルがありません: ${media.fileName}`);if(Number(entry.uncompressedSize)!==media.sizeBytes)throw new Error(`サイズが一致しません: ${media.fileName}`);total+=media.sizeBytes}
  for(const [p] of map){if(!declared.has(p)){if(FORBIDDEN_EXT.has(ext(p)))throw new Error(`危険なファイルが含まれています: ${p}`);throw new Error(`マニフェストにないファイルです: ${p}`)}}
  const importedAt=new Date().toISOString();let done=0
  for(const note of manifest.notes){const files:File[]=[];for(const media of note.media){stage='extract-media';const entry=map.get(media.archivePath.toLowerCase())!;const label=media.type==='video'?'動画を展開しています':'音楽を展開しています';onProgress({stage:label,percent:10+Math.round(done/Math.max(1,total)*75),fileName:media.fileName});const blob=await entry.getData?.(new zip.BlobWriter(media.mimeType),{onprogress:(loaded:number)=>onProgress({stage:label,percent:10+Math.round((done+loaded)/Math.max(1,total)*75),fileName:media.fileName})});if(!(blob instanceof Blob))throw new Error(`展開できません: ${media.fileName}`);stage='verify-sha256';onProgress({stage:'ファイルを検証しています',percent:10+Math.round((done+media.sizeBytes)/Math.max(1,total)*75),fileName:media.fileName});const actual=await hashBlob(blob);if(actual!==media.sha256)throw new SamplePackImportError(stage,`SHA-256が一致しません: ${media.fileName}`,media.fileName,{expected:media.sha256,actual});files.push(new File([blob],media.fileName,{type:media.mimeType,lastModified:Date.now()}));done+=media.sizeBytes}stage='save-local-note';onProgress({stage:'付箋を作成しています',percent:88});const createdNote=await createNote(noteKind(note),note.title,note.text,files,{samplePackId:manifest.samplePackId,samplePackVersion:manifest.version,sampleItemId:note.sampleItemId,importedFromArchive:true,archiveFileName:file.name,importedAt});created.push(createdNote.localNoteId)}
  onProgress({stage:'取り込みが完了しました',percent:100});return{manifest,created}
 }catch(error){for(const id of [...created].reverse())await removeNote(id).catch(()=>{});throw importFailure(stage,error,file.name,{fileSize:file.size,workerMode:false})}
 finally{if(reader){try{await reader.close()}catch(error){console.warn('[MvSticky Sample] close-archive failed',error)}}}
}
