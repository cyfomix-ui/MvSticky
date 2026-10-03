<script setup lang="ts">
import { computed,onBeforeUnmount,ref,watch } from 'vue'
import type { LocalOverlayItem,OverlayKind } from '../services/overlayModel'
const props=withDefaults(defineProps<{items:LocalOverlayItem[];mode?:'display'|'shape'|'image';selectedId?:string;interactive?:boolean;selectionDisabled?:boolean;sourceWidth?:number;sourceHeight?:number}>(),{mode:'display',selectedId:'',interactive:false,selectionDisabled:false,sourceWidth:0,sourceHeight:0})
const emit=defineEmits<{select:[id:string];change:[items:LocalOverlayItem[]]}>()
const urls=ref<Record<string,string>>({})
function refreshUrls(){for(const url of Object.values(urls.value))URL.revokeObjectURL(url);const next:Record<string,string>={};for(const item of props.items)if(item.Kind==='Image'&&item.ImageBlob)next[item.Id]=URL.createObjectURL(item.ImageBlob);urls.value=next}
watch(()=>props.items.map(x=>`${x.Id}:${x.ImageBlob?.size??0}`).join('|'),refreshUrls,{immediate:true})
onBeforeUnmount(()=>{for(const url of Object.values(urls.value))URL.revokeObjectURL(url)})
function pts(item:LocalOverlayItem){return (item.Points??[]).map(p=>`${p.X*100},${p.Y*100}`).join(' ')}
function arrow(kind:OverlayKind){return kind==='ArrowUp'?'50,0 100,45 70,45 70,100 30,100 30,45 0,45':kind==='ArrowDown'?'30,0 70,0 70,55 100,55 50,100 0,55 30,55':kind==='ArrowLeft'?'0,50 45,0 45,30 100,30 100,70 45,70 45,100':'0,30 55,30 55,0 100,50 55,100 55,70 0,70'}
function transform(item:LocalOverlayItem){return `scale(${item.FlipHorizontal?-1:1},${item.FlipVertical?-1:1})`}
function objectStyle(item:LocalOverlayItem){if(props.sourceWidth>0&&props.sourceHeight>0)return{left:`${item.X/props.sourceWidth*100}%`,top:`${item.Y/props.sourceHeight*100}%`,width:`${item.Width/props.sourceWidth*100}%`,height:`${item.Height/props.sourceHeight*100}%`,opacity:String(item.Opacity??1),zIndex:item.Kind==='Image'?1:2};return{left:`${item.X}px`,top:`${item.Y}px`,width:`${item.Width}px`,height:`${item.Height}px`,opacity:String(item.Opacity??1),zIndex:item.Kind==='Image'?1:2}}
function sourceDelta(e:PointerEvent){const rect=(e.currentTarget as Element).closest('.pwa-overlay-layer')?.getBoundingClientRect();return{x:rect&&props.sourceWidth>0?props.sourceWidth/Math.max(1,rect.width):1,y:rect&&props.sourceHeight>0?props.sourceHeight/Math.max(1,rect.height):1}}
const shown=computed(()=>[...props.items].sort((a,b)=>(a.Kind==='Image'?0:1)-(b.Kind==='Image'?0:1)))
function muted(item:LocalOverlayItem){return props.mode==='shape'?item.Kind==='Image':props.mode==='image'?item.Kind!=='Image':false}
let drag:null|{id:string,startX:number;startY:number;x:number;y:number,w:number;h:number;resize:boolean}=null
function down(e:PointerEvent,item:LocalOverlayItem,resize=false){if(!props.interactive||props.selectionDisabled)return;if((props.mode==='shape'&&item.Kind==='Image')||(props.mode==='image'&&item.Kind!=='Image'))return;e.stopPropagation();(e.currentTarget as Element).setPointerCapture?.(e.pointerId);emit('select',item.Id);drag={id:item.Id,startX:e.clientX,startY:e.clientY,x:item.X,y:item.Y,w:item.Width,h:item.Height,resize}}
function move(e:PointerEvent){if(!drag)return;const item=props.items.find(x=>x.Id===drag!.id);if(!item)return;const scale=sourceDelta(e),dx=(e.clientX-drag.startX)*scale.x,dy=(e.clientY-drag.startY)*scale.y;if(drag.resize){item.Width=Math.max(28,drag.w+dx);item.Height=Math.max(28,drag.h+dy);if(item.Kind==='Circle'){const s=Math.max(28,Math.max(item.Width,item.Height));item.Width=s;item.Height=s}}else{item.X=Math.max(0,drag.x+dx);item.Y=Math.max(0,drag.y+dy)}emit('change',[...props.items])}
function up(){drag=null}
</script>
<template>
<div class="pwa-overlay-layer" :class="{interactive,'selection-disabled':selectionDisabled}" @pointermove="move" @pointerup="up" @pointercancel="up">
  <div v-for="item in shown" :key="item.Id" class="pwa-overlay-object" :class="{selected:selectedId===item.Id,muted:muted(item)}" :style="objectStyle(item)" @pointerdown="down($event,item,false)">
    <img v-if="item.Kind==='Image'&&urls[item.Id]" :src="urls[item.Id]" alt="" draggable="false">
    <svg v-else viewBox="0 0 100 100" preserveAspectRatio="none" :style="{transform:transform(item),transformOrigin:'center'}">
      <g v-if="!['text-only','TextOnly'].includes(item.VisibilityMode??'both')" fill="none" :stroke="item.StrokeColor" :stroke-width="item.StrokeThickness" vector-effect="non-scaling-stroke" stroke-linejoin="round" stroke-linecap="round">
        <rect v-if="item.Kind==='Rectangle'" x="1" y="1" width="98" height="98"/>
        <rect v-else-if="item.Kind==='RoundedRectangle'" x="1" y="1" width="98" height="98" rx="10" ry="10"/>
        <ellipse v-else-if="item.Kind==='Circle'||item.Kind==='Ellipse'" cx="50" cy="50" rx="48" ry="48"/>
        <polyline v-else-if="item.Kind==='Freehand'||item.Kind==='Line'" :points="pts(item)"/>
        <polygon v-else-if="['ArrowUp','ArrowDown','ArrowLeft','ArrowRight'].includes(item.Kind)" :points="arrow(item.Kind)"/>
        <path v-else-if="item.Kind==='Callout'" d="M18 10 H82 Q90 10 90 18 V50 Q90 58 82 58 H58 L44 78 40 58 H18 Q10 58 10 50 V18 Q10 10 18 10 Z"/>
      </g>
      <text v-if="item.Text&&!['shape-only','ShapeOnly'].includes(item.VisibilityMode??'both')" x="50" y="50" dominant-baseline="middle" text-anchor="middle" :fill="item.StrokeColor" :font-family="item.TextFontFamily" :font-size="Math.min(32,Math.max(8,item.TextFontSize))" style="white-space:pre-wrap">{{item.Text}}</text>
    </svg>
    <button v-if="interactive&&selectedId===item.Id" class="overlay-resize-handle" aria-label="サイズ変更" @pointerdown.stop="down($event,item,true)"/>
  </div>
</div>
</template>
