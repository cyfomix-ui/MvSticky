<script setup lang="ts">
import { computed,onBeforeUnmount,onMounted,ref,watch } from 'vue'
import { onBeforeRouteLeave } from 'vue-router'
import { useRoute, useRouter } from 'vue-router'
import MediaBlock from '../components/MediaBlock.vue'
import MediaTagThumb from '../components/MediaTagThumb.vue'
import ZoomableMediaImage from '../components/ZoomableMediaImage.vue'
import MediaGestureViewer from '../components/MediaGestureViewer.vue'
import OverlayLayer from '../components/OverlayLayer.vue'
import { OVERLAY_COLORS,OVERLAY_SHAPES,OVERLAY_WIDTHS,cloudOverlay,newOverlay,type LocalOverlayItem,type OverlayKind } from '../services/overlayModel'
import type { CloudMediaReference } from '../models/cloud'
import { useAuthStore } from '../stores/auth'
import { useNotesStore } from '../stores/notes'
import { useAudioPlayerStore } from '../stores/audioPlayer'
import { formatDate,noteBackground,readableTextColor } from '../services/ui'
import { safeExternalUrl } from '../services/path'
import { t } from '../services/i18n'
import { shareCloudNoteVisual } from '../services/pwaNoteShare'
import { MobileCloudWriter } from '../services/mobileCloudWriter'
import { deleteCloudOverlayDraft,loadCloudOverlayDraft,saveCloudOverlayDraft } from '../services/storage'

