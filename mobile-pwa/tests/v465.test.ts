import {describe,expect,it} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.4.66 cached board without forced reconnect',()=>{
 it('keeps cached notes usable without forcing OAuth reconnect or Drive probing',()=>{const b=read('src/views/BoardView.vue');expect(b).not.toContain('scheduleIdleDriveProbe');expect(b).not.toContain('probeDriveCountsAfterIdle');expect(b).toContain('v-if="ios&&!auth.authenticated&&!visible.length&&!allNotes.length&&!samplePromptAvailable"');expect(b).toContain('void persistAll(result,expected).then');expect(b).not.toContain('auth.silentReconnect()')})
 it('still offers Drive connection after the first-use sample choice is no longer active',()=>{const b=read('src/views/BoardView.vue');expect(b).toContain('<h2>ドライブへ接続してください</h2>');expect(b).toContain('@click="connect"');expect(b).toContain('!samplePromptAvailable')})
})
