import { expectReleaseVersionsAligned } from './releaseVersionContract'
﻿import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.7.30 palette visible placement dedupe',()=>{
  it('uses actual window z-order and geometry to suppress covered duplicate markers',()=>{
    const app=read('../app/AppController.cs')
    expect(app).toContain('GetWindowZOrder')
    expect(app).toContain('IsEffectivelySameVisiblePlacement')
    expect(app).toContain('overlap >= 0.92')
    expect(app).toContain('centerDistance <= 24.0')
  })
  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
