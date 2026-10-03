import{describe,expect,it}from'vitest'
import{readFileSync}from'node:fs'
import{join}from'node:path'
const read=(p:string)=>readFileSync(join(process.cwd(),p),'utf8')
describe('v0.4.59 single-column add palette',()=>{
 it('keeps every add action while returning the palette to one column',()=>{const vue=read('src/components/BottomDrawer.vue');for(const x of ['📝','🎙️','🎧','📷','🎦','🎞️','📎'])expect(vue).toContain(x);const css=read('src/style.css');expect(css).toContain('.add-fan{right:14px;bottom:88px;display:flex;flex-direction:column-reverse');expect(css).not.toContain('grid-template-columns:repeat(2,clamp(64px,18vw,76px))')})
 it('moves the palette lower on narrow phones',()=>{const css=read('src/style.css');expect(css).toContain('.add-fan{right:9px;bottom:82px;gap:6px}')})
})
