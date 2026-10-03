import{describe,expect,it}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.4.56 iPhone playback control offset',()=>{
 it('moves fullscreen playback controls thirty pixels above the iPhone bottom safe area',()=>{const s=read('src/style.css');expect(s).toContain('@supports (-webkit-touch-callout:none)');expect(s).toContain('bottom:calc(max(8px,env(safe-area-inset-bottom)) + 30px)')})
})
