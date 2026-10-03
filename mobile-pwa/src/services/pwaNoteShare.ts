import type { CloudNoteDocument } from '../models/cloud'
import type { LocalNote } from './localNotes'
import type { CloudOverlayItem,LocalOverlayItem } from './overlayModel'

function imageSource(blob:Blob){return createImageBitmap(blob)}
function safeFileTitle(value:string){return (value||'note').replace(/[^\w\-一-龠ぁ-んァ-ヶ]+/g,'_')}
function showShape(item:CloudOverlayItem|LocalOverlayItem){return !['text-only','TextOnly'].includes(item.VisibilityMode??'both')}
function showText(item:CloudOverlayItem|LocalOverlayItem){return !['shape-only','ShapeOnly'].includes(item.VisibilityMode??'both')}
function path(ctx:CanvasRenderingContext2D,item:CloudOverlayItem|LocalOverlayItem){
  ctx.beginPath();const k=item.Kind
  if(k==='Rectangle'||k==='RoundedRectangle')ctx.rect(item.X,item.Y,item.Width,item.Height)
  else if(k==='Circle'||k==='Ellipse')ctx.ellipse(item.X+item.Width/2,item.Y+item.Height/2,item.Width/2,item.Height/2,0,0,Math.PI*2)
  else if(k==='Line'||k==='Freehand'){const ps=item.Points??[];if(ps.length){ctx.moveTo(item.X+ps[0].X*item.Width,item.Y+ps[0].Y*item.Height);for(const p of ps.slice(1))ctx.lineTo(item.X+p.X*item.Width,item.Y+p.Y*item.Height)}}
  else{const shapes:Record<string,number[][]>={ArrowUp:[[.5,0],[1,.45],[.7,.45],[.7,1],[.3,1],[.3,.45],[0,.45]],ArrowDown:[[.3,0],[.7,0],[.7,.55],[1,.55],[.5,1],[0,.55],[.3,.55]],ArrowLeft:[[0,.5],[.45,0],[.45,.3],[1,.3],[1,.7],[.45,.7],[.45,1]],ArrowRight:[[0,.3],[.55,.3],[.55,0],[1,.5],[.55,1],[.55,.7],[0,.7]],Callout:[[.1,.1],[.9,.1],[.9,.58],[.58,.58],[.44,.78],[.4,.58],[.1,.58]]};const ps=shapes[k];if(ps){ctx.moveTo(item.X+ps[0][0]*item.Width,item.Y+ps[0][1]*item.Height);for(const p of ps.slice(1))ctx.lineTo(item.X+p[0]*item.Width,item.Y+p[1]*item.Height);ctx.closePath()}}
  ctx.strokeStyle=item.StrokeColor;ctx.lineWidth=item.StrokeThickness;ctx.lineJoin='round';ctx.lineCap='round';ctx.stroke()
}
function drawOverlayText(ctx:CanvasRenderingContext2D,item:CloudOverlayItem|LocalOverlayItem){if(!item.Text||!showText(item))return;ctx.fillStyle=item.StrokeColor;ctx.font=`${item.TextFontSize||18}px ${item.TextFontFamily||'sans-serif'}`;ctx.textAlign='center';ctx.textBaseline='middle';ctx.fillText(item.Text,item.X+item.Width/2,item.Y+item.Height/2,Math.max(8,item.Width-8))}
async function drawLocalOverlays(ctx:CanvasRenderingContext2D,items:LocalOverlayItem[]){for(const item of [...items].sort((a,b)=>(a.Kind==='Image'?0:1)-(b.Kind==='Image'?0:1))){ctx.save();ctx.globalAlpha=item.Opacity??1;ctx.translate(item.X+item.Width/2,item.Y+item.Height/2);ctx.scale(item.FlipHorizontal?-1:1,item.FlipVertical?-1:1);ctx.translate(-(item.X+item.Width/2),-(item.Y+item.Height/2));if(item.Kind==='Image'&&item.ImageBlob){try{const bmp=await imageSource(item.ImageBlob);ctx.drawImage(bmp,item.X,item.Y,item.Width,item.Height);bmp.close()}catch{}}else{if(showShape(item))path(ctx,item);drawOverlayText(ctx,item)}ctx.restore()}}
function drawNormalText(ctx:CanvasRenderingContext2D,title:string,body:string,fontFamily='sans-serif',fontColor='#202020',titleSize=34,bodySize=28){ctx.textAlign='left';ctx.textBaseline='alphabetic';ctx.fillStyle=fontColor;ctx.font=`bold ${titleSize}px ${fontFamily}`;ctx.fillText(title||'MvSticky',32,54,650);ctx.font=`${bodySize}px ${fontFamily}`;for(const [i,line] of (body||'').split(/\r?\n/).slice(0,18).entries())ctx.fillText(line,32,110+i*38,650)}