const fullscreen=ref(false),shareOpen=ref(false),shareStatus=ref(''),hydratedOverlays=ref<LocalOverlayItem[]>([]),overlayHydrated=ref(false)
const overlayEditing=ref(false),overlaySaving=ref(false),overlayStatus=ref(''),selectedOverlayId=ref(''),shapePopup=ref(false),colorPopup=ref(false),widthPopup=ref(false),pendingShape=ref<Exclude<OverlayKind,'Text'|'Image'>|''>('')
const overlayColor=ref(localStorage.getItem('mvsticky.overlay.color')||'#ff6a00'),overlayWidth=ref(Number(localStorage.getItem('mvsticky.overlay.width')||3)),textEditorOpen=ref(false),textDraft=ref('')
const overlayDraftDirty=ref(false),baseRemoteUpdatedAt=ref('')
const props=defineProps<{id:string}>(),auth=useAuthStore(),notes=useNotesStore(),player=useAudioPlayerStore(),router=useRouter(),route=useRoute(),note=computed(()=>notes.find(props.id))
const overlayItems=computed(()=>overlayHydrated.value?hydratedOverlays.value:((note.value?.OverlayItems??[]) as LocalOverlayItem[]))
const selectedOverlay=computed(()=>overlayItems.value.find(x=>x.Id===selectedOverlayId.value)??null)
const overlaySourceWidth=computed(()=>Math.max(120,note.value?.Layout?.OriginalWidth||note.value?.Width||360))
const overlaySourceHeight=computed(()=>Math.max(160,note.value?.Layout?.OriginalHeight||note.value?.Height||520))
async function hydrateOverlayImages(){
 const n=note.value;if(!n){hydratedOverlays.value=[];overlayHydrated.value=true;return}
 baseRemoteUpdatedAt.value=n.UpdatedAt||n.CreatedAt||''
 const draft=await loadCloudOverlayDraft(n.NoteId).catch(()=>undefined)
 if(draft?.overlayItems?.length||draft?.dirty){baseRemoteUpdatedAt.value=draft.baseUpdatedAt||baseRemoteUpdatedAt.value;overlayDraftDirty.value=Boolean(draft.dirty)}
 const source=(draft?.overlayItems??n.OverlayItems??[]) as LocalOverlayItem[]
 const items=source.map(x=>({...x,Points:(x.Points??[]).map(p=>({...p}))})) as LocalOverlayItem[]
 for(const item of items){if(item.Kind!=='Image')continue;const media=n.Media.find(m=>m.BlockId===item.Id&&m.Category==='OverlayImage')||n.Media.find(m=>m.RelativePath===item.ImagePath);if(!media)continue;try{const loaded=await notes.loadMedia(media.RelativePath,undefined,{userInitiated:true});item.ImageBlob=loaded.blob}catch{}}
 hydratedOverlays.value=items
 overlayHydrated.value=true
 if(draft?.dirty)overlayStatus.value=t('端末に未同期の図形編集があります。編集終了でDriveへ反映します。','Unsynced shape edits are saved on this device. Finish editing to sync to Drive.')
}
const isAudio=(m:CloudMediaReference)=>m.Category==='Audio'||m.MimeType?.startsWith('audio/')
const isImage=(m:CloudMediaReference)=>m.Category==='Image'||m.MimeType?.startsWith('image/')
const isVideo=(m:CloudMediaReference)=>{const ext=m.RelativePath.split('.').pop()?.toLowerCase()??'';return ['Video','Movie'].includes(m.Category)||m.MimeType?.startsWith('video/')||['mp4','m4v','mov','webm','avi','mkv','3gp'].includes(ext)}
function blockTagImage(blockId:string){return note.value?.Media.find(x=>x.BlockId===blockId&&(x.Category==='TagImage'||x.Category==='Thumbnail'))??null}
function blockMedia(blockId:string){return note.value?.Media.filter(m=>m.BlockId===blockId&&!['TagImage','Thumbnail'].includes(m.Category))??[]}
const audioCards=computed(()=>note.value?.Blocks.flatMap(block=>blockMedia(block.Id).filter(isAudio).map(media=>({block,media,image:blockTagImage(block.Id),title:block.Title||media.RelativePath.split('/').pop()||t('音楽','Audio')})))??[])
const imageCards=computed(()=>note.value?.Blocks.flatMap(block=>blockMedia(block.Id).filter(isImage).map(media=>({block,media,title:block.Title||media.RelativePath.split('/').pop()||t('画像','Image')})))??[])
const videoCards=computed(()=>note.value?.Blocks.flatMap(block=>blockMedia(block.Id).filter(isVideo).map(media=>({block,media,title:block.Title||media.RelativePath.split('/').pop()||t('動画','Video')})))??[])
const otherBlocks=computed(()=>note.value?.Blocks.filter(block=>!blockMedia(block.Id).some(m=>isAudio(m)||isImage(m)||isVideo(m)))??[])
const orphanVideo=computed(()=>note.value?.Media.filter(m=>!['TagImage','Thumbnail'].includes(m.Category)&&isVideo(m)&&!note.value?.Blocks.some(b=>b.Id===m.BlockId)).map(media=>({media,title:media.RelativePath.split('/').pop()||t('動画','Video')}))??[])
const orphanMedia=computed(()=>note.value?.Media.filter(m=>!['TagImage','Thumbnail'].includes(m.Category)&&!isAudio(m)&&!isImage(m)&&!isVideo(m)&&!note.value?.Blocks.some(b=>b.Id===m.BlockId))??[])
const autoplayVideoPath=computed(()=>route.query.play==='video'?note.value?.Media.find(m=>!['TagImage','Thumbnail'].includes(m.Category)&&isVideo(m))?.RelativePath:'')
const videoMode=computed(()=>route.query.play==='video'&&(videoCards.value.length>0||orphanVideo.value.length>0))
const primaryVideo=computed(()=>videoCards.value[0]??orphanVideo.value[0]??null)
const textOnly=computed(()=>Boolean(note.value)&&!imageCards.value.length&&!audioCards.value.length&&!videoCards.value.length&&!orphanVideo.value.length&&!otherBlocks.value.length&&!orphanMedia.value.length)
const headerlessMediaMode=computed(()=>videoMode.value||(route.query.image==='1'&&imageCards.value.length>0))
const pcLikeTextSurface=computed(()=>textOnly.value||overlayEditing.value||overlayItems.value.length>0)
const showInlineTitle=computed(()=>pcLikeTextSurface.value&&Boolean(note.value?.Title?.trim()))

