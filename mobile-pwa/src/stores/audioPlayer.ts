import { defineStore } from 'pinia'
import { computed,ref } from 'vue'
import type { CloudMediaReference,CloudNoteDocument } from '../models/cloud'
import { AppError } from '../services/errors'
import { parseSrt,subtitleAt,type SubtitleCue } from '../services/srt'
import { useNotesStore } from './notes'
import { transferProgressStore } from '../services/transferProgress'

const audioExts=['mp3','m4a','aac','wav','ogg','flac']
function isAudio(media:CloudMediaReference){const ext=media.RelativePath.split('.').pop()?.toLowerCase()??'';return media.Category==='Audio'||/^audio\//i.test(media.MimeType??'')||audioExts.includes(ext)}
function isArtwork(media:CloudMediaReference){return media.Category==='TagImage'||media.Category==='Thumbnail'}
function isSubtitle(media:CloudMediaReference){return media.Category==='Subtitle'||media.RelativePath.toLowerCase().endsWith('.srt')||/subrip/i.test(media.MimeType??'')}
function mimeFor(media:CloudMediaReference,responseType=''){const ext=media.RelativePath.split('.').pop()?.toLowerCase()??'';return responseType||media.MimeType||({mp3:'audio/mpeg',m4a:'audio/mp4',aac:'audio/aac',wav:'audio/wav',ogg:'audio/ogg',flac:'audio/flac'} as Record<string,string>)[ext]||''}
export const isIOS=()=>/iPad|iPhone|iPod/.test(navigator.userAgent)||(navigator.platform==='MacIntel'&&navigator.maxTouchPoints>1)

export const useAudioPlayerStore=defineStore('audioPlayer',()=>{
  const audio=new Audio();audio.preload='metadata';audio.setAttribute('playsinline','');audio.setAttribute('webkit-playsinline','')
  const activeNote=ref<CloudNoteDocument|null>(null),noteId=ref(''),playlist=ref<CloudMediaReference[]>([]),index=ref(-1),playing=ref(false),loading=ref(false),downloading=ref(false),error=ref(''),status=ref(''),cacheStatus=ref<'cloud'|'downloading'|'cached'|'offline'|'stale'|'failed'>('cloud'),currentTime=ref(0),duration=ref(0),volume=ref(1),muted=ref(false),visible=ref(false),loadedBytes=ref(0),totalBytes=ref(0),requiresReconnect=ref(false)
  const subtitleCues=ref<SubtitleCue[]>([]),subtitleAvailable=ref(false),subtitleLoading=ref(false)
  let objectUrl='',requestSerial=0,subtitleSerial=0,unlocked=false,unlockPromise:Promise<void>|null=null,idleTimer=0,currentDriveFileId='',cacheMessageTimer=0
  const localAudioBlobs=new Map<string,{blob:Blob;type:string}>()
  const current=computed(()=>index.value>=0?playlist.value[index.value]:undefined)
  const trackName=computed(()=>current.value?.RelativePath.split('/').pop()??'')
  const noteTitle=computed(()=>activeNote.value?.Title?.trim()||'無題の付箋')
  const trackArtwork=computed(()=>{const blockId=current.value?.BlockId;return blockId?activeNote.value?.Media.find(media=>media.BlockId===blockId&&isArtwork(media))??null:null})
  const subtitleLine=computed(()=>subtitleAt(subtitleCues.value,currentTime.value))
  const progressPercent=computed(()=>totalBytes.value>0?Math.min(100,Math.round(loadedBytes.value*100/totalBytes.value)):0)
  const driveBytesPerSecond=computed(()=>transferProgressStore.active.value.filter(x=>x.direction==='download'&&x.category==='audio').reduce((sum,x)=>sum+x.smoothedBytesPerSecond,0))

  function playbackErrorMessage(caught:unknown){
    const message=caught instanceof Error?caught.message:String(caught)
    const authError=caught instanceof AppError&&(caught.status===401||caught.status===403||caught.code==='TOKEN_EXPIRED'||caught.code==='NOT_AUTHENTICATED'||caught.code==='SCOPE_INSUFFICIENT')
    const mediaRootError=message.includes('添付ファイルのDrive保存先')||message.includes('添付ファイル未転送')
    requiresReconnect.value=authError||mediaRootError
    if(authError)return 'Google認証の有効期限が切れました。下の「Googleへ再接続」を押してから、もう一度再生してください。'
    if(mediaRootError)return 'この付箋は表示できていますが、添付ファイルのDrive保存先を確認できません。Googleへ再接続してもう一度再生してください。'
    if(message.includes('添付ファイルが見つかりません')||message.includes('FILE_NOT_FOUND'))return 'Drive上で添付ファイルが見つからないため再生できません。PC側のドライブ管理で対象付箋のメディア同期状態を確認してください。'
    if(message.includes('WiFi以外'))return message
    return message||'再生を開始できませんでした。もう一度再生してください。'
  }

  function debug(event:string,details:Record<string,unknown>={}){if(import.meta.env.DEV)console.debug('[MvSticky audio]',event,details)}
  function clearIdleTimer(){clearTimeout(idleTimer)}
  function scheduleHide(){clearIdleTimer();idleTimer=window.setTimeout(()=>{if(!playing.value&&!loading.value)visible.value=false},10000)}
  function showPanel(){clearIdleTimer();visible.value=playlist.value.length>0}
  function hidePanel(){visible.value=false}
  function releaseUrl(){audio.pause();audio.removeAttribute('src');audio.load();if(objectUrl)URL.revokeObjectURL(objectUrl);objectUrl=''}
  function clearSubtitle(){++subtitleSerial;subtitleCues.value=[];subtitleAvailable.value=false;subtitleLoading.value=false}
  function unlockForGesture(){
    if(unlocked)return unlockPromise??Promise.resolve()
    unlocked=true
    const silent='data:audio/wav;base64,UklGRiQAAABXQVZFZm10IBAAAAABAAEAQB8AAEAfAAABAAgAZGF0YQAAAAA='
    audio.src=silent
    unlockPromise=audio.play().then(()=>{audio.pause();audio.currentTime=0;audio.removeAttribute('src')}).catch(error=>{unlocked=false;debug('gesture unlock rejected',{message:String(error)})})
    return unlockPromise
  }
  function setNote(note:CloudNoteDocument){
    const same=noteId.value===note.NoteId&&playlist.value.length>0
    activeNote.value=note
    if(same)return
    releaseUrl();clearSubtitle();currentDriveFileId='';noteId.value=note.NoteId
    localAudioBlobs.clear()
    playlist.value=note.Media.filter(isAudio).sort((a,b)=>(a.Order??0)-(b.Order??0))
    index.value=playlist.value.length?0:-1;playing.value=false;currentTime.value=0;duration.value=0;error.value='';status.value='';visible.value=playlist.value.length>0
  }
  function setLocalNote(note:CloudNoteDocument,files:Array<{name:string;type:string;blob:Blob}>){
    setNote(note)
    localAudioBlobs.clear()
    for(const file of files)localAudioBlobs.set(file.name,{blob:file.blob,type:file.type})
    cacheStatus.value='cached'
  }
  async function loadSubtitle(media:CloudMediaReference){
    const serial=++subtitleSerial
    subtitleCues.value=[];subtitleAvailable.value=false;subtitleLoading.value=false
    const subtitle=activeNote.value?.Media.find(item=>item.BlockId===media.BlockId&&isSubtitle(item))
    if(!subtitle)return
    subtitleAvailable.value=true;subtitleLoading.value=true
    try{
      const notes=useNotesStore(),result=await notes.loadMedia(subtitle.RelativePath,undefined,{userInitiated:true})
      const parsed=parseSrt(await result.blob.text())
      if(serial===subtitleSerial)subtitleCues.value=parsed
    }catch(error){
      if(serial===subtitleSerial){subtitleAvailable.value=false;subtitleCues.value=[];debug('subtitle load failed',{message:error instanceof Error?error.message:String(error)})}
    }finally{if(serial===subtitleSerial)subtitleLoading.value=false}
  }
  async function loadAndPlay(targetIndex=index.value){
    if(targetIndex<0||targetIndex>=playlist.value.length)return
    const serial=++requestSerial
    loading.value=true;downloading.value=false;showPanel();error.value='';requiresReconnect.value=false;status.value='';loadedBytes.value=0;totalBytes.value=Number(playlist.value[targetIndex].SizeBytes||0);releaseUrl();index.value=targetIndex
    const media=playlist.value[targetIndex]
    void loadSubtitle(media)
    try{
      const local=localAudioBlobs.get(media.RelativePath)
      if(local){
        const mime=mimeFor(media,local.type||local.blob.type)
        if(mime&&!audio.canPlayType(mime))throw new Error(`この端末では${mime}形式の音声を再生できません。`)
        cacheStatus.value='cached';loadedBytes.value=local.blob.size;totalBytes.value=local.blob.size
        objectUrl=URL.createObjectURL(local.blob);audio.src=objectUrl;audio.volume=volume.value;audio.muted=muted.value;audio.load();status.value='';await audio.play();if(serial!==requestSerial)return;playing.value=true;status.value=''
        return
      }
      const notes=useNotesStore()
      const result=await notes.loadMedia(media.RelativePath,(loaded,total)=>{if(serial===requestSerial){loadedBytes.value=loaded;totalBytes.value=total||totalBytes.value}},{userInitiated:true,onDownloadStart:()=>{if(serial===requestSerial){downloading.value=true;cacheStatus.value='downloading';status.value='取得中'}}})
      if(serial!==requestSerial)return
      currentDriveFileId=result.file.id
      cacheStatus.value=result.temporary?'cloud':result.cacheHit?(result.stale?'stale':(!navigator.onLine?'offline':'cached')):'cached'
      const mime=mimeFor(media,result.contentType)
      debug('download complete',{fileId:result.file.id,fileName:result.file.name,mime,httpStatus:200,blobSize:result.blob.size})
      if(mime&&!audio.canPlayType(mime))throw new Error(`この端末では${mime}形式の音声を再生できません。`)
      objectUrl=URL.createObjectURL(result.blob);audio.src=objectUrl;audio.volume=volume.value;audio.muted=muted.value;audio.load();status.value=result.storageWarning||'';await audio.play();if(serial!==requestSerial)return;playing.value=true;if(!result.storageWarning)status.value=''
      debug('play success',{readyState:audio.readyState,networkState:audio.networkState})
    }catch(caught){
      playing.value=false
      cacheStatus.value='failed';error.value=playbackErrorMessage(caught);status.value=''
      debug('play failed',{message:caught instanceof Error?caught.message:String(caught),readyState:audio.readyState,networkState:audio.networkState,mediaError:audio.error?.code})
      throw caught
    }finally{if(serial===requestSerial){loading.value=false;downloading.value=false}}
  }

  async function playMedia(note:CloudNoteDocument,relativePath:string){const unlock=unlockForGesture();if(noteId.value!==note.NoteId||!playlist.value.length)setNote(note);else activeNote.value=note;const target=playlist.value.findIndex(item=>item.RelativePath===relativePath);await unlock;try{await loadAndPlay(target>=0?target:0)}catch{}}
  async function toggleNote(note:CloudNoteDocument){const unlock=unlockForGesture();const same=noteId.value===note.NoteId;if(!same){setNote(note);await unlock;try{await loadAndPlay(0)}catch{}return}activeNote.value=note;if(playing.value){stop();return}if(!audio.src){try{await loadAndPlay(Math.max(0,index.value))}catch{}}else await play()}
  async function toggleLocalNote(note:CloudNoteDocument,files:Array<{name:string;type:string;blob:Blob}>){const unlock=unlockForGesture();const same=noteId.value===note.NoteId;if(!same)setLocalNote(note,files);else activeNote.value=note;await unlock;if(playing.value){stop();return}if(!audio.src){try{await loadAndPlay(Math.max(0,index.value))}catch{}}else await play()}
  async function play(){const serial=requestSerial;showPanel();requiresReconnect.value=false;try{if(!audio.src){await loadAndPlay(Math.max(0,index.value));return}await audio.play();if(serial!==requestSerial)return;playing.value=true;error.value=''}catch(caught){playing.value=false;error.value=playbackErrorMessage(caught);debug('retry play failed',{message:String(caught),mediaError:audio.error?.code})}}
  async function retryCurrent(){requiresReconnect.value=false;await loadAndPlay(Math.max(0,index.value))}
  function pause(){audio.pause();playing.value=false;scheduleHide()}
  function stop(){audio.pause();try{audio.currentTime=0}catch{}currentTime.value=0;playing.value=false;scheduleHide()}
  function closePlayer(){clearIdleTimer();clearTimeout(cacheMessageTimer);currentDriveFileId='';++requestSerial;clearSubtitle();audio.pause();try{audio.currentTime=0}catch{}releaseUrl();localAudioBlobs.clear();playing.value=false;loading.value=false;downloading.value=false;currentTime.value=0;duration.value=0;playlist.value=[];index.value=-1;noteId.value='';activeNote.value=null;error.value='';status.value='';requiresReconnect.value=false;visible.value=false;loadedBytes.value=0;totalBytes.value=0}
  async function next(){if(index.value+1<playlist.value.length){try{await loadAndPlay(index.value+1)}catch{}}else stop()}
  async function previous(){if(index.value>0){try{await loadAndPlay(index.value-1)}catch{}}else{audio.currentTime=0;currentTime.value=0}}
  function seek(value:number){showPanel();if(Number.isFinite(audio.duration))audio.currentTime=value;if(!playing.value)scheduleHide()}
  function setVolume(value:number){showPanel();volume.value=Math.max(0,Math.min(1,value));try{audio.volume=volume.value}catch{}if(!playing.value)scheduleHide()}
  function setMuted(value:boolean){showPanel();muted.value=value;audio.muted=value;if(!playing.value)scheduleHide()}

  window.addEventListener('mvsticky-media-cache-state',(event:Event)=>{
    const detail=(event as CustomEvent<{driveFileId:string;state:string}>).detail
    if(!detail||detail.driveFileId!==currentDriveFileId)return
    if(detail.state==='cached'){
      cacheStatus.value='cached';status.value='端末へ自動保存しました';clearTimeout(cacheMessageTimer);cacheMessageTimer=window.setTimeout(()=>{if(status.value==='端末へ自動保存しました')status.value=''},2200)
    }else if(detail.state==='failed'||detail.state==='quota-exceeded'){
      cacheStatus.value='cloud';status.value='端末の空き容量が不足しているため、今回はDriveから再生しています。'
    }
  })
  audio.addEventListener('play',()=>{clearIdleTimer();playing.value=true})
  audio.addEventListener('pause',()=>{playing.value=false;if(!loading.value)scheduleHide()})
  audio.addEventListener('timeupdate',()=>currentTime.value=audio.currentTime||0)
  audio.addEventListener('durationchange',()=>duration.value=Number.isFinite(audio.duration)?audio.duration:0)
  audio.addEventListener('ended',()=>void next())
  audio.addEventListener('error',()=>{playing.value=false;error.value='音声取得または再生に失敗しました。';debug('media element error',{readyState:audio.readyState,networkState:audio.networkState,mediaError:audio.error?.code})})

  return{activeNote,noteId,playlist,index,playing,loading,downloading,error,status,cacheStatus,currentTime,duration,volume,muted,visible,loadedBytes,totalBytes,progressPercent,driveBytesPerSecond,current,trackName,noteTitle,trackArtwork,subtitleAvailable,subtitleLoading,subtitleLine,setNote,setLocalNote,playMedia,toggleNote,toggleLocalNote,loadAndPlay,play,pause,stop,closePlayer,next,previous,seek,setVolume,setMuted,showPanel,hidePanel,requiresReconnect,retryCurrent,isIOS}
})
