import { expectReleaseVersionsAligned } from './releaseVersionContract'
﻿import {describe,it,expect} from 'vitest'
import {readFileSync, existsSync} from 'node:fs'
import {resolve} from 'node:path'

describe('v0.7.30 red assets and slim source',()=>{
  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
  it('keeps the red icon assets in the packaged PWA public folder',()=>{
    expect(existsSync(resolve(process.cwd(),'public/apple-touch-icon.png'))).toBe(true)
    expect(existsSync(resolve(process.cwd(),'public/favicon.ico'))).toBe(true)
    expect(existsSync(resolve(process.cwd(),'public/icons/pwa-192x192.png'))).toBe(true)
    expect(existsSync(resolve(process.cwd(),'public/icons/pwa-512x512.png'))).toBe(true)
    expect(existsSync(resolve(process.cwd(),'public/icons/pwa-512x512-maskable.png'))).toBe(true)
  })
})
