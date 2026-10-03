import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('sample pack regression test hygiene',()=>{
  it('keeps Windows path leak assertions escaped and application version aligned',()=>{
    const test=read('tests/v565.test.ts')
    expect(test).toContain("expect(pack).not.toContain('D:\\\\')")
    expect(test).toContain("expect(pack).not.toContain('C:\\\\Users')")
    const board=read('src/views/BoardView.vue')
    const pkg=JSON.parse(read('package.json')) as {version:string}
    expect(board).toContain(`ApplicationVersion:'${pkg.version}'`)
  })
})
