import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.6.22 local-first explicit Drive contract',()=>{
 it('removes all idle and resume Drive probes',()=>{const board=read('src/views/BoardView.vue');expect(board).not.toContain('scheduleIdleDriveProbe');expect(board).not.toContain('probeDriveCountsAfterIdle');expect(board).not.toContain("document.addEventListener('visibilitychange',visibilityHandler)")})
 it('keeps Drive refresh behind explicit UI actions',()=>{const board=read('src/views/BoardView.vue');expect(board).toContain('mvsticky-board-toolbar-refresh');expect(board).toContain('async function syncAndArrange()');expect(board).toContain('await refreshDriveWithDiff()')})
})
