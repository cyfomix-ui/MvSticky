import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.73 service worker media pattern regression',()=>{
  it('does not mistake webmanifest for the webm video extension',()=>{
    const vite=read('vite.config.ts')
    const globPatterns=vite.match(/globPatterns:\s*\[([^\]]*)\]/s)?.[1]??''
    expect(globPatterns).toContain('webmanifest')
    expect(globPatterns).not.toMatch(/(?:^|[,{])\s*(?:mp4|webm|mov|m4v)(?:\s*[,}])/i)
  })
})
