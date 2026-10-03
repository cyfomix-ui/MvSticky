import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.65 sample baseline',()=>{it('keeps source metadata private and public download metadata small',()=>{const pack=read('public/samples/mvsticky-demo-music-pack-001/sample-pack.json');expect(JSON.parse(pack).notes).toEqual([]);expect(pack).toContain('mvsticky-sample-pack-download');expect(pack).not.toContain('sourcePath');expect(pack).not.toContain('D:\\');expect(pack).not.toContain('C:\\Users');expect(pack).not.toContain('D:\\_WorkMovie')})})
