<script setup lang="ts">
import { computed, onActivated, onDeactivated, onMounted, onUnmounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import PreviewImage from '../components/PreviewImage.vue'
import SampleMediaLauncher from '../components/SampleMediaLauncher.vue'
import ExternalSampleViewer from '../components/ExternalSampleViewer.vue'
import LabelPrintDialog from '../components/LabelPrintDialog.vue'
import { useAuthStore } from '../stores/auth'
import { useNotesStore } from '../stores/notes'
import { useAudioPlayerStore } from '../stores/audioPlayer'
import { useLocalNotesStore } from '../stores/localNotes'
import {
  backupPlacements, clearBoardLayoutProfiles, clearPlacementsOnly, loadBoardDateDescending, loadBoardLayoutMode, loadBoardLayoutProfile,
  loadBoardNameDescending, loadBoardViewport, saveBoardDateDescending, saveBoardLayoutMode, saveBoardLayoutProfile, saveBoardNameDescending, saveBoardViewport, saveSessionState,
  type BoardLayoutMode, type BoardPlacement
} from '../services/storage'
import { boardLayoutRepository } from '../services/boardLayoutRepository'
import { safeMessage, withTimeout } from '../services/asyncGuard'
import { CloudTrashService } from '../services/cloudTrash'
import type { CloudMediaReference, CloudNoteDocument } from '../models/cloud'
import { NoteShareService } from '../services/noteShare'
import { MobileCloudWriter } from '../services/mobileCloudWriter'
import type { LocalNote, LocalNoteKind } from '../services/localNotes'
import { isIOSDevice } from '../services/devicePlatform'
import { isWebClientConfigured } from '../services/googleIdentity'
import { DEFAULT_SAMPLE_PACK_ID, DEFAULT_SAMPLE_PACK_URL, clearInstalledSampleReferenceNotes, installSampleReferenceNotes, loadInstalledSampleReferenceNotes, loadSamplePack, removeInstalledSampleReferenceNote, summarizeSamplePack, type InstalledExternalSampleNote, type SamplePackDocument, type SamplePackMedia } from '../services/samplePack'
import { importSamplePackArchive, SAMPLE_PACK_DOWNLOAD_URL, startSamplePackDownload, SamplePackImportError, type ArchiveImportedMetadata } from '../services/samplePackArchive'
import { t } from '../services/i18n'
import { renderCloudNoteVisual,renderLocalNote,shareCloudNoteVisual,shareLocalNoteVisual } from '../services/pwaNoteShare'
import type { PrintSource } from '../services/labelPrinter/types'

defineOptions({ name: 'BoardView' })

interface BoardNote extends CloudNoteDocument { localOnly?: boolean; localPreviewBlob?:Blob; sampleExternal?:boolean; samplePackId?:string; sampleItemId?:string }
type BoardPhase='initializing'|'loading-cache'|'loading-drive'|'validating-layout'|'rendering'|'ready'|'offline-ready'|'reconnect-required'|'error'
type LayoutCommand=BoardLayoutMode
const auth=useAuthStore(),notes=useNotesStore(),player=useAudioPlayerStore(),localNotes=useLocalNotesStore(),router=useRouter(),cloudTrash=new CloudTrashService(()=>auth.accessToken),noteShare=new NoteShareService(()=>auth.accessToken,path=>notes.loadMedia(path,undefined,{userInitiated:true})),ios=isIOSDevice()
const placements=ref<Record<string,BoardPlacement>>({}),viewport=ref({x:0,y:0,scale:1}),currentPage=ref(0),activeLayoutMode=ref<BoardLayoutMode>('date'),selected=ref(''),phase=ref<BoardPhase>('initializing'),message=ref(''),detail=ref(''),connectError=ref(''),online=ref(navigator.onLine),notice=ref(''),backgroundDriveStatus=ref(''),addedIds=ref(new Set<string>()),updatedIds=ref(new Set<string>()),removing=ref<BoardNote[]>([]),trashingIds=ref(new Set<string>()),trashMotion=ref<Record<string,{dx:number;dy:number}>>({}),contextNoteId=ref(''),shareBusy=ref(false),shareStatus=ref(''),localVideoUrl=ref(''),localVideoTitle=ref(''),samplePack=ref<SamplePackDocument|null>(null),sampleProgress=ref(''),samplePercent=ref(0),sampleImporting=ref(false),sampleConnecting=ref(false),sampleDiagnosticsCopied=ref(false),sampleFailureDetail=ref(''),driveResetting=ref(false),sampleImported=ref(false),sampleError=ref(''),externalSampleNotes=ref<InstalledExternalSampleNote[]>([]),externalViewerMedia=ref<SamplePackMedia|null>(null),samplePackFileInput=ref<HTMLInputElement|null>(null),sampleDownloadStarted=ref(false),sampleImportStartedAt=ref(0),sampleEstimatedFinishAt=ref(0),localTextNote=ref<BoardNote|null>(null),localImageUrl=ref(''),localImageTitle=ref(''),labelPrintOpen=ref(false),labelPrintInitialId=ref('')
const renderable=computed(()=>['rendering','loading-drive','validating-layout','ready','offline-ready','reconnect-required','error'].includes(phase.value))
const localDocuments=computed<BoardNote[]>(()=>localNotes.notes.map(n=>({SchemaVersion:2,NoteId:`local:${n.localNoteId}`,Title:n.title,Text:n.body,Color:n.importedFromArchive&&n.kind==='text'?'#fff1a8':'#d8f5e8',FontFamily:'',FontSize:14,FontColor:'',TitleFontSize:16,TitleFontColor:'',CardFontSize:13,CardFontColor:'',TimestampFontSize:11,TimestampFontColor:'',Opacity:1,Topmost:false,CreatedAt:n.createdAt,UpdatedAt:n.updatedAt,TransferredAtUtc:'',Width:280,Height:220,Layout:{OriginalWidth:280,OriginalHeight:220,PreferredAspectRatio:1.27},Blocks:[],Media:n.attachments.map((a,i)=>({BlockId:`local-${i}`,RelativePath:a.name,Category:n.kind==='audio'||n.kind==='music'?'Audio':n.kind==='video'||n.kind==='movie'?'Video':n.kind==='camera'?'Image':n.kind==='file'?'Document':'Text',SizeBytes:a.size,MimeType:a.type,Order:i})),MissingMedia:[],OverlayItems:(n.overlayItems??[]).map(({ImageBlob,...x})=>x),ApplicationVersion:'0.7.68',SourceClient:'PWA',SourceKind:n.kind,localOnly:true,localPreviewBlob:n.preview??n.attachments.find(a=>a.type.startsWith('image/'))?.blob})))
const directLocalDocuments=computed(()=>localDocuments.value.filter(n=>!localNotes.notes.find(x=>`local:${x.localNoteId}`===n.NoteId)?.importedFromArchive))
const importedLocalDocuments=computed(()=>localDocuments.value.filter(n=>localNotes.notes.find(x=>`local:${x.localNoteId}`===n.NoteId)?.importedFromArchive))
// 表示優先順位: 端末で作成したLocal → 取り込み済みLocal → 外部取り込み → 内部キャッシュ/Drive。
const allNotes=computed<BoardNote[]>(()=>[...directLocalDocuments.value,...importedLocalDocuments.value,...externalSampleNotes.value,...notes.notes])
const sampleSummary=computed(()=>summarizeSamplePack(samplePack.value))
const samplePromptAvailable=computed(()=>!allNotes.value.length&&(phase.value==='ready'||phase.value==='offline-ready'||phase.value==='error'))
const sampleBusy=computed(()=>sampleImporting.value||driveResetting.value)
const sampleConnectionFailed=computed(()=>Boolean(sampleError.value)&&!samplePack.value)
const sampleCopyFailed=computed(()=>Boolean(sampleError.value)&&Boolean(samplePack.value)&&!sampleImporting.value)
const sampleProgressPercent=computed(()=>Math.max(0,Math.min(100,Math.round(samplePercent.value||0))))
const sampleBusyTitle=computed(()=>driveResetting.value?t('ドライブを初期化しています','Initializing Drive'):sampleConnecting.value?t('接続しています','Connecting'):t('メディアを展開しています','Extracting media'))
function updateSampleEstimate(percent:number){
  if(!sampleImportStartedAt.value)return
  if(!sampleEstimatedFinishAt.value)sampleEstimatedFinishAt.value=sampleImportStartedAt.value+7*60*1000
  if(percent<8||percent>=100)return
  const elapsed=Date.now()-sampleImportStartedAt.value
  const observedTotal=elapsed*100/Math.max(1,percent)
  const candidate=sampleImportStartedAt.value+Math.max(5*60*1000,observedTotal+45*1000)
  // 予想終了時刻は後ろへ延ばさず、進行に応じて手前へだけ補正する。
  sampleEstimatedFinishAt.value=Math.min(sampleEstimatedFinishAt.value,candidate)
}
const sampleEstimatedTime=computed(()=>{
  if(!sampleImporting.value||samplePercent.value>=100||!sampleEstimatedFinishAt.value)return ''
  const eta=new Date(sampleEstimatedFinishAt.value)
  return t(`予想展開時刻：${eta.toLocaleTimeString([], {hour:'2-digit',minute:'2-digit'})}頃`,`Estimated completion: ${eta.toLocaleTimeString([], {hour:'2-digit',minute:'2-digit'})}`)
})
const pageCount=computed(()=>Math.max(1,...Object.values(placements.value).map(p=>(p.page??0)+1)))
const visible=computed(()=>[...allNotes.value.filter(n=>placements.value[n.NoteId]&&!placements.value[n.NoteId]?.hidden&&(placements.value[n.NoteId].page??0)===currentPage.value),...removing.value.filter(n=>(placements.value[n.NoteId]?.page??0)===currentPage.value)])
const cachedPages=ref<number[]>([0])
const cachedVisible=computed(()=>{const pages=new Set(cachedPages.value);return [...allNotes.value.filter(n=>placements.value[n.NoteId]&&!placements.value[n.NoteId]?.hidden&&pages.has(placements.value[n.NoteId].page??0)),...removing.value.filter(n=>pages.has(placements.value[n.NoteId]?.page??0))]})
function cacheBoardPage(page:number){
 const target=Math.max(0,Math.min(pageCount.value-1,page))
 const next=[...cachedPages.value.filter(x=>x!==target),target]
 for(const neighbor of [target-1,target+1])if(neighbor>=0&&neighbor<pageCount.value&&!next.includes(neighbor))next.push(neighbor)
 cachedPages.value=next.slice(-5)
}

watch([allNotes,visible,cachedVisible,localDocuments,placements,currentPage],()=>{notes.setBoardDiagnostics({allNotes:allNotes.value.length,visible:visible.value.length,cachedVisible:cachedVisible.value.length,localNotes:localDocuments.value.length,hidden:Object.values(placements.value).filter(p=>p.hidden).length,currentPagePlaced:Object.values(placements.value).filter(p=>(p.page??0)===currentPage.value&&!p.hidden).length})},{immediate:true,deep:true})
function isCurrentBoardNote(note:BoardNote){return (placements.value[note.NoteId]?.page??0)===currentPage.value}
const pageDots=computed(()=>{const total=pageCount.value;if(total<=5)return Array.from({length:total},(_,i)=>i);const start=Math.max(0,Math.min(currentPage.value-2,total-5));return Array.from({length:5},(_,i)=>start+i)})
const orderedPlacementEntries=computed(()=>{const valid=new Set(allNotes.value.map(n=>n.NoteId));return placementList().filter(p=>valid.has(p.noteId)&&!p.hidden).sort((a,b)=>(a.page??0)-(b.page??0)||a.y-b.y||a.x-b.x||a.zIndex-b.zIndex)})
const totalPlacementCount=computed(()=>orderedPlacementEntries.value.length)
const pageStartIndex=computed(()=>{const index=orderedPlacementEntries.value.findIndex(p=>(p.page??0)===currentPage.value);return index>=0?index+1:0})
const pageRangeLabel=computed(()=>totalPlacementCount.value&&pageStartIndex.value?`${pageStartIndex.value}～/${totalPlacementCount.value}`:'')
const mediaExt=(path:string)=>path.split('.').pop()?.toLowerCase()??''
const audioExts=['mp3','m4a','aac','wav','ogg','flac']
const videoExts=['mp4','m4v','mov','webm','avi','mkv']
const imageExts=['jpg','jpeg','png','gif','webp','bmp','heic','heif']
const documentExts=['pdf','md','markdown']
type MainNoteKind='text'|'audio'|'video'|'image'|'document'
function mainNoteKind(note:BoardNote):MainNoteKind{
  if(note.localOnly){const local=localNotes.notes.find(x=>`local:${x.localNoteId}`===note.NoteId);if(local){if(local.overlayItems?.length)return 'image';return local.kind==='audio'||local.kind==='music'?'audio':local.kind==='video'||local.kind==='movie'?'video':local.kind==='camera'?'image':local.kind==='file'?'document':'text'}}
  if(note.OverlayItems?.length)return 'image'
  const ordered=[...note.Media].filter(m=>!['Thumbnail','TagImage','Preview','Subtitle'].includes(m.Category)).sort((a,b)=>(a.Order??999)-(b.Order??999))
  const media=ordered[0]
  if(!media)return note.Text?.trim()||note.Title?.trim()?'text':'text'
  const ext=mediaExt(media.RelativePath),mime=media.MimeType??'',category=media.Category
  if(category==='Video'||mime.startsWith('video/')||videoExts.includes(ext))return 'video'
  if(category==='Audio'||mime.startsWith('audio/')||audioExts.includes(ext))return 'audio'
  if(category==='Image'||mime.startsWith('image/')||imageExts.includes(ext))return 'image'
  if(category==='Document'||mime==='application/pdf'||mime.startsWith('text/markdown')||documentExts.includes(ext))return 'document'
  return 'text'
}
function thumbnailFallback(note:BoardNote){const media=note.Media??[];return media.find(m=>m.Category==='TagImage'||m.Category==='Thumbnail'||/frame_/i.test(m.RelativePath))?.RelativePath??media.find(m=>m.Category==='Image'||m.MimeType?.startsWith('image/'))?.RelativePath??''}
function mainNoteMarker(note:BoardNote){const kind=mainNoteKind(note);return kind==='video'?'🎦':kind==='audio'?'🔊':kind==='image'?'🎨':kind==='document'?'📋️':'文'}
function storageStateClass(note:BoardNote){return note.localOnly?'storage-local':'storage-cloud'}
function hasAudioMedia(note:BoardNote){return mainNoteKind(note)==='audio'}
function hasVideoMedia(note:BoardNote){return mainNoteKind(note)==='video'}
function hasImageMedia(note:BoardNote){return mainNoteKind(note)==='image'}
function isVideoReference(media:CloudMediaReference){const ext=mediaExt(media.RelativePath),mime=media.MimeType??'',category=(media.Category??'').toLowerCase();return category==='video'||category==='movie'||mime.startsWith('video/')||videoExts.includes(ext)}
let drag:{id:string;dx:number;dy:number;startX:number;startY:number;startedAt:number;moved:boolean}|null=null,swipe:{x:number;y:number;time:number;pointerId:number;consumed:boolean}|null=null,lastPageShift=0,suppressTapUntil=0,clickTimer=0,longPressTimer=0,generation=0,arranging=false,destroyed=false,layoutSaveChain=Promise.resolve()
const boardSize=()=>({width:Math.max(320,innerWidth),height:Math.max(420,innerHeight-80)})
const placementList=()=>Object.values(placements.value)

async function persistAll(items:BoardPlacement[],expected=generation){
  if(expected!==generation||destroyed)return
  const snapshot=items.map(x=>({...x}))
  placements.value=Object.fromEntries(snapshot.map(x=>[x.noteId,x]))
  layoutSaveChain=layoutSaveChain.catch(()=>{}).then(async()=>{for(const p of snapshot){if(expected!==generation||destroyed)return;await withTimeout(boardLayoutRepository.save({...p}),1500,'配置保存')}})
  await layoutSaveChain
}
function queuePlacementSnapshot(){const expected=generation,snapshot=placementList().map(x=>({...x}));layoutSaveChain=layoutSaveChain.catch(()=>{}).then(async()=>{for(const p of snapshot){if(expected!==generation||destroyed)return;await boardLayoutRepository.save({...p})}});return layoutSaveChain}
let dateDescending=true,dateCommandUsed=false,nameDescending=false,nameCommandUsed=false
function orderedNoteIds(mode:BoardLayoutMode){
  const source=[...allNotes.value]
  if(mode==='date'){source.sort((a,b)=>{const av=Date.parse(a.UpdatedAt||a.CreatedAt||'')||0,bv=Date.parse(b.UpdatedAt||b.CreatedAt||'')||0;return dateDescending?bv-av:av-bv})}
  else if(mode==='name'){source.sort((a,b)=>{const result=(a.Title||'').localeCompare(b.Title||'',navigator.language,{numeric:true,sensitivity:'base'});return nameDescending?-result:result})}
  else if(mode==='random'){for(let i=source.length-1;i>0;i--){const j=Math.floor(Math.random()*(i+1));[source[i],source[j]]=[source[j],source[i]]}}
  return source.map(n=>n.NoteId)
}
function createLayout(mode:Exclude<BoardLayoutMode,'custom'>){
  const size=boardSize()
  return boardLayoutRepository.arrange(orderedNoteIds(mode),size.width,size.height)
}
async function saveProfile(mode=activeLayoutMode.value){await saveBoardLayoutProfile(mode,placementList(),viewport.value)}
async function setMode(mode:BoardLayoutMode){activeLayoutMode.value=mode;await saveBoardLayoutMode(mode)}
function layoutNotice(mode:LayoutCommand){return mode==='date'?(dateDescending?'新しい日付順に整列しました':'古い日付順に整列しました'):mode==='name'?(nameDescending?'名前の降順に整列しました':'名前の昇順に整列しました'):mode==='random'?'順番をランダムにしました':'カスタム配置を復元しました'}

async function applyLayoutCommand(mode:LayoutCommand,showNotice=true){
  if(arranging)return
  arranging=true
  const current=++generation
  phase.value='validating-layout'
  message.value=mode==='custom'?'カスタム配置を復元しています…':mode==='date'?'日付順に整列しています…':mode==='name'?'名前順に整列しています…':'順番をランダムにしています…'
  try{
    if(mode==='custom'){
      const profile=await loadBoardLayoutProfile('custom')
      if(profile?.placements.length){
        const size=boardSize(),valid=new Set(allNotes.value.map(n=>n.NoteId))
        const restored=profile.placements.filter(p=>valid.has(p.noteId)&&boardLayoutRepository.isValid(p)).map(p=>boardLayoutRepository.adapt(p,size.width,size.height))
        const known=new Set(restored.map(p=>p.noteId));const missing=boardLayoutRepository.arrange(allNotes.value.filter(n=>!known.has(n.NoteId)).map(n=>n.NoteId),size.width,size.height)
        const items=boardLayoutRepository.normalize([...restored,...missing]);viewport.value={...profile.viewport};await persistAll(items,current);await saveBoardViewport(viewport.value)
      }else{
        await saveBoardLayoutProfile('custom',placementList(),viewport.value)
      }
      await setMode('custom');await saveProfile('custom')
    }else{
      if(mode==='date'){if(dateCommandUsed)dateDescending=!dateDescending;else dateCommandUsed=true;await saveBoardDateDescending(dateDescending)}
      if(mode==='name'){if(nameCommandUsed)nameDescending=!nameDescending;else nameCommandUsed=true;await saveBoardNameDescending(nameDescending)}
      const items=createLayout(mode as Exclude<BoardLayoutMode,'custom'>);viewport.value={x:0,y:0,scale:1};await persistAll(items,current);await saveBoardViewport(viewport.value);await setMode(mode as BoardLayoutMode);await saveProfile(mode as BoardLayoutMode)
    }
    phase.value=online.value?'ready':'offline-ready'
    if(showNotice){notice.value=layoutNotice(mode);window.setTimeout(()=>notice.value='',1800)}
  }catch(e){detail.value=safeMessage(e);phase.value=online.value?'ready':'offline-ready'}
  finally{arranging=false}
}
async function arrange(showNotice=true){await applyLayoutCommand('date',showNotice)}

async function front(id:string){
  const items=boardLayoutRepository.bringToFront(placementList(),id);placements.value=Object.fromEntries(items.map(x=>[x.noteId,x]))
  await queuePlacementSnapshot()
  if(activeLayoutMode.value==='custom')await saveProfile('custom')
}
function trashElement(){return document.getElementById('mvsticky-trash-target')}
function trashHit(x:number,y:number){const element=trashElement();if(!element)return false;const rect=element.getBoundingClientRect();return x>=rect.left-10&&x<=rect.right+10&&y>=rect.top-10&&y<=rect.bottom+10}
function emitTrashState(hover:boolean,busy=false){window.dispatchEvent(new CustomEvent('mvsticky-trash-state',{detail:{hover,busy}}))}
function clearLongPress(){window.clearTimeout(longPressTimer);longPressTimer=0}
function openContextMenu(id:string){clearLongPress();drag=null;suppressTapUntil=Date.now()+700;selected.value=id;contextNoteId.value=id;shareStatus.value='';navigator.vibrate?.(28)}
function closeContextMenu(){contextNoteId.value='';shareStatus.value=''}
function down(e:PointerEvent,id:string){const p=placements.value[id];if(!p||p.pinned||trashingIds.value.has(id)||contextNoteId.value)return;void front(id);drag={id,dx:e.clientX-p.x,dy:e.clientY-p.y,startX:e.clientX,startY:e.clientY,startedAt:Date.now(),moved:false};clearLongPress();longPressTimer=window.setTimeout(()=>openContextMenu(id),620);(e.currentTarget as HTMLElement).setPointerCapture(e.pointerId)}
function move(e:PointerEvent){if(!drag)return;const dx=e.clientX-drag.startX,dy=e.clientY-drag.startY,distance=Math.hypot(dx,dy);if(swipe?.consumed){drag=null;return}if(distance>8){drag.moved=true;clearLongPress();}const p=placements.value[drag.id],size=boardSize();if(drag.moved&&Date.now()-lastPageShift>550){if(e.clientX<26&&currentPage.value>0){currentPage.value--;p.page=currentPage.value;lastPageShift=Date.now();drag.dx=e.clientX-p.x}else if(e.clientX>size.width-26&&currentPage.value<pageCount.value-1){currentPage.value++;p.page=currentPage.value;lastPageShift=Date.now();drag.dx=e.clientX-p.x}}p.x=Math.max(4,Math.min(size.width-154,e.clientX-drag.dx));p.y=Math.max(4,Math.min(size.height-285,e.clientY-drag.dy));p.page=currentPage.value;p.viewportWidth=size.width;p.viewportHeight=size.height;emitTrashState(drag.moved&&trashHit(e.clientX,e.clientY))}
function noteElement(noteId:string){return [...document.querySelectorAll<HTMLElement>('[data-note-id]')].find(x=>x.dataset.noteId===noteId)}
async function moveToTrash(noteId:string){
 const note=allNotes.value.find(x=>x.NoteId===noteId);if(!note)return
 const target=trashElement()?.getBoundingClientRect(),source=noteElement(noteId)?.getBoundingClientRect()
 trashMotion.value={...trashMotion.value,[noteId]:{dx:target&&source?target.left+target.width/2-(source.left+source.width/2):0,dy:target&&source?target.top+target.height/2-(source.top+source.height/2):120}}
 trashingIds.value=new Set([...trashingIds.value,noteId]);emitTrashState(true,true)
 await new Promise(resolve=>window.setTimeout(resolve,260))
 const next={...placements.value};delete next[noteId];placements.value=next
 trashingIds.value=new Set([...trashingIds.value].filter(x=>x!==noteId));emitTrashState(false,false)
 if(note.sampleExternal){externalSampleNotes.value=await removeInstalledSampleReferenceNote(noteId);notice.value='サンプル付箋を端末から削除しました'}
 else if(note.localOnly){void localNotes.remove(noteId.replace(/^local:/,'')).catch(e=>{notice.value='端末内付箋の削除に失敗しました';detail.value=safeMessage(e)})}
 else{
  notes.hideFromBoard(noteId)
  void boardLayoutRepository.remove(noteId).catch(()=>{})
  void (async()=>{try{if(!auth.authenticated)await auth.ensureConnected(false);await cloudTrash.moveNoteToTrash(note);await notes.removeFromBoard(noteId)}catch(e){notice.value='ゴミ箱への同期に失敗しました。右上の更新から再試行できます';detail.value=safeMessage(e);window.setTimeout(()=>notice.value='',2800)}})()
 }
}
async function trashContextNote(){
 const noteId=contextNoteId.value
 if(!noteId)return
 closeContextMenu()
 await new Promise(resolve=>window.setTimeout(resolve,80))
 await moveToTrash(noteId)
}
async function up(e?:PointerEvent){clearLongPress();if(!drag)return;const d=drag;drag=null;emitTrashState(false);if(d.moved&&e&&trashHit(e.clientX,e.clientY)){suppressTapUntil=Date.now()+600;await moveToTrash(d.id);return}if(d.moved){suppressTapUntil=Date.now()+400;try{await withTimeout(queuePlacementSnapshot(),3000,'配置保存');await setMode('custom');await saveProfile('custom')}catch(error){detail.value=safeMessage(error)}}}

function isGestureControl(target:EventTarget|null){return target instanceof Element&&!!target.closest('button,a,input,textarea,select,[role=button],.note-longpress-menu')}
function boardPointerDown(e:PointerEvent){
 if(isGestureControl(e.target))return
 swipe={x:e.clientX,y:e.clientY,time:Date.now(),pointerId:e.pointerId,consumed:false}
}
function boardPointerMove(e:PointerEvent){
 const start=swipe
 if(!start||start.pointerId!==e.pointerId||start.consumed)return
 const dx=e.clientX-start.x,dy=e.clientY-start.y
 if(Date.now()-start.time>900||Math.abs(dx)<48||Math.abs(dx)<=Math.abs(dy)*1.2)return
 start.consumed=true
 clearLongPress();drag=null;suppressTapUntil=Date.now()+650;emitTrashState(false)
 currentPage.value=Math.max(0,Math.min(pageCount.value-1,currentPage.value+(dx<0?1:-1)))
 cacheBoardPage(currentPage.value)
 e.preventDefault();e.stopPropagation()
}
function boardPointerUp(e:PointerEvent){
 const wasConsumed=swipe?.pointerId===e.pointerId&&swipe.consumed
 if(swipe?.pointerId===e.pointerId)swipe=null
 if(wasConsumed){e.preventDefault();e.stopPropagation();return}
 if(drag)void up(e)
}
function boardPointerCancel(e:PointerEvent){if(swipe?.pointerId===e.pointerId)swipe=null;void up(e)}
function goPage(page:number){currentPage.value=Math.max(0,Math.min(pageCount.value-1,page));cacheBoardPage(currentPage.value)}

async function createShareForContext(){
 const note=allNotes.value.find(n=>n.NoteId===contextNoteId.value);if(!note)throw new Error('付箋が見つかりません。')
 if(note.sampleExternal)throw new Error('外部サンプル付箋は共有コピーの対象外です。')
 if(note.localOnly)throw new Error('端末内付箋はDrive送信完了後に共有できます。')
 if(!auth.authenticated)await auth.ensureConnected(true)
 return await noteShare.create(note)
}
async function copySharedLink(){if(shareBusy.value)return;if(!window.confirm('共有リンクを作成するため、Driveの「MvSticky Shared」に公開用コピーを作成します。続行しますか？')){shareStatus.value='共有リンクの作成をキャンセルしました';return}shareBusy.value=true;shareStatus.value='共有コピーを作成中…';try{const result=await createShareForContext();if(navigator.clipboard?.writeText)await navigator.clipboard.writeText(result.url);else if(navigator.share)await navigator.share({title:result.name,url:result.url});else throw new Error('この端末では共有URLをコピーできません。');shareStatus.value='共有URLをコピーしました'}catch(e){shareStatus.value=safeMessage(e)}finally{shareBusy.value=false}}
async function mailSharedLink(){await shareContextVisual('gmail')}

function externalMediaForNote(note:BoardNote){const reference=note.Media.find(m=>m.ExternalSource);if(!reference?.ExternalSource)return null;return{title:note.Title,type:reference.Category==='Video'?'video':reference.Category==='Audio'?'audio':'file',url:reference.ExternalSource.url,source:'github-release',provider:'github-release',version:reference.ExternalSource.version,releaseTag:reference.ExternalSource.releaseTag,sha256:reference.ExternalSource.sha256,downloadMode:'stream',fileName:reference.RelativePath,mimeType:reference.MimeType,sizeBytes:reference.SizeBytes} as SamplePackMedia}
function openExternalSample(note:BoardNote){const media=externalMediaForNote(note);if(!media){notice.value='外部サンプルURLがありません';return}externalViewerMedia.value=media}
function closeExternalSample(){externalViewerMedia.value=null}
function closeLocalVideo(){if(localVideoUrl.value)URL.revokeObjectURL(localVideoUrl.value);localVideoUrl.value='';localVideoTitle.value=''}
function closeLocalText(){localTextNote.value=null}
function openLocalText(note:BoardNote){localTextNote.value=note}
function closeLocalImage(){if(localImageUrl.value)URL.revokeObjectURL(localImageUrl.value);localImageUrl.value='';localImageTitle.value=''}
function openLocalImage(note:BoardNote){const local=localNotes.notes.find(x=>`local:${x.localNoteId}`===note.NoteId);const blob=local?.attachments.find(a=>a.type.startsWith('image/'))?.blob;if(!blob){notice.value='端末内写真を開けませんでした';window.setTimeout(()=>notice.value='',2200);return}closeLocalImage();localImageUrl.value=URL.createObjectURL(blob);localImageTitle.value=local?.title||'端末内写真'}
function openLocalVideo(note:BoardNote){const local=localNotes.notes.find(x=>`local:${x.localNoteId}`===note.NoteId);const blob=local?.attachments.find(a=>a.type.startsWith('video/'))?.blob;if(!blob){notice.value='端末内動画を開けませんでした';window.setTimeout(()=>notice.value='',2200);return}closeLocalVideo();localVideoUrl.value=URL.createObjectURL(blob);localVideoTitle.value=local?.title||'端末内動画'}
function contextMenuNote(){return allNotes.value.find(n=>n.NoteId===contextNoteId.value)}
function contextLocalNote(){return localNotes.notes.find(x=>`local:${x.localNoteId}`===contextNoteId.value)}
async function shareContextVisual(target:'keep'|'gmail'){const local=contextLocalNote(),cloud=contextMenuNote();if(!local&&!cloud)return;shareBusy.value=true;shareStatus.value=target==='keep'?'Keep共有を開いています…':'共有シートを開いています…';try{if(local)await shareLocalNoteVisual(local,target);else if(cloud)await shareCloudNoteVisual(cloud,target,(path:string)=>notes.loadMedia(path,undefined,{userInitiated:true}));shareStatus.value='共有画面を開きました'}catch(e){shareStatus.value=safeMessage(e)}finally{shareBusy.value=false}}
function editContextNote(){const n=contextMenuNote();if(!n)return;closeContextMenu();preserveBoardForReturn();if(n.localOnly){void router.push(`/local-edit/${encodeURIComponent(n.NoteId.slice(6))}`);return}void router.push(`/detail/${encodeURIComponent(n.NoteId)}`)}
function toPrintSource(n:BoardNote,index:number):PrintSource{const local=n.localOnly?localNotes.notes.find(x=>`local:${x.localNoteId}`===n.NoteId):undefined;return{id:n.NoteId,title:n.Title||'無題',body:n.Text||'',createdAt:n.CreatedAt||'',updatedAt:n.UpdatedAt||'',color:n.Color||'#fff',classification:n.SourceKind||'',sequence:index+1,shortCode:n.NoteId.replace(/^local:/,'').slice(0,12),cloud:n.localOnly?undefined:n,local}}
const labelPrintSources=computed(()=>visible.value.filter(n=>!n.sampleExternal).map(toPrintSource))
function openLabelPrint(){const n=contextMenuNote();if(!n||n.sampleExternal)return;labelPrintInitialId.value=n.NoteId;labelPrintOpen.value=true;closeContextMenu()}
async function loadLabelImage(source:PrintSource,kind:'preview'|'composite'|'attachment'){if(source.local){if(kind==='composite')return await renderLocalNote(source.local);if(kind==='preview')return source.local.preview??await renderLocalNote(source.local);return source.local.attachments.find(a=>a.type.startsWith('image/'))?.blob??null}const note=source.cloud;if(!note)return null;const load=async(path:string)=>(await notes.loadMedia(path,undefined,{userInitiated:true}));if(kind==='composite'){try{return await renderCloudNoteVisual(note,load)}catch{return null}}if(kind==='preview'){const previewPath=note.Preview?.LargePath||note.Preview?.SmallPath;if(previewPath){try{const large=previewPath===note.Preview?.LargePath,objectUrl=await notes.reader.resolvePreview(previewPath,notes.previewsRootId,{driveFileId:large?note.Preview?.LargeDriveFileId:note.Preview?.SmallDriveFileId,modifiedTime:large?note.Preview?.LargeModifiedTimeUtc:note.Preview?.SmallModifiedTimeUtc,md5Checksum:large?note.Preview?.LargeMd5Checksum:note.Preview?.SmallMd5Checksum,revision:note.Preview?.PreviewRevision,generatedAtUtc:note.Preview?.GeneratedAtUtc});try{return await(await fetch(objectUrl)).blob()}finally{URL.revokeObjectURL(objectUrl)}}catch{}}try{return await renderCloudNoteVisual(note,load)}catch{return null}}const path=note.Media.find(m=>m.Category==='Image'||m.MimeType?.startsWith('image/'))?.RelativePath;if(!path)return null;try{return(await load(path)).blob}catch{return null}}

function tap(noteId:string){if(contextNoteId.value||Date.now()<suppressTapUntil)return;clearTimeout(clickTimer);clickTimer=window.setTimeout(async()=>{selected.value=noteId;await front(noteId);const n=allNotes.value.find(x=>x.NoteId===noteId);if(!n)return;const kind=mainNoteKind(n);if(n.sampleExternal){openExternalSample(n);return}if(kind==='audio'){if(n.localOnly){const local=localNotes.notes.find(x=>`local:${x.localNoteId}`===n.NoteId);await player.toggleLocalNote(n,(local?.attachments??[]).filter(a=>a.type.startsWith('audio/')).map(a=>({name:a.name,type:a.type,blob:a.blob})))}else await player.toggleNote(n);return}if(kind==='video'&&n.localOnly){openLocalVideo(n);return}if((kind==='image'||kind==='text')&&n.localOnly){preserveBoardForReturn();await router.push(`/local-edit/${encodeURIComponent(n.NoteId.slice(6))}`);return}preserveBoardForReturn();if(kind==='image'&&!n.localOnly){await router.push(`/detail/${encodeURIComponent(noteId)}?image=1`);return}if(kind==='video'&&!n.localOnly){await router.push(`/detail/${encodeURIComponent(noteId)}?play=video`);return}await router.push(`/detail/${encodeURIComponent(noteId)}`)},220)}
function preserveBoardForReturn(){sessionStorage.setItem('mvsticky.skip-next-board-sync','1');sessionStorage.setItem('mvsticky.board-return-page',String(currentPage.value))}
function openDetail(noteId:string){clearTimeout(clickTimer);preserveBoardForReturn();void front(noteId);router.push(`/detail/${encodeURIComponent(noteId)}`)}
function playVideo(noteId:string){clearTimeout(clickTimer);const note=allNotes.value.find(n=>n.NoteId===noteId);if(note?.sampleExternal){openExternalSample(note);return}preserveBoardForReturn();void front(noteId);router.push(`/detail/${encodeURIComponent(noteId)}?play=video`)}
function dbl(noteId:string){if(Date.now()<suppressTapUntil)return;clearTimeout(clickTimer);preserveBoardForReturn();void front(noteId);void saveSessionState({mode:'flip',selectedNoteId:noteId,volume:player.volume});router.push(`/flip/${noteId}`)}
function onWheel(e:WheelEvent){if(!e.ctrlKey)return;e.preventDefault();viewport.value.scale=Math.max(.6,Math.min(1.8,viewport.value.scale+(e.deltaY<0?.08:-.08)));void saveBoardViewport(viewport.value);if(activeLayoutMode.value==='custom')void saveProfile('custom')}

async function restoreLayout(expected:number){
  phase.value='validating-layout';message.value='付箋の配置を確認しています…';const size=boardSize(),valid=new Set(allNotes.value.map(n=>n.NoteId));let raw:BoardPlacement[]=[]
  try{raw=await withTimeout(boardLayoutRepository.load(),3000,'配置情報読込')}catch(e){detail.value=safeMessage(e)}if(expected!==generation||destroyed)return
  if(!raw.length){const profile=await loadBoardLayoutProfile(activeLayoutMode.value);raw=profile?.placements??[]}
  const usable=raw.filter(p=>valid.has(p.noteId)&&boardLayoutRepository.isValid(p)).map(p=>boardLayoutRepository.adapt(p,size.width,size.height));for(const p of raw.filter(p=>!valid.has(p.noteId)))void boardLayoutRepository.remove(p.noteId)
  let result:BoardPlacement[];const collapsed=boardLayoutRepository.isCollapsed(usable,size.width,size.height)
  if(collapsed||usable.length!==allNotes.value.length){if(raw.length)void backupPlacements(raw);const existing=new Map(usable.map(p=>[p.noteId,p]));const stable=boardLayoutRepository.arrange(orderedNoteIds(activeLayoutMode.value==='custom'?'date':activeLayoutMode.value),size.width,size.height);result=stable.map(p=>existing.get(p.noteId)??p);if(boardLayoutRepository.isCollapsed(result,size.width,size.height))result=stable}else result=usable
  result=boardLayoutRepository.normalize(result);placements.value=Object.fromEntries(result.map(x=>[x.noteId,{...x,page:Math.max(0,Math.floor(x.page??0))}]));currentPage.value=Math.min(currentPage.value,Math.max(0,pageCount.value-1));phase.value='rendering'
  phase.value=online.value?'ready':'offline-ready'
  void persistAll(result,expected).then(()=>saveProfile(activeLayoutMode.value)).catch(e=>{detail.value=safeMessage(e)})
}

function showDiff(before:BoardNote[],after:BoardNote[]){
 const oldMap=new Map(before.map(n=>[n.NoteId,n])),newMap=new Map(after.map(n=>[n.NoteId,n]))
 const added=after.filter(n=>!oldMap.has(n.NoteId)).map(n=>n.NoteId)
 const updated=after.filter(n=>oldMap.has(n.NoteId)&&oldMap.get(n.NoteId)?.UpdatedAt!==n.UpdatedAt).map(n=>n.NoteId)
 const removed=before.filter(n=>!newMap.has(n.NoteId)&&!n.localOnly)
 addedIds.value=new Set(added);updatedIds.value=new Set(updated);removing.value=removed
 const parts=[] as string[];if(added.length)parts.push(`${added.length}枚追加`);if(updated.length)parts.push(`${updated.length}枚更新`);if(removed.length)parts.push(`${removed.length}枚整理`)
 notice.value=parts.length?parts.join('・'):'最新です'
 window.setTimeout(()=>{addedIds.value=new Set();updatedIds.value=new Set();removing.value=[];notice.value=''},1800)
}
async function rebuildLayoutAfterCloudRefresh(expected=generation){
  const validIds=new Set(allNotes.value.map(n=>n.NoteId))
  const retained=placementList().filter(p=>validIds.has(p.noteId))
  if(activeLayoutMode.value==='custom'){
    const retainedIds=new Set(retained.map(p=>p.noteId))
    const missingIds=allNotes.value.map(n=>n.NoteId).filter(id=>!retainedIds.has(id))
    const arranged=boardLayoutRepository.arrange([...retained.map(p=>p.noteId),...missingIds],boardSize().width,boardSize().height)
    const arrangedById=new Map(arranged.map(p=>[p.noteId,p]))
    const result=[...retained,...missingIds.map(id=>arrangedById.get(id)).filter((p):p is BoardPlacement=>!!p)]
    await persistAll(boardLayoutRepository.normalize(result),expected)
    await saveProfile('custom')
    return
  }
  const mode=activeLayoutMode.value as Exclude<BoardLayoutMode,'custom'>
  const result=createLayout(mode)
  viewport.value={x:0,y:0,scale:1}
  await persistAll(result,expected)
  await saveBoardViewport(viewport.value)
  await saveProfile(mode)
}
async function refreshDriveWithDiff(){const before=[...allNotes.value],beforeRevision=new Map(before.map(n=>[n.NoteId,n.Preview?.PreviewRevision||n.Preview?.SmallMd5Checksum||n.Preview?.SmallModifiedTimeUtc||n.Preview?.GeneratedAtUtc||'']));try{await withTimeout(notes.refresh(),15000,'ドライブ取得');const after=[...allNotes.value];showDiff(before,after);await rebuildLayoutAfterCloudRefresh();const changedNotes=after.filter(n=>!before.some(o=>o.NoteId===n.NoteId&&o.UpdatedAt===n.UpdatedAt)).length;const changedPreviews=after.filter(n=>beforeRevision.has(n.NoteId)&&beforeRevision.get(n.NoteId)!==(n.Preview?.PreviewRevision||n.Preview?.SmallMd5Checksum||n.Preview?.SmallModifiedTimeUtc||n.Preview?.GeneratedAtUtc||'')).length;notice.value=changedNotes||changedPreviews?`付箋${changedNotes}件、サムネイル${changedPreviews}件を更新しました`:'付箋は最新です';window.setTimeout(()=>notice.value='',2200)}catch(e){notice.value='サムネイル更新失敗。保存済み画像を表示しています';detail.value=safeMessage(e);window.setTimeout(()=>notice.value='',3200)}}

let localUploadRunning=false
async function uploadOneLocal(note:LocalNote){
  if(note.syncState==='sending')return
  note.syncState='sending';note.error='';await localNotes.update(note)
  try{
    if(!auth.authenticated)await auth.ensureConnected(false)
    if(!auth.authenticated||!navigator.onLine)throw new Error('Drive接続待ち')
    const writer=new MobileCloudWriter(()=>auth.accessToken)
    if(!note.driveNoteId){note.driveNoteId=crypto.randomUUID();await localNotes.update(note)}
    const files=note.attachments.map(a=>new File([a.blob],a.name,{type:a.type,lastModified:Date.parse(a.updatedAt)||Date.now()}))
    const uploaded=await writer.send({title:note.title,text:note.body,files,noteId:note.driveNoteId,sourceKind:note.kind,overlays:note.overlayItems??[]})
    const localPlacementId=`local:${note.localNoteId}`
    await notes.acceptUploaded(uploaded,files,note.overlayItems??[])
    await localNotes.remove(note.localNoteId)
    if(placements.value[localPlacementId]){
      const next={...placements.value};delete next[localPlacementId];placements.value=next
      await boardLayoutRepository.remove(localPlacementId).catch(()=>{})
    }
    await rebuildLayoutAfterCloudRefresh()
  }catch(e){note.syncState='send-failed';note.error=safeMessage(e);await localNotes.update(note)}
}
async function syncPendingLocalNotes(){
  if(localUploadRunning||!navigator.onLine||!localNotes.notes.some(n=>n.syncState!=='synced'))return
  localUploadRunning=true
  try{
    for(const note of [...localNotes.notes]){if(note.syncState==='synced')continue;await uploadOneLocal(note)}
    // 送信完了後も画面全体の再取得・再整列は行わない。現在表示を維持する。
  }finally{localUploadRunning=false;sessionStorage.removeItem('mvsticky.local-upload-pending')}
}
function localUploadRequested(){void syncPendingLocalNotes()}
async function uploadContextLocalNote(){const note=localNotes.notes.find(x=>`local:${x.localNoteId}`===contextNoteId.value);if(!note)return;closeContextMenu();await uploadOneLocal(note)}
async function syncContextNoteToDrive(){
 const target=contextMenuNote();if(!target||shareBusy.value)return
 if(target.sampleExternal){shareStatus.value='外部サンプル参照はDrive同期できません。';return}
 shareBusy.value=true;shareStatus.value='ドライブと同期しています…'
 try{
  if(target.localOnly){const local=localNotes.notes.find(x=>`local:${x.localNoteId}`===target.NoteId);if(!local)throw new Error('Local保存データが見つかりません。');await uploadOneLocal(local);closeContextMenu();return}
  if(!auth.authenticated)await auth.ensureConnected(true)
  const writer=new MobileCloudWriter(()=>auth.accessToken)
  const updated=await writer.syncExistingNote(target,p=>{shareStatus.value=`${p.stage}${p.fileName?` / ${p.fileName}`:''}`})
  await notes.acceptUploaded(updated)
  shareStatus.value='この付箋とmanifestをDriveへ同期しました。'
 }catch(e){shareStatus.value=safeMessage(e)}finally{shareBusy.value=false}
}

function recordSampleFailure(stage:string,error:unknown,url=''){
  const raw=error instanceof Error?`${error.name}: ${error.message}`:String(error??'')
  const archiveError=error instanceof SamplePackImportError?{fileName:error.fileName,...error.detail}:{};const entry={time:new Date().toISOString(),stage,url,online:navigator.onLine,userAgent:navigator.userAgent,error:raw,...archiveError}
  console.error('[MvSticky Sample]',entry,error)
  sampleFailureDetail.value=JSON.stringify(entry,null,2)
  sampleDiagnosticsCopied.value=false
  try{localStorage.setItem('mvsticky.sample.last-error',JSON.stringify(entry))}catch{}
}
async function copySampleDiagnostics(){
  const text=sampleFailureDetail.value||localStorage.getItem('mvsticky.sample.last-error')||''
  if(!text)return
  try{await navigator.clipboard.writeText(text);sampleDiagnosticsCopied.value=true}
  catch{sampleDiagnosticsCopied.value=false}
}
function friendlySampleConnectionError(error:unknown){
  const raw=error instanceof Error?error.message:String(error??'')
  if(!navigator.onLine)return t('通信できません。','No network connection.')
  if(/failed to fetch|networkerror|load failed|fetch/i.test(raw))return t('サンプルを取得できませんでした。再試行してください。','Could not download the samples. Please retry.')
  return t('サンプルを取得できませんでした。再試行してください。','Could not download the samples. Please retry.')
}
async function prepareSamplePack(force=false){
  if(samplePack.value&&!force)return true
  if(force)samplePack.value=null
  try{samplePack.value=await loadSamplePack(DEFAULT_SAMPLE_PACK_URL);sampleError.value='';sampleProgress.value='';return true}
  catch(error){recordSampleFailure('sample-pack',error,DEFAULT_SAMPLE_PACK_URL);sampleError.value=friendlySampleConnectionError(error);return false}
}
async function reconnectFirstUse(){
  if(sampleConnecting.value||sampleImporting.value)return
  sampleConnecting.value=true;sampleError.value='';sampleProgress.value=t('接続を確認しています…','Checking connection...');samplePercent.value=0
  try{
    if(auth.saved&&!auth.authenticated)await auth.ensureConnected(true).catch(()=>false)
    await prepareSamplePack(true)
  }finally{sampleConnecting.value=false;sampleProgress.value=''}
}
function firstWatchableSample(){return samplePack.value?.notes.flatMap(note=>note.media??[]).find(media=>media.type==='video')??samplePack.value?.notes.flatMap(note=>note.media??[]).find(media=>media.type==='audio')??null}
async function watchSample(){
  if(!samplePack.value)await prepareSamplePack()
  const media=firstWatchableSample();if(!media){sampleError.value='再生できるサンプルメディアがありません。';return}
  externalViewerMedia.value=media
}
async function addSampleReferenceNotes(){
  if(sampleImporting.value||driveResetting.value)return
  sampleImporting.value=true;sampleError.value='';samplePercent.value=10;sampleProgress.value='外部メディア参照を端末へ追加しています'
  try{
    if(!samplePack.value)await prepareSamplePack();if(!samplePack.value)throw new Error('サンプル定義を取得できませんでした。')
    externalSampleNotes.value=await installSampleReferenceNotes(samplePack.value);samplePercent.value=100;sampleImported.value=true
    await rebuildLayoutAfterCloudRefresh();phase.value='ready';notice.value=`サンプル付箋${externalSampleNotes.value.length}件を端末へ追加しました。動画本体はDriveへ保存していません。`
    window.setTimeout(()=>notice.value='',2800)
  }catch(error){sampleError.value=error instanceof Error?error.message:String(error)}finally{sampleImporting.value=false}
}

function startSampleDownload(){
  if(!online.value){sampleError.value=t('オンラインでお試しください','Please go online first');return}
  startSamplePackDownload(SAMPLE_PACK_DOWNLOAD_URL)
  sampleDownloadStarted.value=true
}
function chooseDownloadedSamplePack(){samplePackFileInput.value?.click()}
async function importDownloadedSamplePack(event:Event){
  const input=event.target as HTMLInputElement
  const file=input.files?.[0]
  input.value=''
  if(!file)return
  if(localNotes.notes.some(n=>n.importedFromArchive&&n.samplePackId===DEFAULT_SAMPLE_PACK_ID&&n.samplePackVersion==='1.0.0')){
    const reinstall=confirm(t('このパックは取り込み済みです。入れ直しますか？','This pack is already imported. Reinstall it?'))
    if(!reinstall)return
  }
  sampleImporting.value=true;sampleImportStartedAt.value=Date.now();sampleEstimatedFinishAt.value=sampleImportStartedAt.value+7*60*1000;sampleError.value='';samplePercent.value=0;sampleProgress.value=t('パックを確認しています','Checking pack')
  try{
    const estimate=await navigator.storage?.estimate?.()
    if(estimate?.quota&&estimate.usage&&(estimate.quota - estimate.usage)<500*1024*1024)throw new Error(t('空き容量が不足しています','Not enough storage space'))
    await navigator.storage?.persist?.().catch(()=>false)
    const result=await importSamplePackArchive(file,p=>{sampleProgress.value=t(p.stage,p.stage);samplePercent.value=Math.max(0,Math.min(100,p.percent));updateSampleEstimate(samplePercent.value)},(kind,title,text,files,metadata:ArchiveImportedMetadata)=>localNotes.create(kind,title,text,files,metadata),id=>localNotes.remove(id))
    await rebuildLayoutAfterCloudRefresh();phase.value='ready';sampleImported.value=true
    const first=`local:${result.created[0]??''}`
    const place=placements.value[first]
    if(place){currentPage.value=Math.max(0,place.page??0);selected.value=first}
    notice.value=t('取り込みが完了しました','Import complete')
    window.setTimeout(()=>notice.value='',2200)
  }catch(error){recordSampleFailure(error instanceof SamplePackImportError?error.stage:'import-sample-pack',error,file.name);sampleError.value=t('パックを開けませんでした','Could not open the pack');sampleProgress.value=t('もう一度ファイルを選んでください','Choose the file again')}
  finally{sampleImporting.value=false;sampleImportStartedAt.value=0;sampleEstimatedFinishAt.value=0}
}
async function cancelSamplePrompt(){
  if(sampleImporting.value)return
  await localNotes.create('text','付箋の貼り方','「＋」をクリックすることで追加できます',[])
  await rebuildLayoutAfterCloudRefresh();phase.value='ready'
}
function focusRequestedNote(){
 const noteId=sessionStorage.getItem('mvsticky.focus-note-id')||''
 if(!noteId)return
 const placement=placements.value[noteId]
 if(!placement)return
 currentPage.value=Math.max(0,placement.page??0);cacheBoardPage(currentPage.value);selected.value=noteId
 sessionStorage.removeItem('mvsticky.focus-note-id')
}
function explainDriveCopy(){
  const bytes=sampleSummary.value.mediaSizeText
  sampleError.value=`動画を自分のDriveへコピーすると約${bytes}のDownload＋Uploadが発生します。モバイル版ではメモリ保護のため無効です。PC版SamplePackManagerから実行してください。`
}
async function initializeDriveFromBoard(){
  if(sampleImporting.value||driveResetting.value)return
  if(!navigator.onLine){sampleError.value='オフラインではDriveを初期化できません。オンラインにしてから実行してください。';return}
  if(!isWebClientConfigured()){sampleError.value='PWA用Client IDが設定されていません。';return}
  const first=confirm('現在ログイン中のGoogleアカウントのMvSticky Driveデータを初期化します。\n\nDrive上の付箋、サンプル、添付、ゴミ箱、manifestを初期化対象にします。PCローカルの付箋データは削除しません。実行しますか？')
  if(!first)return
  const second=confirm('本当にDriveを初期化しますか？\n\n初期化後は空の状態になり、必要ならサンプルをもう一度取り込めます。')
  if(!second)return
  driveResetting.value=true;sampleError.value='';samplePercent.value=0;sampleProgress.value='Google Driveへ接続しています'
  try{
    await auth.ensureConnected(true)
    const result=await notes.initializeDriveData(p=>{samplePercent.value=p.percent;sampleProgress.value=p.stage})
    await clearPlacementsOnly().catch(()=>{});await clearInstalledSampleReferenceNotes().catch(()=>{});externalSampleNotes.value=[]
    placements.value={};selected.value='';contextNoteId.value='';sampleImported.value=false;samplePercent.value=100
    phase.value='ready';notice.value=`Driveを初期化しました（退避 ${result.trashedRoots}件）`;sampleProgress.value='Driveを初期化しました。サンプルを再取り込みできます。'
    window.setTimeout(()=>notice.value='',2400)
  }catch(error){sampleError.value=error instanceof Error?error.message:String(error)}
  finally{driveResetting.value=false}
}

// Driveの自動監視は行わない。同期は更新操作・設定・アプリ更新時だけ実行する。

async function initialize(){
 const current=++generation;phase.value='initializing';message.value='起動しています…';detail.value=''
 try{
  activeLayoutMode.value=await loadBoardLayoutMode();dateDescending=await loadBoardDateDescending();nameDescending=await loadBoardNameDescending()
  await withTimeout(saveSessionState({mode:'board',volume:player.volume}),1500,'状態保存').catch(()=>{});auth.clearExpired();phase.value='loading-cache';message.value='保存済み付箋を読み込んでいます…'
  await Promise.allSettled([withTimeout(notes.loadCache(),3500,'付箋キャッシュ読込'),withTimeout(localNotes.load(),2500,'ローカル付箋読込'),withTimeout(loadInstalledSampleReferenceNotes().then(value=>{externalSampleNotes.value=value}),1500,'外部サンプル参照読込')]).then(results=>{for(const r of results)if(r.status==='rejected')detail.value=safeMessage(r.reason)});if(current!==generation||destroyed)return
  // Local・取り込み・内部キャッシュの全てが空の場合だけ、Driveを最後の取得元として参照する。
  if(!allNotes.value.length&&navigator.onLine&&auth.authenticated){phase.value='loading-drive';message.value='ドライブの付箋を確認しています…';await withTimeout(notes.refresh(),15000,'ドライブ取得').catch(e=>{detail.value=safeMessage(e)})}
  const skipDriveSync=sessionStorage.getItem('mvsticky.skip-next-board-sync')==='1'
  const returnPage=Number(sessionStorage.getItem('mvsticky.board-return-page')||'0')
  if(skipDriveSync){sessionStorage.removeItem('mvsticky.skip-next-board-sync');sessionStorage.removeItem('mvsticky.board-return-page')}
  if(allNotes.value.length){placements.value=Object.fromEntries(createLayout('date').map(x=>[x.noteId,x]));phase.value='rendering';message.value=''}
  else{phase.value=online.value?'ready':'offline-ready';message.value=online.value?'保存済み付箋がありません':'オフラインで保存済み付箋がありません';void prepareSamplePack()}
   viewport.value=await withTimeout(loadBoardViewport(),1500,'表示位置読込').catch(()=>({x:0,y:0,scale:1}));await restoreLayout(current);if(skipDriveSync)currentPage.value=Math.max(0,Math.min(pageCount.value-1,returnPage));focusRequestedNote()
  const pending=sessionStorage.getItem('mvsticky.layout.command') as LayoutCommand|null;if(pending&&['date','name','random','custom'].includes(pending)){sessionStorage.removeItem('mvsticky.layout.command');await applyLayoutCommand(pending)}
 }catch(e){detail.value=safeMessage(e);if(allNotes.value.length){placements.value=Object.fromEntries(createLayout('date').map(x=>[x.noteId,x]));phase.value=online.value?'ready':'offline-ready';message.value='初期配置で表示しました'}else{phase.value='error';message.value='付箋を表示できませんでした'}}
}
async function connect(){connectError.value='';try{await auth.ensureConnected(true);await refreshDriveWithDiff();await initialize()}catch(e){connectError.value=auth.error||notes.error||safeMessage(e);phase.value='reconnect-required'}}
async function syncAndArrange(){if(arranging)return;connectError.value='';try{if(online.value){if(!auth.authenticated)await auth.ensureConnected(true);phase.value='loading-drive';message.value='ドライブを同期しています…';await refreshDriveWithDiff()}await applyLayoutCommand(activeLayoutMode.value,false);notice.value=online.value?'同期して配置を復元しました':'配置を復元しました';window.setTimeout(()=>notice.value='',1800)}catch(e){connectError.value=auth.error||notes.error||safeMessage(e);notice.value=connectError.value||'ドライブを同期できませんでした。';window.setTimeout(()=>notice.value='',2400);phase.value=online.value?'ready':'offline-ready'}}
function retry(){void initialize()}
function layoutCommand(e:Event){const mode=(e as CustomEvent<{mode?:LayoutCommand}>).detail?.mode;if(mode&&['date','name','random','custom'].includes(mode)){sessionStorage.removeItem('mvsticky.layout.command');void applyLayoutCommand(mode)}}
const onlineHandler=()=>{online.value=true},offlineHandler=()=>{online.value=false;backgroundDriveStatus.value=''}

watch(()=>allNotes.value.map(n=>n.NoteId).join('|'),()=>{
  const validIds=new Set(allNotes.value.map(n=>n.NoteId))
  const staleIds=placementList().filter(p=>!validIds.has(p.noteId)).map(p=>p.noteId)
  const missing=allNotes.value.filter(n=>!placements.value[n.NoteId])
  if(!staleIds.length&&!missing.length)return
  const next={...placements.value}
  for(const id of staleIds){delete next[id];void boardLayoutRepository.remove(id)}
  placements.value=next
  if(activeLayoutMode.value!=='custom'){
    void rebuildLayoutAfterCloudRefresh()
    return
  }
  const existingIds=placementList().filter(p=>validIds.has(p.noteId)).sort((a,b)=>(a.page??0)-(b.page??0)||a.y-b.y||a.x-b.x||a.zIndex-b.zIndex).map(p=>p.noteId)
  const missingIds=missing.map(n=>n.NoteId)
  const arranged=boardLayoutRepository.arrange([...existingIds,...missingIds],boardSize().width,boardSize().height)
  const arrangedById=new Map(arranged.map(p=>[p.noteId,p]))
  const customNext={...placements.value}
  for(const id of missingIds){const placement=arrangedById.get(id);if(placement)customNext[id]=placement}
  placements.value=customNext
  phase.value=online.value?'ready':'offline-ready'
   focusRequestedNote()
  void queuePlacementSnapshot()
})

watch(currentPage,page=>cacheBoardPage(page),{immediate:true})
watch(pageCount,total=>{cachedPages.value=cachedPages.value.filter(page=>page<total);cacheBoardPage(currentPage.value)})
let boardListenersAttached=false
function attachBoardListeners(){
 if(boardListenersAttached)return
 boardListenersAttached=true
 addEventListener('wheel',onWheel,{passive:false})
 addEventListener('online',onlineHandler)
 addEventListener('offline',offlineHandler)
 addEventListener('mvsticky-layout-command',layoutCommand as EventListener)
 addEventListener('mvsticky-local-upload-pending',localUploadRequested)
}
function detachBoardListeners(){
 if(!boardListenersAttached)return
 boardListenersAttached=false
 removeEventListener('wheel',onWheel)
 removeEventListener('online',onlineHandler)
 removeEventListener('offline',offlineHandler)
 removeEventListener('mvsticky-layout-command',layoutCommand as EventListener)
 removeEventListener('mvsticky-local-upload-pending',localUploadRequested)
}
function onToolbarRefresh(event:Event){const detail=(event as CustomEvent<{handled:boolean;resolve:(value?:unknown)=>void;reject:(reason?:unknown)=>void}>).detail;if(detail)detail.handled=true;void syncAndArrange().then(()=>detail?.resolve?.()).catch(error=>detail?.reject?.(error))}
onMounted(()=>{attachBoardListeners();addEventListener('mvsticky-board-toolbar-refresh',onToolbarRefresh);void initialize()})
onActivated(()=>{destroyed=false;attachBoardListeners();cacheBoardPage(currentPage.value)})
onDeactivated(()=>{detachBoardListeners();clearLongPress();emitTrashState(false,false);clearTimeout(clickTimer)})
onUnmounted(()=>{destroyed=true;++generation;removeEventListener('mvsticky-board-toolbar-refresh',onToolbarRefresh);detachBoardListeners();clearLongPress();emitTrashState(false,false);clearTimeout(clickTimer);closeLocalVideo();closeLocalImage();closeLocalText();closeExternalSample()})
</script>
<template><main class="board-page immersive-page"><div v-if="backgroundDriveStatus&&visible.length" class="drive-status-chip checking" role="status"><span class="cloud-mini">☁</span><span>{{backgroundDriveStatus}}</span><i/></div><div v-if="notice" class="floating-status" role="status">{{notice}}</div><section v-if="sampleBusy" class="board-loading-overlay sample-busy-overlay" role="status" aria-live="assertive">
  <div class="sample-progress-backdrop" :style="{'--sample-progress':`${sampleProgressPercent}%`}" aria-hidden="true"></div>
  <div class="board-loading-card sample-busy-card window-like-progress">
    <header><span>📌</span><strong>{{sampleBusyTitle}}</strong></header>
    <div class="sample-spinner-wrap"><div class="global-task-spinner sample-busy-spinner"/><b>{{sampleProgressPercent}}%</b></div>
    <p>{{sampleProgress||t('しばらくお待ちください','Please wait')}}</p>
    <p v-if="sampleEstimatedTime" class="sample-estimated-time">{{sampleEstimatedTime}}</p>
    <progress max="100" :value="sampleProgressPercent"></progress>
  </div>
</section><section v-if="ios&&!auth.authenticated&&!visible.length&&!allNotes.length&&!samplePromptAvailable" class="drive-connect-card"><h2>ドライブへ接続してください</h2><p>{{online?'付箋と添付ファイルを表示するにはGoogleアカウントへの接続が必要です':'オフラインのため保存済みデータを表示しています'}}</p><button v-if="online" class="primary" @click="connect">ドライブ接続</button><p v-if="connectError" class="error-small">{{connectError}}</p></section><div class="board-page-status" aria-label="ページ情報とOperator"><SampleMediaLauncher compact/><div v-if="renderable&&pageRangeLabel" class="board-page-range" aria-label="表示開始位置と総件数">{{pageRangeLabel}}</div><div v-if="renderable&&pageCount>1" class="board-page-indicator" aria-label="ページ位置"><button v-for="page in pageDots" :key="page" :class="{active:page===currentPage}" :aria-label="`${page+1}ページ目`" @click="goPage(page)">{{page===currentPage?'●':'○'}}</button><span>{{currentPage+1}} / {{pageCount}}</span></div></div><section v-if="renderable&&cachedVisible.length" class="board" :style="{transform:`translate3d(${viewport.x}px,${viewport.y+20}px,0) scale(${viewport.scale})`}" @pointerdown.capture="boardPointerDown" @pointermove.capture="boardPointerMove" @pointermove="move" @pointerup.capture="boardPointerUp" @pointercancel.capture="boardPointerCancel"><article v-for="n in cachedVisible" :key="n.NoteId" class="board-note" :data-note-id="n.NoteId" :class="{'board-note-page-hidden':!isCurrentBoardNote(n),selected:selected===n.NoteId,playing:player.noteId===n.NoteId&&player.playing,'note-enter':addedIds.has(n.NoteId),'note-update':updatedIds.has(n.NoteId),'note-exit':removing.some(x=>x.NoteId===n.NoteId),trashing:trashingIds.has(n.NoteId)}" :style="{transform:`translate3d(${placements[n.NoteId].x}px,${placements[n.NoteId].y}px,0) rotate(${placements[n.NoteId].rotation}deg) scale(${placements[n.NoteId].scale})`,zIndex:placements[n.NoteId].zIndex,background:n.Color||'#fff1a8','--trash-dx':`${trashMotion[n.NoteId]?.dx??0}px`,'--trash-dy':`${trashMotion[n.NoteId]?.dy??0}px`}" @pointerdown="down($event,n.NoteId)" @contextmenu.prevent="openContextMenu(n.NoteId)" @click="tap(n.NoteId)" @dblclick.prevent="dbl(n.NoteId)"><PreviewImage v-if="mainNoteKind(n)!=='text'" :small-path="n.Preview?.SmallPath" :large-path="n.Preview?.LargePath" :preview-revision="n.Preview?.PreviewRevision" :generated-at-utc="n.Preview?.GeneratedAtUtc" :small-drive-file-id="n.Preview?.SmallDriveFileId" :small-modified-time="n.Preview?.SmallModifiedTimeUtc" :small-md5-checksum="n.Preview?.SmallMd5Checksum" :large-drive-file-id="n.Preview?.LargeDriveFileId" :large-modified-time="n.Preview?.LargeModifiedTimeUtc" :large-md5-checksum="n.Preview?.LargeMd5Checksum" :fallback-media-path="thumbnailFallback(n)" :allow-remote="isCurrentBoardNote(n)" :local-blob="n.localPreviewBlob" :alt="n.Title"><div class="fallback-note"><strong>{{n.Title||'無題'}}</strong><p>{{n.Text}}</p></div></PreviewImage><i v-if="mainNoteKind(n)==='video'" class="media-film-strip media-film-left" aria-hidden="true"></i><i v-if="mainNoteKind(n)==='video'" class="media-film-strip media-film-right" aria-hidden="true"></i><span class="media-type-badge media-main-badge" :class="[`media-${mainNoteKind(n)}`,storageStateClass(n)]" :aria-label="`${mainNoteKind(n)}付箋`">{{mainNoteMarker(n)}}</span><div v-if="mainNoteKind(n)==='text'" class="text-note-excerpt"><strong>{{n.Title||'無題'}}</strong><p>{{(n.Text||'').slice(0,90)}}</p></div><div class="note-overlay"><strong>{{n.Title||'無題'}}</strong><span v-if="n.localOnly||n.sampleExternal" class="local-note-badge" :title="n.sampleExternal?'外部サンプル参照':'端末内のみ'">{{n.sampleExternal?'↗':'▣'}}</span><button v-if="selected===n.NoteId&&(!n.localOnly||n.sampleExternal)&&n.Media.some(isVideoReference)" class="note-video-button" aria-label="動画を再生" title="動画を再生" @pointerdown.stop @click.stop="playVideo(n.NoteId)">▶</button><button v-if="selected===n.NoteId&&!n.localOnly&&mainNoteKind(n)!=='text'" class="note-detail-button" aria-label="付箋の詳細を表示" title="詳細" @pointerdown.stop @click.stop="openDetail(n.NoteId)"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 4h11a2 2 0 0 1 2 2v3h-2V6H6v12h5v2H6a2 2 0 0 1-2-2V4Zm11 7h5v5h-2v-1.6l-5.3 5.3-1.4-1.4 5.3-5.3H15v-2Z"/></svg></button></div></article></section><section v-else-if="!allNotes.length&&(phase==='ready'||phase==='offline-ready'||phase==='error')" class="board-empty-state" role="status" aria-live="polite"><div v-if="samplePromptAvailable" class="first-use-window" role="dialog" aria-modal="true" aria-labelledby="first-use-title">
  <header class="first-use-titlebar"><img src="/icons/pwa-192x192.png" alt=""><span class="first-use-titletext"><strong id="first-use-title">MvSticky</strong><small>{{sampleConnectionFailed?t('接続エラー','Connection error'):t('初回セットアップ','First setup')}}</small></span></header>
  <div class="first-use-body">
    <template v-if="sampleConnectionFailed">
      <div class="first-use-status-icon error">!</div>
      <h2>{{t('サンプルへ接続できません','Unable to connect to samples')}}</h2>
      <p>{{t('GitHubのサンプル配布先へ接続できませんでした。通信状態を確認して再接続してください。','Could not connect to the GitHub sample distribution. Check the network and reconnect.')}}</p>
      <div class="first-use-actions"><button class="primary first-use-reconnect-button" :disabled="sampleConnecting||!online" @click="reconnectFirstUse">{{sampleConnecting?t('再接続中…','Reconnecting...'):t('再接続','Reconnect')}}</button><button class="secondary sample-cancel-button" :disabled="sampleConnecting" @click="cancelSamplePrompt">{{t('キャンセル','Cancel')}}</button></div>
    </template>
    <template v-else>
      <div class="first-use-status-icon ready">↓</div>
      <h2>{{t('サンプルを追加','Add samples')}}</h2>
      <div class="sample-step"><b>1</b><span>{{t('GitHubから保存','Download from GitHub')}}</span></div>
      <button class="primary sample-download-button" :disabled="sampleBusy||!online" @click="startSampleDownload">{{t('サンプルパックをダウンロード','Download sample pack')}}</button>
      <p v-if="sampleDownloadStarted" class="sample-short-guide">{{t('保存後、この画面へ戻ってください','Return here after saving')}}</p>
      <div class="sample-step"><b>2</b><span>{{t('保存したファイルを選択','Choose the saved file')}}</span></div>
      <button class="secondary sample-import-button" :disabled="sampleBusy" @click="chooseDownloadedSamplePack">{{t('ダウンロード済みパックを取り込む','Import downloaded pack')}}</button>
      <input ref="samplePackFileInput" class="sample-pack-file-input" type="file" accept=".mvstickypack,.zip,application/zip,application/octet-stream" @change="importDownloadedSamplePack">
      <small>{{t('約231MB・Wi-Fi推奨','About 231MB · Wi-Fi recommended')}}</small>
      <div v-if="sampleCopyFailed" class="first-use-copy-error" role="alert"><strong>{{sampleError}}</strong><button class="secondary sample-diagnostics-button" @click="copySampleDiagnostics">{{sampleDiagnosticsCopied?t('コピーしました','Copied'):t('診断情報','Diagnostics')}}</button></div>
      <div class="first-use-actions"><button class="secondary sample-cancel-button" :disabled="sampleBusy" @click="cancelSamplePrompt">{{t('あとで','Later')}}</button></div>
    </template>
  </div>
</div><div v-else class="board-empty-card"><h2>付箋がありません</h2><p>「＋」で付箋を追加してください</p></div></section><section v-else class="board-loading" role="status"><strong>{{message}}</strong><p v-if="phase==='validating-layout'||phase==='loading-drive'||phase==='loading-cache'">しばらくお待ちください</p><div class="board-recovery-actions"><button v-if="phase==='error'||phase==='reconnect-required'" @click="retry">再試行</button><button v-if="phase==='reconnect-required'&&online" @click="connect">ドライブ接続</button><button v-if="allNotes.length&&(phase==='error'||phase==='ready')" @click="arrange(false)">配置を初期化</button></div><details v-if="detail"><summary>開発者向け詳細</summary><pre>{{detail}}</pre></details></section><section v-if="localTextNote" class="local-text-overlay" role="dialog" aria-modal="true" :aria-label="localTextNote.Title||'テキスト付箋'" @click.self="closeLocalText"><article class="local-text-card"><header><strong>{{localTextNote.Title||'無題'}}</strong><button class="icon-button" aria-label="閉じる" @click="closeLocalText">×</button></header><div class="local-text-body">{{localTextNote.Text}}</div></article></section><ExternalSampleViewer :media="externalViewerMedia" :pack-url="DEFAULT_SAMPLE_PACK_URL" @close="closeExternalSample"/><LabelPrintDialog v-if="labelPrintOpen" :sources="labelPrintSources" :initial-id="labelPrintInitialId" :image-loader="loadLabelImage" @close="labelPrintOpen=false"/><section v-if="localImageUrl" class="local-video-overlay" role="dialog" aria-modal="true" :aria-label="localImageTitle" @click.self="closeLocalImage"><button class="icon-button local-video-close" aria-label="閉じる" @click="closeLocalImage">←</button><img :src="localImageUrl" :alt="localImageTitle" class="local-image-viewer"></section><section v-if="localVideoUrl" class="local-video-overlay" role="dialog" aria-modal="true" :aria-label="localVideoTitle" @click.self="closeLocalVideo"><button class="icon-button local-video-close" aria-label="閉じる" @click="closeLocalVideo">←</button><video :src="localVideoUrl" controls autoplay playsinline class="local-video-player"></video></section><section v-if="contextNoteId" class="note-longpress-menu" role="dialog" aria-modal="true" aria-label="付箋メニュー" @pointerdown.self="closeContextMenu"><div class="note-longpress-card"><button class="note-longpress-back" aria-label="戻る" @click="closeContextMenu">←</button><strong>{{contextMenuNote()?.Title||'無題'}}</strong><button @click="editContextNote">編集</button><button @click="openLabelPrint">ラベル印刷</button><button :disabled="shareBusy" @click="shareContextVisual('keep')">Keepへ共有</button><button :disabled="shareBusy" @click="mailSharedLink">メール送信</button><div class="note-longpress-gap" aria-hidden="true"></div><button :disabled="shareBusy" @click="copySharedLink">共有にコピー</button><button :disabled="shareBusy||!online" @click="syncContextNoteToDrive">ドライブと同期</button><button class="danger note-trash-action" :disabled="shareBusy" @click="trashContextNote">このメディアをゴミ箱に</button><p v-if="shareStatus" role="status">{{shareStatus}}</p></div></section></main></template>
