import { describe,expect,it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8').replace(/\s+/g,' ')
describe('v0.5.34 immediate YouTube fallback',()=>{
  it('destroys and closes the failed player before opening YouTube',()=>{
    const component=read('src/components/SampleMediaLauncher.vue')
    expect(component).toContain('function closeAndOpenExternal(reason: string)')
    expect(component).toContain('destroyPlayer()')
    expect(component).toContain('playerOpen.value = false')
    expect(component).toContain('const opened = openExternalYouTube()')
  })
  it('restores the fallback UI only when external launch is blocked',()=>{
    const component=read('src/components/SampleMediaLauncher.vue')
    expect(component).toContain('if (!opened)')
    expect(component).toContain('playerOpen.value = true')
    expect(component).toContain('closeAndOpenExternal(`${reason} YouTubeで開きます。`)')
  })
})
