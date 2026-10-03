import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.87 first-use sample choice',()=>{it('shows concise two-step actions',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('サンプルパックをダウンロード');expect(board).toContain('ダウンロード済みパックを取り込む');expect(board).toContain('あとで');expect(board).not.toContain('copySamplePackToDevice')});it('imports selected archive into local notes',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('importDownloadedSamplePack');expect(board).toContain('localNotes.create(kind,title,text,files,metadata)')})})
