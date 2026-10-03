import { expectReleaseVersionsAligned } from './releaseVersionContract'
import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'

describe('v0.5.61 help storage documentation',()=>{
  it('keeps AppData and WebView2 storage documentation in packaged help',()=>{
    const help=readFileSync(resolve(process.cwd(),'../Help/MvStickyUsage.ja.html'),'utf8')
    expect(help).toContain('%APPDATA%\\MvSticky')
    expect(help).toContain('%LOCALAPPDATA%\\MvSticky')
    expect(help).toContain('MvSticky.exe.WebView2')
    expect(help).toContain('WebView2UserData')
  })
  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
