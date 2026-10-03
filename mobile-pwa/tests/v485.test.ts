import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.4.86 direct account chooser',()=>{
 it('does not reset or reload notes when chooser is cancelled',()=>{const a=read('src/stores/auth.ts');const body=a.slice(a.indexOf('async function switchAccount'),a.indexOf('async function ensureConnected'));const catchBody=body.slice(body.indexOf('catch(e)'));expect(catchBody).not.toContain('resetForAccountSwitch');expect(catchBody).not.toContain('loadCache()')})
 it('restores a saved session before routing to login and allows owned cache',()=>{const r=read('src/router/index.ts');expect(r).toContain('loadCachedBoard(auth.saved.accountHash)');expect(r).not.toContain('navigator.onLine&&await auth.silentReconnect()')})
 it('filters mixed static and dynamic import build warnings',()=>{const v=read('vite.config.ts');expect(v).toContain('customLogger:viteLogger');expect(v).toContain("includes('is dynamically imported by')")})
})
