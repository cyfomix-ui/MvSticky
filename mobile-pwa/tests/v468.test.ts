import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.4.69 current multi-file contract',()=>{
 it('keeps append behavior after the picker refactor',()=>{const s=read('src/views/MobileAddView.vue');expect(s).toContain('function appendFiles(incoming: File[])');expect(s).toContain('if (allowMultiple.value)');expect(s).toContain('const merged = [...files.value]');expect(s).toContain('merged.some');expect(s).toContain("element.value = ''");expect(s).toContain(':multiple="allowMultiple"')})
})
