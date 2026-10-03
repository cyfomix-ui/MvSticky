import { deleteValue, loadPlacements, savePlacement, type BoardPlacement } from './storage'

const finite=(v:unknown)=>typeof v==='number'&&Number.isFinite(v)
export class BoardLayoutRepository {
  async load(){ return await loadPlacements() }
  async save(p:BoardPlacement){ p.updatedAt=new Date().toISOString(); await savePlacement(p) }
  async remove(noteId:string){ await deleteValue('placements',noteId) }
  normalize(items:BoardPlacement[]){
    return [...items].sort((a,b)=>(a.zIndex??0)-(b.zIndex??0)||a.noteId.localeCompare(b.noteId)).map((p,i)=>({...p,zIndex:i+1}))
  }
  isValid(p:BoardPlacement){return Boolean(p?.noteId)&&finite(p.x)&&finite(p.y)&&finite(p.rotation)&&finite(p.zIndex)&&p.x>=-80&&p.y>=-80&&Math.abs(p.x)<100000&&Math.abs(p.y)<100000}
  adapt(p:BoardPlacement,width:number,height:number,noteWidth=150,noteHeight=195){
    const oldW=finite(p.viewportWidth)&&p.viewportWidth!>0?p.viewportWidth!:width
    const oldH=finite(p.viewportHeight)&&p.viewportHeight!>0?p.viewportHeight!:height
    const x=p.x*(width/oldW),y=p.y*(height/oldH)
    return {...p,page:Math.max(0,Math.floor(p.page??0)),x:Math.max(4,Math.min(Math.max(4,width-noteWidth-4),x)),y:Math.max(4,Math.min(Math.max(4,height-noteHeight-90),y)),viewportWidth:width,viewportHeight:height}
  }
  isCollapsed(items:BoardPlacement[],width:number,height:number){
    if(items.length<3)return false
    const near=items.filter(p=>p.x<Math.min(180,width*.28)&&p.y<Math.min(220,height*.3)).length
    const buckets=new Map<string,number>();for(const p of items){const k=`${Math.round(p.x/28)}:${Math.round(p.y/28)}`;buckets.set(k,(buckets.get(k)||0)+1)}
    return near>=Math.max(3,Math.ceil(items.length*.65))||Math.max(...buckets.values())>=3
  }
  arrange(noteIds:string[],width:number,height:number):BoardPlacement[]{
    const cardW=150,cardH=195,gapX=Math.max(14,Math.min(34,width*.045)),gapY=22
    const cols=Math.max(1,Math.floor((width-gapX)/(cardW+gapX)))
    const rows=Math.max(1,Math.floor((Math.max(260,height)-42)/(cardH+gapY)))
    const perPage=Math.max(1,Math.min(6,cols*rows))
    return [...noteIds].map((noteId,i)=>{const slot=i%perPage,page=Math.floor(i/perPage),row=Math.floor(slot/cols),col=slot%cols;const jitter=((this.hash(noteId)%9)-4);return{noteId,page,x:gapX+col*(cardW+gapX)+jitter,y:18+row*(cardH+gapY)+Math.abs(jitter),scale:1,rotation:(this.hash(noteId)%9)-4,zIndex:i+1,pinned:false,hidden:false,viewportWidth:width,viewportHeight:height,updatedAt:new Date().toISOString()}})
  }
  private hash(s:string){let h=2166136261;for(const c of s)h=Math.imul(h^c.charCodeAt(0),16777619);return h>>>0}
  bringToFront(items:BoardPlacement[], noteId:string){const normalized=this.normalize(items);const target=normalized.find(x=>x.noteId===noteId);if(target)target.zIndex=normalized.length+1;return this.normalize(normalized)}
  sendToBack(items:BoardPlacement[], noteId:string){const ordered=this.normalize(items);const t=ordered.find(x=>x.noteId===noteId);if(t)t.zIndex=0;return this.normalize(ordered)}
  step(items:BoardPlacement[],noteId:string,direction:1|-1){const ordered=this.normalize(items);const i=ordered.findIndex(x=>x.noteId===noteId);const j=Math.max(0,Math.min(ordered.length-1,i+direction));if(i>=0&&i!==j){const z=ordered[i].zIndex;ordered[i].zIndex=ordered[j].zIndex;ordered[j].zIndex=z}return this.normalize(ordered)}
}
export const boardLayoutRepository=new BoardLayoutRepository()
