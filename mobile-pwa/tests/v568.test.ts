import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.5.68 Drive initialize confirm string syntax',()=>{
  it('keeps Drive initialization confirmation strings escaped on one TypeScript line',()=>{
    const board=read('src/views/BoardView.vue')
    expect(board).toContain("confirm('現在ログイン中のGoogleアカウントのMvSticky Driveデータを初期化します。\\n\\nDrive上の付箋")
    expect(board).toContain("confirm('本当にDriveを初期化しますか？\\n\\n初期化後は空の状態")
    expect(board).not.toContain("confirm('現在ログイン中のGoogleアカウントのMvSticky Driveデータを初期化します。\n\nDrive上")
  })
})
