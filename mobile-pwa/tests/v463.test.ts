import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.4.63 transfer browsing, multi-select accumulation and stable account identity',()=>{
 it('keeps list browsing enabled while transfer commands remain busy',()=>{const s=read('../app/Windows/CloudDriveManagerWindow.cs');expect(s).toContain('if (b && isTransfer)');expect(s).toContain('_grid.IsEnabled = true');expect(s).toContain('_search.IsEnabled = true');expect(s).toContain('_filter.IsEnabled = true')})
 it('accumulates music and movie files across repeated device selections',()=>{const s=read('src/views/MobileAddView.vue');expect(s).toContain('function appendFiles(incoming: File[])');expect(s).toContain('if (allowMultiple.value)');expect(s).toContain('merged.some');expect(s).toContain("element.value = ''");expect(s).toContain(':multiple="allowMultiple"');expect(s).toContain("t('ファイルを追加','Add more files')")})
 it('does not clear the board during temporary auth identity loss',()=>{const s=read('src/stores/notes.ts');expect(s).toContain('if(!stableIdentity&&activeAccountHash.value)return activeAccountHash.value');expect(s).toContain('mvsticky.active-account-identity');expect(s).toContain('一時的な認証状態変化を同一アカウントとして維持しました')})
})
