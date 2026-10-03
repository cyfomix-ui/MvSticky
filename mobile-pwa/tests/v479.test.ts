import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.4.79 Google account isolation',()=>{
 it('places the Drive refresh below the account avatar',()=>{const c=read('src/components/AccountToolbar.vue');expect(c.indexOf('account-avatar-button')).toBeLessThan(c.indexOf('account-refresh-button'));expect(c).toContain('Googleアカウントを選択');expect(c).toContain('Google Driveを更新')})
 it('forces account selection without a reconnect hint',()=>{const g=read('src/services/googleIdentity.ts');expect(g).toContain("options.mode==='switch-account'?'select_account':''");expect(g).toContain("options.mode==='reconnect'?(options.hint||undefined):undefined")})
 it('does not revoke during normal account switching',()=>{const a=read('src/stores/auth.ts');const switchBody=a.slice(a.indexOf('async function switchAccount'),a.indexOf('async function ensureConnected'));expect(switchBody).not.toContain('revokeToken(');expect(a.slice(a.indexOf('async function disconnectGoogle'))).toContain('revokeToken(token)')})
 it('scopes local state and quarantines unowned legacy cache',()=>{const s=read('src/services/storage.ts');expect(s).toContain('account:${activeStorageAccount}');expect(s).toContain("putValue('quarantine','legacy:manifest'");expect(read('src/stores/notes.ts')).not.toContain('loadSoleCachedBoard')})
 it('does not cache Google API responses in the service worker',()=>{const v=read('vite.config.ts');expect(v).not.toContain('googleapis.com');expect(v).not.toContain('accounts.google.com')})
})
