<script setup lang="ts">
import { computed,onBeforeUnmount,onMounted,ref,watch } from 'vue'
import { useRoute,useRouter } from 'vue-router'
import { useLocalNotesStore } from '../stores/localNotes'
import OverlayLayer from '../components/OverlayLayer.vue'
import { OVERLAY_COLORS,OVERLAY_SHAPES,OVERLAY_WIDTHS,newOverlay,type LocalOverlayItem,type OverlayKind } from '../services/overlayModel'
import { renderLocalNote,shareLocalNoteVisual } from '../services/pwaNoteShare'
import { t } from '../services/i18n'
const route=useRoute(),router=useRouter(),store=useLocalNotesStore(),id=String(route.params.id||'')
const note=computed(()=>store.notes.find(n=>n.localNoteId===id))
const title=ref(''),body=ref(''),mode=ref<'display'|'text'|'shape'|'image'>('display'),selectedId=ref(''),shapePopup=ref(false),colorPopup=ref(false),widthPopup=ref(false),imageInput=ref<HTMLInputElement>(),saving=ref(false),shareStatus=ref('')
const items=computed<LocalOverlayItem[]>(()=>note.value?.overlayItems??[])
const selected=computed(()=>items.value.find(x=>x.Id===selectedId.value))
const currentColor=ref('#ff6a00'),currentWidth=ref(3),fontFamily=ref(localStorage.getItem('mvsticky.overlay.font')||'Yu Gothic UI'),fontSize=ref(Number(localStorage.getItem('mvsticky.overlay.fontSize')||18))
const textEditorOpen=ref(false),textDraft=ref('')
const fontChoices=['Yu Gothic UI','Meiryo','system-ui','Arial','serif','monospace']
const pendingKind=ref<Exclude<OverlayKind,'Text'|'Image'>|''>('')
let drawing:null|{item:LocalOverlayItem;startX:number;startY:number;points:Array<{x:number;y:number}>}=null
const baseImageUrl=ref('')
function refreshBaseImage(){if(baseImageUrl.value)URL.revokeObjectURL(baseImageUrl.value);const blob=note.value?.attachments.find(a=>a.type.startsWith('image/'))?.blob;baseImageUrl.value=blob?URL.createObjectURL(blob):''}
let saveTimer=0
function queueSave(){window.clearTimeout(saveTimer);saveTimer=window.setTimeout(()=>void saveNow(),180)}
async function saveNow(){const n=note.value;if(!n||saving.value)return;saving.value=true;try{n.title=title.value;n.body=body.value;n.updatedAt=new Date().toISOString();n.syncState=n.syncState==='synced'?'ready-to-send':n.syncState;await store.update(n)}finally{saving.value=false}}
function enter(next:typeof mode.value){mode.value=mode.value===next?'display':next;selectedId.value='';shapePopup.value=false;colorPopup.value=false;widthPopup.value=false}
function chooseShape(kind:Exclude<OverlayKind,'Text'|'Image'>){pendingKind.value=pendingKind.value===kind?'':kind;selectedId.value='';shapePopup.value=false}
function stagePoint(e:PointerEvent){const el=e.currentTarget as HTMLElement,rect=el.getBoundingClientRect();return{x:Math.max(0,e.clientX-rect.left),y:Math.max(0,e.clientY-rect.top)}}
function stageDown(e:PointerEvent){if(mode.value!=='shape'||!pendingKind.value||!note.value)return;if((e.target as HTMLElement).closest('.pwa-overlay-object'))return;const p=stagePoint(e);const item=newOverlay(pendingKind.value,p.x,p.y,8,8);item.StrokeColor=currentColor.value;item.StrokeThickness=currentWidth.value;if(item.Kind==='Line')item.Points=[{X:0,Y:0.5},{X:1,Y:0.5}];if(item.Kind==='Freehand')item.Points=[{X:0,Y:0}];note.value.overlayItems=[...(note.value.overlayItems??[]),item];selectedId.value=item.Id;drawing={item,startX:p.x,startY:p.y,points:[p]};(e.currentTarget as HTMLElement).setPointerCapture?.(e.pointerId);e.preventDefault()}
function stageMove(e:PointerEvent){if(!drawing)return;const p=stagePoint(e),d=drawing,item=d.item;if(item.Kind==='Freehand'){if(Math.hypot(p.x-d.points[d.points.length-1].x,p.y-d.points[d.points.length-1].y)<2)return;d.points.push(p);const minX=Math.min(...d.points.map(x=>x.x)),minY=Math.min(...d.points.map(x=>x.y)),maxX=Math.max(...d.points.map(x=>x.x)),maxY=Math.max(...d.points.map(x=>x.y));item.X=minX;item.Y=minY;item.Width=Math.max(8,maxX-minX);item.Height=Math.max(8,maxY-minY);item.Points=d.points.map(x=>({X:(x.x-minX)/item.Width,Y:(x.y-minY)/item.Height}))}else{const x=Math.min(d.startX,p.x),y=Math.min(d.startY,p.y);let w=Math.max(8,Math.abs(p.x-d.startX)),h=Math.max(8,Math.abs(p.y-d.startY));if(item.Kind==='Circle'){const s=Math.max(8,Math.min(w,h));w=s;h=s}item.X=x;item.Y=y;item.Width=w;item.Height=h;if(item.Kind==='Line')item.Points=[{X:d.startX<=p.x?0:1,Y:d.startY<=p.y?0:1},{X:d.startX<=p.x?1:0,Y:d.startY<=p.y?1:0}]} }
function stageUp(){if(!drawing)return;drawing=null;queueSave()}
function addText(){const s=selected.value;textDraft.value=s?.Text||'';if(s?.TextFontFamily)fontFamily.value=s.TextFontFamily;if(s?.TextFontSize)fontSize.value=s.TextFontSize;textEditorOpen.value=true}
function applyText(){const n=note.value;if(!n)return;const target=selected.value??newOverlay('Text',40,100,180,70);target.Text=textDraft.value;target.StrokeColor=currentColor.value;target.TextFontFamily=fontFamily.value||'Yu Gothic UI';target.TextFontSize=Math.max(8,Math.min(72,Number(fontSize.value)||18));target.VisibilityMode=target.Kind==='Text'?'text-only':target.VisibilityMode;if(!selected.value)n.overlayItems=[...(n.overlayItems??[]),target];selectedId.value=target.Id;localStorage.setItem('mvsticky.overlay.font',target.TextFontFamily);localStorage.setItem('mvsticky.overlay.fontSize',String(target.TextFontSize));textEditorOpen.value=false;queueSave()}
function setColor(c:string){currentColor.value=c;if(selected.value&&selected.value.Kind!=='Image')selected.value.StrokeColor=c;colorPopup.value=false;queueSave()}
function customColor(e:Event){setColor((e.target as HTMLInputElement).value)}
function setWidth(w:number){currentWidth.value=w;if(selected.value&&selected.value.Kind!=='Image')selected.value.StrokeThickness=w;widthPopup.value=false;queueSave()}
function changed(next:LocalOverlayItem[]){if(note.value)note.value.overlayItems=next;queueSave()}
function removeSelected(){const n=note.value;if(!n||!selectedId.value)return;n.overlayItems=(n.overlayItems??[]).filter(x=>x.Id!==selectedId.value);selectedId.value='';queueSave()}
function flip(axis:'x'|'y'){const s=selected.value;if(!s)return;if(axis==='x')s.FlipHorizontal=!s.FlipHorizontal;else s.FlipVertical=!s.FlipVertical;queueSave()}
function visibility(v:'both'|'shape-only'|'text-only'){if(!selected.value)return;selected.value.VisibilityMode=v;queueSave()}
async function addImage(e:Event){const file=(e.target as HTMLInputElement).files?.[0];(e.target as HTMLInputElement).value='';if(!file||!note.value)return;const item=newOverlay('Image',28,70,220,160);item.ImageBlob=new Blob([file],{type:file.type||'image/png'});item.ImagePath=file.name;note.value.overlayItems=[...(note.value.overlayItems??[]),item];selectedId.value=item.Id;queueSave()}
async function share(target:'keep'|'gmail'){if(!note.value)return;shareStatus.value=t('共有画像を作成しています…','Creating share image...');try{await shareLocalNoteVisual(note.value,target);shareStatus.value=t('共有画面を開きました','Share sheet opened')}catch(e){shareStatus.value=e instanceof Error?e.message:String(e)}}
async function back(){await saveNow();if(note.value?.overlayItems?.length){try{note.value.preview=await renderLocalNote(note.value);await store.update(note.value)}catch{}}await router.replace('/board')}
onMounted(async()=>{if(!store.loaded)await store.load();if(!note.value)return router.replace('/board');title.value=note.value.title;body.value=note.value.body;refreshBaseImage()})
onBeforeUnmount(()=>{if(baseImageUrl.value)URL.revokeObjectURL(baseImageUrl.value)})
watch(selected,s=>{if(!s||s.Kind==='Image')return;currentColor.value=s.StrokeColor||currentColor.value;currentWidth.value=s.StrokeThickness||currentWidth.value;if(s.TextFontFamily)fontFamily.value=s.TextFontFamily;if(s.TextFontSize)fontSize.value=s.TextFontSize})
watch([title,body],queueSave)
</script>
<template><main v-if="note" class="local-overlay-editor"><header><button class="icon-button" @click="back">←</button><input v-model="title" class="overlay-title"><span v-if="saving">保存中</span></header>
<section class="overlay-stage" :class="{'drawing-shape':mode==='shape'&&pendingKind}" :style="{background:'#d8f5e8'}" @pointerdown="stageDown" @pointermove="stageMove" @pointerup="stageUp" @pointercancel="stageUp"><img v-if="baseImageUrl" class="overlay-base-image" :src="baseImageUrl" alt=""><textarea v-model="body" class="overlay-text-editor" :class="{muted:mode!=='text'&&mode!=='display'}" :readonly="mode!=='text'" placeholder="メモ"></textarea><OverlayLayer :items="items" :mode="mode==='image'?'image':mode==='shape'?'shape':'display'" :selected-id="selectedId" :interactive="mode==='shape'||mode==='image'" @select="selectedId=$event" @change="changed"/></section>
<nav class="overlay-mode-bar"><button :class="{active:mode==='text'}" @click="enter('text')">文✏️</button><button :class="{active:mode==='shape'}" @click="enter('shape')">図📝</button><button :class="{active:mode==='image'}" @click="enter('image')">絵🎨</button></nav>
<section v-if="mode==='shape'" class="overlay-tool-bar"><button @click="shapePopup=!shapePopup">◇<small>図形</small></button><button @click="addText">T<small>文字</small></button><button :style="{color:currentColor}" @click="colorPopup=!colorPopup">●<small>色</small></button><button @click="widthPopup=!widthPopup">↕<small>サイズ</small></button></section>
<section v-if="shapePopup&&mode==='shape'" class="overlay-shape-popup"><button v-for="s in OVERLAY_SHAPES" :key="s.kind" :class="{active:pendingKind===s.kind}" @click="chooseShape(s.kind)"><b>{{s.glyph}}</b><span>{{s.label}}</span></button></section>
<section v-if="colorPopup&&mode==='shape'" class="overlay-color-popup"><button v-for="c in OVERLAY_COLORS" :key="c" :style="{background:c}" @click="setColor(c)"/><input type="color" :value="currentColor" @input="customColor"></section>
<section v-if="widthPopup&&mode==='shape'" class="overlay-width-popup"><button v-for="w in OVERLAY_WIDTHS" :key="w" @click="setWidth(w)">{{w}}</button></section>
<section v-if="selected&&mode==='shape'" class="overlay-selected-actions"><button @click="flip('x')">左右反転</button><button @click="flip('y')">上下反転</button><button @click="visibility('both')">図＋文字</button><button @click="visibility('text-only')">文字だけ</button><button @click="visibility('shape-only')">図形だけ</button><button class="danger" @click="removeSelected">削除</button></section>
<section v-if="mode==='image'" class="overlay-image-actions"><button @click="imageInput?.click()">＋ イメージ追加</button><button v-if="selected?.Kind==='Image'" class="danger" @click="removeSelected">選択画像を削除</button><input ref="imageInput" hidden type="file" accept="image/*" @change="addImage"></section>
<section v-if="textEditorOpen" class="overlay-text-dialog" role="dialog" aria-modal="true"><h2>図形文字</h2><textarea v-model="textDraft" rows="4" placeholder="文字を入力"></textarea><label>フォント<select v-model="fontFamily"><option v-for="f in fontChoices" :key="f" :value="f">{{f}}</option></select></label><label>サイズ<input v-model.number="fontSize" type="number" min="8" max="72"></label><p>文字色は現在の図形色を使います。</p><div><button @click="applyText">OK</button><button @click="textEditorOpen=false">キャンセル</button></div></section>
<footer class="overlay-share-bar"><button @click="share('keep')">Keepへ共有</button><button @click="share('gmail')">Gmailへ共有</button><span>{{shareStatus}}</span></footer></main>
</template>