export async function renderLocalNote(note:LocalNote){
  const canvas=document.createElement('canvas');canvas.width=720;canvas.height=960;const ctx=canvas.getContext('2d')!;ctx.fillStyle='#d8f5e8';ctx.fillRect(0,0,canvas.width,canvas.height)
  const baseImage=note.attachments.find(a=>a.type.startsWith('image/'))?.blob;if(baseImage){try{const bmp=await imageSource(baseImage);const r=Math.max(canvas.width/bmp.width,canvas.height/bmp.height),w=bmp.width*r,h=bmp.height*r;ctx.drawImage(bmp,(canvas.width-w)/2,(canvas.height-h)/2,w,h);bmp.close();ctx.fillStyle='rgba(255,255,255,.10)';ctx.fillRect(0,0,canvas.width,canvas.height)}catch{}}
  ctx.save();ctx.scale(canvas.width/360,canvas.height/520);await drawLocalOverlays(ctx,note.overlayItems??[]);ctx.restore();drawNormalText(ctx,note.title,note.body)
  return await new Promise<Blob>((resolve,reject)=>canvas.toBlob(b=>b?resolve(b):reject(new Error('画像を作成できませんでした')),'image/png'))
}
export async function renderCloudNoteVisual(note:CloudNoteDocument,loadMedia:(path:string)=>Promise<{blob:Blob}|any>){
  const canvas=document.createElement('canvas');canvas.width=720;canvas.height=960;const ctx=canvas.getContext('2d')!;ctx.fillStyle=note.Color||'#d8f5e8';ctx.fillRect(0,0,canvas.width,canvas.height)
  const primary=note.Media.find(m=>m.Category==='Image'||m.MimeType?.startsWith('image/'));if(primary){try{const r=await loadMedia(primary.RelativePath),bmp=await createImageBitmap(r.blob);const scale=Math.max(canvas.width/bmp.width,canvas.height/bmp.height),w=bmp.width*scale,h=bmp.height*scale;ctx.drawImage(bmp,(canvas.width-w)/2,(canvas.height-h)/2,w,h);bmp.close()}catch{}}
  const sx=canvas.width/Math.max(1,note.Width||360),sy=canvas.height/Math.max(1,note.Height||520);ctx.save();ctx.scale(sx,sy)
  for(const raw of note.OverlayItems??[]){const item=raw as CloudOverlayItem;ctx.save();ctx.globalAlpha=item.Opacity??1;ctx.translate(item.X+item.Width/2,item.Y+item.Height/2);ctx.scale(item.FlipHorizontal?-1:1,item.FlipVertical?-1:1);ctx.translate(-(item.X+item.Width/2),-(item.Y+item.Height/2));if(item.Kind==='Image'){const ref=note.Media.find(m=>m.BlockId===item.Id&&m.Category==='OverlayImage')||note.Media.find(m=>m.RelativePath===item.ImagePath);if(ref){try{const r=await loadMedia(ref.RelativePath),bmp=await createImageBitmap(r.blob);ctx.drawImage(bmp,item.X,item.Y,item.Width,item.Height);bmp.close()}catch{}}}else{if(showShape(item))path(ctx,item);drawOverlayText(ctx,item)}ctx.restore()}ctx.restore()
  drawNormalText(ctx,note.Title,note.Text,note.FontFamily||'sans-serif',note.FontColor||'#202020',Math.max(26,note.TitleFontSize||30),Math.max(18,note.FontSize||24))
  return await new Promise<Blob>((resolve,reject)=>canvas.toBlob(b=>b?resolve(b):reject(new Error('共有画像を作成できませんでした')),'image/png'))
}
async function shareBlob(blob:Blob,title:string,target:'keep'|'gmail'){
  const file=new File([blob],`MvSticky-${safeFileTitle(title)}.png`,{type:'image/png'});const nav=navigator as Navigator&{canShare?:(data:ShareData)=>boolean}
  if(nav.share&&(!nav.canShare||nav.canShare({files:[file]}))){try{await nav.share({title:title||'MvSticky',text:target==='keep'?'MvSticky → Keep':'MvSticky → Gmail',files:[file]});return}catch(error){if(error instanceof DOMException&&error.name==='AbortError')throw new Error('共有をキャンセルしました。');throw error}}
  const ClipboardItemCtor=(window as any).ClipboardItem;if(navigator.clipboard?.write&&ClipboardItemCtor){await navigator.clipboard.write([new ClipboardItemCtor({'image/png':blob})]);throw new Error('画像をクリップボードへコピーしました。共有先で貼り付けてください。')}
  throw new Error('この端末では画像共有を利用できません。')
}
export async function shareLocalNoteVisual(note:LocalNote,target:'keep'|'gmail'){await shareBlob(await renderLocalNote(note),note.title,target)}
export async function shareCloudNoteVisual(note:CloudNoteDocument,target:'keep'|'gmail',loadMedia:(path:string)=>Promise<{blob:Blob}|any>){await shareBlob(await renderCloudNoteVisual(note,loadMedia),note.Title,target)}