function chooseShape(kind:Exclude<OverlayKind,'Text'|'Image'>){pendingShape.value=pendingShape.value===kind?'':kind;selectedOverlayId.value='';shapePopup.value=false}
function overlayPoint(e:PointerEvent){const el=e.currentTarget as HTMLElement,rect=el.getBoundingClientRect();return{x:Math.max(0,Math.min(overlaySourceWidth.value,(e.clientX-rect.left)/Math.max(1,rect.width)*overlaySourceWidth.value)),y:Math.max(0,Math.min(overlaySourceHeight.value,(e.clientY-rect.top)/Math.max(1,rect.height)*overlaySourceHeight.value))}}
let overlayDrawing:null|{item:LocalOverlayItem;startX:number;startY:number;points:Array<{x:number;y:number}>}=null
function overlayDown(e:PointerEvent){if(!overlayEditing.value||!pendingShape.value||!note.value)return;if((e.target as HTMLElement).closest('.pwa-overlay-object')||(e.target as HTMLElement).closest('button'))return;const p=overlayPoint(e),item=newOverlay(pendingShape.value,p.x,p.y,8,8);item.StrokeColor=overlayColor.value;item.StrokeThickness=overlayWidth.value;if(item.Kind==='Line')item.Points=[{X:0,Y:.5},{X:1,Y:.5}];if(item.Kind==='Freehand')item.Points=[{X:0,Y:0}];hydratedOverlays.value=[...overlayItems.value,item];selectedOverlayId.value=item.Id;overlayDrawing={item,startX:p.x,startY:p.y,points:[p]};(e.currentTarget as HTMLElement).setPointerCapture?.(e.pointerId);e.preventDefault()}
function overlayMove(e:PointerEvent){if(!overlayDrawing)return;const p=overlayPoint(e),d=overlayDrawing,item=d.item;if(item.Kind==='Freehand'){if(Math.hypot(p.x-d.points[d.points.length-1].x,p.y-d.points[d.points.length-1].y)<2)return;d.points.push(p);const minX=Math.min(...d.points.map(x=>x.x)),minY=Math.min(...d.points.map(x=>x.y)),maxX=Math.max(...d.points.map(x=>x.x)),maxY=Math.max(...d.points.map(x=>x.y));item.X=minX;item.Y=minY;item.Width=Math.max(8,maxX-minX);item.Height=Math.max(8,maxY-minY);item.Points=d.points.map(x=>({X:(x.x-minX)/item.Width,Y:(x.y-minY)/item.Height}))}else{const x=Math.min(d.startX,p.x),y=Math.min(d.startY,p.y);let w=Math.max(8,Math.abs(p.x-d.startX)),h=Math.max(8,Math.abs(p.y-d.startY));if(item.Kind==='Circle'){const q=Math.max(8,Math.min(w,h));w=q;h=q}item.X=x;item.Y=y;item.Width=w;item.Height=h;if(item.Kind==='Line')item.Points=[{X:d.startX<=p.x?0:1,Y:d.startY<=p.y?0:1},{X:d.startX<=p.x?1:0,Y:d.startY<=p.y?1:0}]}}
function overlayUp(){if(!overlayDrawing)return;overlayDrawing=null;void queueLocalOverlayDraft()}
function overlayChanged(next:LocalOverlayItem[]){hydratedOverlays.value=next;void queueLocalOverlayDraft()}
function setOverlayColor(color:string){overlayColor.value=color;localStorage.setItem('mvsticky.overlay.color',color);if(selectedOverlay.value&&selectedOverlay.value.Kind!=='Image')selectedOverlay.value.StrokeColor=color;colorPopup.value=false;void queueLocalOverlayDraft()}
function setOverlayWidth(width:number){overlayWidth.value=width;localStorage.setItem('mvsticky.overlay.width',String(width));if(selectedOverlay.value&&selectedOverlay.value.Kind!=='Image')selectedOverlay.value.StrokeThickness=width;widthPopup.value=false;void queueLocalOverlayDraft()}
function removeOverlay(){if(!selectedOverlayId.value)return;hydratedOverlays.value=overlayItems.value.filter(x=>x.Id!==selectedOverlayId.value);selectedOverlayId.value='';void queueLocalOverlayDraft()}
function flipOverlay(axis:'x'|'y'){const item=selectedOverlay.value;if(!item)return;if(axis==='x')item.FlipHorizontal=!item.FlipHorizontal;else item.FlipVertical=!item.FlipVertical;void queueLocalOverlayDraft()}
function setOverlayVisibility(mode:'both'|'shape-only'|'text-only'){const item=selectedOverlay.value;if(!item)return;item.VisibilityMode=mode;void queueLocalOverlayDraft()}
function addOverlayText(){const item=selectedOverlay.value;textDraft.value=item?.Text||'';textEditorOpen.value=true}
function applyOverlayText(){let item=selectedOverlay.value;if(!item){item=newOverlay('Text',overlaySourceWidth.value*.2,overlaySourceHeight.value*.2,overlaySourceWidth.value*.55,70);hydratedOverlays.value=[...overlayItems.value,item];selectedOverlayId.value=item.Id}item.Text=textDraft.value;item.StrokeColor=overlayColor.value;item.TextFontFamily='Yu Gothic UI';item.TextFontSize=Math.max(12,item.TextFontSize||18);if(item.Kind==='Text')item.VisibilityMode='text-only';textEditorOpen.value=false;void queueLocalOverlayDraft()}
let overlaySaveTimer=0
async function persistLocalOverlayDraft(){
 const n=note.value;if(!n)return
 const overlays=overlayItems.value.map(cloudOverlay)
 const base=baseRemoteUpdatedAt.value||n.UpdatedAt||n.CreatedAt||''
 await saveCloudOverlayDraft(n.NoteId,base,overlays)
 overlayDraftDirty.value=true
 await notes.acceptLocalDraft({...n,OverlayItems:overlays})
 overlayStatus.value=t('端末に保存しました。編集終了時にDriveへ反映します。','Saved on device. Drive will be updated when editing is finished.')
}
function queueLocalOverlayDraft(){window.clearTimeout(overlaySaveTimer);overlaySaveTimer=window.setTimeout(()=>void persistLocalOverlayDraft(),140)}
async function flushOverlayDraft(){
 window.clearTimeout(overlaySaveTimer)
 if(!note.value)return
 if(overlayDraftDirty.value)await persistLocalOverlayDraft()
 const draft=await loadCloudOverlayDraft(note.value.NoteId).catch(()=>undefined)
 if(!draft?.dirty)return
 if(!navigator.onLine){overlayStatus.value=t('オフラインのため図形編集は端末に保存したままです。','Offline: shape edits remain saved on this device.');return}
 overlaySaving.value=true
 try{
  await auth.ensureConnected(true)
  const writer=new MobileCloudWriter(()=>auth.accessToken)
  const result=await writer.syncOverlayDraft({...note.value,OverlayItems:draft.overlayItems},draft.baseUpdatedAt,p=>{overlayStatus.value=p.stage})
  await deleteCloudOverlayDraft(note.value.NoteId)
  overlayDraftDirty.value=false
  await notes.acceptUploaded(result.note)
  if(result.conflictCopy)overlayStatus.value=t('Drive側が更新されていたため、PWA編集内容を新しい付箋として保存しました。','Drive changed while editing, so the PWA edits were saved as a new note.')
  else{baseRemoteUpdatedAt.value=result.note.UpdatedAt;overlayStatus.value=t('図形編集をDriveへ反映しました。','Shape edits were synced to Drive.')}
 }catch(error){overlayStatus.value=error instanceof Error?error.message:String(error)}finally{overlaySaving.value=false}
}
async function toggleOverlayEditing(){
 if(!overlayEditing.value){overlayEditing.value=true;selectedOverlayId.value='';pendingShape.value='';shareOpen.value=false;overlayStatus.value=t('図形を選んで描画できます。描画中は既存図形を選択しません。','Choose a shape to draw. Existing shapes are not selectable while drawing.');return}
 overlayEditing.value=false;selectedOverlayId.value='';pendingShape.value='';shapePopup.value=false;colorPopup.value=false;widthPopup.value=false
 await flushOverlayDraft()
}

