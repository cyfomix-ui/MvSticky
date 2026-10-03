import { describe,expect,it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')
describe('v0.5.31 Operator autoplay contract',()=>{
 it('checks autoplay through the Player API configuration',()=>{const c=read('src/components/SampleMediaLauncher.vue');expect(c).toContain('playerVars: { autoplay: 1, playsinline: 1, rel: 0, controls: 1, enablejsapi: 1 }');expect(c).toContain('event.target.playVideo()')})
 it('keeps package and project versions aligned dynamically',()=>{const pkg=JSON.parse(readFileSync(resolve(process.cwd(),'package.json'),'utf8')),project=read('../MvSticky.csproj');expect(project).toContain(`<Version>${pkg.version}</Version>`)})
})
