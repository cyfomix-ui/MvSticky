export type OverlayKind='Freehand'|'Line'|'Rectangle'|'RoundedRectangle'|'Circle'|'Ellipse'|'ArrowUp'|'ArrowDown'|'ArrowLeft'|'ArrowRight'|'Callout'|'Text'|'Image'
export type OverlayVisibility='both'|'shape-only'|'text-only'
export interface OverlayPoint{X:number;Y:number}
export interface CloudOverlayItem{
  Id:string;Kind:OverlayKind;X:number;Y:number;Width:number;Height:number;StrokeColor:string;StrokeThickness:number;ImagePath:string;Opacity:number;
  Text:string;TextFontFamily:string;TextFontSize:number;Points:OverlayPoint[];FlipHorizontal?:boolean;FlipVertical?:boolean;VisibilityMode?:OverlayVisibility
}
export interface LocalOverlayItem extends CloudOverlayItem{ImageBlob?:Blob}
export const OVERLAY_COLORS=['#000000','#444444','#888888','#ffffff','#ff0000','#ff6a00','#ffb800','#ffff00','#70b442','#00b45a','#11a6dc','#1684bf','#111be8','#6f35a5','#c20cba','#f05aaa']
export const OVERLAY_WIDTHS=[1,2,3,5,8,12]
export const OVERLAY_SHAPES:Array<{kind:Exclude<OverlayKind,'Text'|'Image'>;label:string;glyph:string}>=[
 {kind:'Freehand',label:'自由曲線',glyph:'✎'},{kind:'Line',label:'直線',glyph:'╱'},{kind:'Rectangle',label:'長方形',glyph:'□'},{kind:'RoundedRectangle',label:'角丸長方形',glyph:'▢'},
 {kind:'Circle',label:'真円',glyph:'○'},{kind:'Ellipse',label:'楕円',glyph:'⬭'},{kind:'ArrowUp',label:'上矢印',glyph:'↑'},{kind:'ArrowDown',label:'下矢印',glyph:'↓'},
 {kind:'ArrowLeft',label:'左矢印',glyph:'←'},{kind:'ArrowRight',label:'右矢印',glyph:'→'},{kind:'Callout',label:'吹き出し',glyph:'💬'}]
export function newOverlay(kind:OverlayKind,x=12,y=12,w=120,h=80):LocalOverlayItem{return{Id:crypto.randomUUID(),Kind:kind,X:x,Y:y,Width:w,Height:h,StrokeColor:'#ff6a00',StrokeThickness:3,ImagePath:'',Opacity:1,Text:'',TextFontFamily:'Yu Gothic UI',TextFontSize:18,Points:[],FlipHorizontal:false,FlipVertical:false,VisibilityMode:kind==='Text'?'text-only':'both'}}
export function cloudOverlay(item:LocalOverlayItem):CloudOverlayItem{const {ImageBlob:_,...rest}=item;return{...rest,Points:(item.Points??[]).map(p=>({...p}))}}
export function cloneLocalOverlay(item:LocalOverlayItem):LocalOverlayItem{return{...item,Points:(item.Points??[]).map(p=>({...p})),ImageBlob:item.ImageBlob?new Blob([item.ImageBlob],{type:item.ImageBlob.type||'image/png'}):undefined}}
