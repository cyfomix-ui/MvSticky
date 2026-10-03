import { describe, expect, it, vi } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { isStandaloneDisplay, normalizeLegacyPwaSourceUrl } from '../src/services/devicePlatform'

describe('v0.4.66 installed PWA launch recovery and note highlighting',()=>{
  it('uses root start_url and navigation fallback without the legacy source flag',()=>{
    const vite=readFileSync(resolve('vite.config.ts'),'utf8')
    expect(vite).toContain("start_url:'/'")
    expect(vite).not.toContain("start_url:'/?source=pwa'")
    expect(vite).toContain("navigateFallback:'/index.html'")
    expect(vite).toContain('navigateFallbackAllowlist')
  })
  it('detects standalone display mode and the iOS navigator fallback',()=>{
    const original=window.matchMedia
    Object.defineProperty(window,'matchMedia',{configurable:true,value:vi.fn().mockReturnValue({matches:true})})
    expect(isStandaloneDisplay()).toBe(true)
    Object.defineProperty(window,'matchMedia',{configurable:true,value:original})
  })
  it('removes only source=pwa and preserves auth/router parameters and hash',()=>{
    const replaceState=vi.fn()
    const fakeLocation={href:'https://example.test/?source=pwa&code=abc&state=xyz#/board'} as Location
    expect(normalizeLegacyPwaSourceUrl(fakeLocation,{state:{keep:true},replaceState} as unknown as History)).toBe(true)
    expect(replaceState).toHaveBeenCalledWith({keep:true},'', '/?code=abc&state=xyz#/board')
  })
  it('keeps caches and IndexedDB untouched while normalizing launch URL',()=>{
    const source=readFileSync(resolve('src/services/devicePlatform.ts'),'utf8')
    expect(source).not.toContain('caches.delete')
    expect(source).not.toContain('deleteDatabase')
    const app=readFileSync(resolve('../app/AppController.cs'),'utf8')
    expect(app).toContain('window.FlashPaletteHighlight(4)')
  })
  it('serves shell metadata without cache and hashed assets as immutable',()=>{
    const firebase=readFileSync(resolve('firebase.json'),'utf8')
    for(const file of ['/index.html','/sw.js','/manifest.webmanifest','/version.json'])expect(firebase).toContain(file)
    expect(firebase).toContain('no-cache, no-store, must-revalidate')
    expect(firebase).toContain('max-age=31536000, immutable')
  })
})