async function playAudio(media:CloudMediaReference){if(note.value)await player.playMedia(note.value,media.RelativePath)}
async function shareNote(target:'keep'|'gmail'){if(!note.value)return;shareStatus.value=t('共有画像を作成しています…','Creating share image...');try{await shareCloudNoteVisual(note.value,target,path=>notes.loadMedia(path,undefined,{userInitiated:true}));shareStatus.value=t('共有画面を開きました','Share sheet opened');shareOpen.value=false}catch(e){shareStatus.value=e instanceof Error?e.message:String(e)}}
function markReturnWithoutSync(){sessionStorage.setItem('mvsticky.skip-next-board-sync','1')}
function returnToBoard(){markReturnWithoutSync();void router.replace('/board')}
let idleTimer=0,mediaWasActive=false
function clearIdle(){window.clearTimeout(idleTimer)}
function scheduleHome(){clearIdle();if(!mediaWasActive)return;idleTimer=window.setTimeout(()=>returnToBoard(),10000)}
function mediaState(e:Event){const state=(e as CustomEvent<{state:string}>).detail?.state;if(state==='play'){mediaWasActive=true;clearIdle()}else if(state==='pause'||state==='ended')scheduleHome()}
watch(()=>[player.noteId,player.playing,player.loading,player.currentTime] as const,([id,playing,loading,time])=>{if(id===props.id&&(playing||loading||time>0))mediaWasActive=true;if(playing||loading)clearIdle();else if(mediaWasActive)scheduleHome()})
onMounted(async()=>{window.addEventListener('mvsticky-media-state',mediaState);auth.clearExpired();if(!note.value)await notes.loadCache().catch(()=>false);if(!note.value&&auth.authenticated)try{await notes.refresh()}catch{};await hydrateOverlayImages()})
onBeforeRouteLeave((to)=>{if(to.path==='/'||to.path==='/board')markReturnWithoutSync()})
onBeforeUnmount(()=>{clearIdle();window.clearTimeout(overlaySaveTimer);window.removeEventListener('mvsticky-media-state',mediaState)})
</script>
<template>
<main class="detail-shell themed-page" :class="{'image-view-page':imageCards.length>0&&route.query.image==='1','text-view-page':textOnly,'video-view-page':videoMode}">
  <button
    v-if="!videoMode"
    class="icon-button back"
    :aria-label="t('戻る','Back')"
    :title="t('戻る','Back')"
    @click="returnToBoard"
  >←</button>

  <div v-if="notes.loading&&!note" class="loading">{{t('読み込み中…','Loading...')}}</div>
  <div v-else-if="notes.error&&!note" class="error-box">{{notes.error}}</div>

  <article
    v-else-if="note"
    class="detail-sticky"
    :class="{'image-detail-sticky':imageCards.length>0&&route.query.image==='1','video-detail-sticky':videoMode}"
    :style="{background:noteBackground(note.Color,note.Opacity),color:readableTextColor(note.Color),fontFamily:note.FontFamily||'inherit','--note-surface-bg':noteBackground(note.Color,note.Opacity),'--note-surface-fg':readableTextColor(note.Color)}"
  >
    <header v-if="!fullscreen&&!headerlessMediaMode" class="detail-sticky-header" :class="{'video-detail-header':videoMode}">
      <button
        v-if="videoMode"
        class="icon-button video-back"
        :aria-label="t('戻る','Back')"
        :title="t('戻る','Back')"
        @click="returnToBoard"
      >←</button>

      <div class="detail-title-group">
        <h1 v-if="videoMode || (note.Title?.trim() && !pcLikeTextSurface)">
          {{ videoMode ? (primaryVideo?.title || note.Title || t('無題の動画','Untitled video')) : note.Title }}
        </h1>
        <small>{{formatDate(note.CreatedAt)}}</small>
      </div>

      <div class="detail-tools detail-tools-readable">
        <button
          class="detail-action-pill"
          :aria-label="t('共有','Share')"
          :title="t('共有','Share')"
          @click="shareOpen=!shareOpen"
        >↗ <span>{{t('共有','Share')}}</span></button>

        <button
          v-if="!videoMode"
          class="detail-action-pill"
          :class="{active:overlayEditing}"
          :aria-label="t('図形編集','Edit shapes')"
          :title="t('図形編集','Edit shapes')"
          @click="toggleOverlayEditing"
        >✎ <span>{{overlayEditing?t('編集終了','Done'):t('図形編集','Shapes')}}</span></button>
      </div>
    </header>

    <section v-if="shareOpen" class="detail-share-popup">
      <button @click="shareNote('keep')">Keepへ共有</button>
      <button @click="shareNote('gmail')">Gmailへ共有</button>
      <small>{{shareStatus}}</small>
    </section>

    <section v-if="overlayEditing&&!videoMode" class="cloud-overlay-toolbar">
      <button @click="shapePopup=!shapePopup">◇ {{t('図形','Shape')}}</button>
      <button @click="addOverlayText">T {{t('文字','Text')}}</button>
      <button :style="{color:overlayColor}" @click="colorPopup=!colorPopup">● {{t('色','Color')}}</button>
      <button @click="widthPopup=!widthPopup">↕ {{t('太さ','Width')}}</button>
      <button v-if="selectedOverlay" @click="flipOverlay('x')" :title="t('左右反転','Flip horizontal')">⇆</button>
      <button v-if="selectedOverlay" @click="flipOverlay('y')" :title="t('上下反転','Flip vertical')">⇅</button>
      <button v-if="selectedOverlay?.Text" @click="setOverlayVisibility('both')">{{t('図＋文字','Shape+Text')}}</button>
      <button v-if="selectedOverlay?.Text" @click="setOverlayVisibility('text-only')">{{t('文字だけ','Text')}}</button>
      <button v-if="selectedOverlay?.Text" @click="setOverlayVisibility('shape-only')">{{t('図形だけ','Shape')}}</button>
      <button v-if="selectedOverlay" class="danger" @click="removeOverlay">{{t('削除','Delete')}}</button>
      <span>{{overlaySaving?t('保存中…','Saving...'):overlayStatus}}</span>
    </section>

    <section v-if="shapePopup&&overlayEditing" class="cloud-overlay-popup shape-popup">
      <button v-for="s in OVERLAY_SHAPES" :key="s.kind" :class="{active:pendingShape===s.kind}" @click="chooseShape(s.kind)">
        <b>{{s.glyph}}</b>{{s.label}}
      </button>
    </section>

    <section v-if="colorPopup&&overlayEditing" class="cloud-overlay-popup color-popup">
      <button v-for="c in OVERLAY_COLORS" :key="c" :style="{background:c}" :aria-label="c" @click="setOverlayColor(c)"/>
    </section>

    <section v-if="widthPopup&&overlayEditing" class="cloud-overlay-popup width-popup">
      <button v-for="w in OVERLAY_WIDTHS" :key="w" @click="setOverlayWidth(w)">{{w}}</button>
    </section>

    <section v-if="textEditorOpen" class="cloud-overlay-text-dialog">
      <textarea v-model="textDraft" rows="3" :placeholder="t('文字を入力','Enter text')"></textarea>
      <button @click="applyOverlayText">OK</button>
      <button @click="textEditorOpen=false">{{t('キャンセル','Cancel')}}</button>
    </section>

    <section class="detail-scroll" :class="{'video-detail-scroll':videoMode,'overlay-editing':overlayEditing}">
      <section
        class="cloud-overlay-surface"
        :class="{'pc-like-text-surface':pcLikeTextSurface,'drawing-shape':overlayEditing&&pendingShape}"
        :style="{background:noteBackground(note.Color,note.Opacity),color:readableTextColor(note.Color),fontFamily:note.FontFamily||'inherit'}"
        @pointerdown="overlayDown"
        @pointermove="overlayMove"
        @pointerup="overlayUp"
        @pointercancel="overlayUp"
      >
        <OverlayLayer
          v-if="overlayItems.length||overlayEditing"
          class="cloud-detail-overlay"
          :items="overlayItems"
          :mode="overlayEditing?'shape':'display'"
          :selected-id="selectedOverlayId"
          :interactive="overlayEditing"
          :selection-disabled="Boolean(pendingShape)"
          :source-width="overlaySourceWidth"
          :source-height="overlaySourceHeight"
          @select="selectedOverlayId=$event"
          @change="overlayChanged"
        />

        <section v-if="videoMode&&primaryVideo" class="video-detail-player" :aria-label="t('動画再生','Video playback')">
          <MediaGestureViewer
            :note-id="note.NoteId"
            :media="primaryVideo.media"
            :title="note.Title||primaryVideo.title"
            kind="video"
            :autoplay="true"
            @fullscreen-change="fullscreen=$event"
          />
        </section>

        <template v-else>
          <div class="pc-note-body-copy">
            <h2 v-if="showInlineTitle" class="pc-note-inline-title">{{note.Title}}</h2>
            <p v-if="note.Text" class="body-text pc-note-inline-body">{{note.Text}}</p>

            <section v-if="imageCards.length" class="detail-image-list" :aria-label="t('画像一覧','Image list')">
              <ZoomableMediaImage
                v-for="item in imageCards"
                :key="item.media.RelativePath"
                :note-id="note.NoteId"
                :media="item.media"
                :title="note.Title||item.title"
              />
            </section>

            <section v-if="audioCards.length" class="detail-audio-list" :aria-label="t('音楽一覧','Audio list')">
              <button
                v-for="item in audioCards"
                :key="item.media.RelativePath"
                class="detail-audio-card"
                :class="{active:player.current?.RelativePath===item.media.RelativePath}"
                @click="playAudio(item.media)"
              >
                <span class="detail-audio-fallback">♪</span>
                <MediaTagThumb v-if="item.image" :media="item.image" :alt="item.title"/>
                <strong>{{item.title}}</strong>
              </button>
            </section>

            <section v-if="otherBlocks.length" class="attachment-grid">
              <article v-for="block in otherBlocks" :key="block.Id" class="attachment-tile">
                <MediaTagThumb v-if="blockTagImage(block.Id)" class="detail-hero-tag" :media="blockTagImage(block.Id)" :alt="block.Title||block.Type"/>
                <div v-else class="attachment-icon" aria-hidden="true">{{block.Type==='Url'?'↗':'▣'}}</div>
                <h3>{{block.Title||block.Type}}</h3>
                <a v-if="block.Type==='Url'&&safeExternalUrl(block.Source)" :href="safeExternalUrl(block.Source)!" target="_blank" rel="noopener noreferrer">{{t('開く','Open')}}</a>
                <MediaBlock v-for="m in blockMedia(block.Id)" :key="m.RelativePath" :media="m" :autoplay="m.RelativePath===autoplayVideoPath"/>
              </article>
            </section>

            <section v-if="orphanMedia.length" class="attachment-grid">
              <article v-for="m in orphanMedia" :key="m.RelativePath" class="attachment-tile">
                <div class="attachment-icon">▣</div>
                <h3>{{m.RelativePath.split('/').pop()}}</h3>
                <MediaBlock :media="m"/>
              </article>
            </section>
          </div>
        </template>
      </section>
    </section>

    <footer v-if="!fullscreen" class="detail-meta">
      <span>{{t('作成','Created')}} {{formatDate(note.CreatedAt)}}</span>
      <span>Cloud {{formatDate(note.TransferredAtUtc)}}</span>
      <span>v{{note.ApplicationVersion||'-'}}</span>
    </footer>
  </article>

  <div v-else class="error-box">{{t('付箋が見つかりません。','Note not found.')}}</div>
</main>
</template>
