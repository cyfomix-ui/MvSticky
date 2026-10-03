import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.12 non-blocking PWA startup',()=>{
 it('allows cached account data before any Google reconnect attempt',()=>{const r=read('src/router/index.ts');const cache=r.indexOf('loadCachedBoard(auth.saved.accountHash)');expect(cache).toBeGreaterThan(-1);expect(r).not.toContain('navigator.onLine&&await auth.silentReconnect()')})
 it('keeps post-update startup local-first without automatic Drive refresh',()=>{const a=read('src/App.vue');expect(a).toContain("localStorage.removeItem('mvsticky.post-update-sync')");expect(a).toContain('notes.loadCache');expect(a).not.toContain('if(auth.authenticated)void notes.refresh().catch');expect(a).not.toContain("if(localStorage.getItem('mvsticky.post-update-sync')==='1')await finishPostUpdate(false)")})
})
