import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.4.75 note search title contract',()=>{
 it('uses the current note-search heading and no longer requires the old board-search title',()=>{
  const view=read('src/views/OrganizeView.vue')
  expect(view).toContain("t('付箋検索','Note search')")
  expect(view).not.toContain("t('ボード検索','Board search')")
 })
})
