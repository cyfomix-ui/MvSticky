import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
import { isIOSDevice } from '../src/services/devicePlatform'
import { extensionForMime } from '../src/services/iosAudioRecorder'

const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.3.90 board search, iOS recording and speech input',()=>{
  it('detects iPhone and desktop-user-agent iPadOS',()=>{
    expect(isIOSDevice({userAgent:'Mozilla/5.0 (iPhone)',platform:'iPhone',maxTouchPoints:5})).toBe(true)
    expect(isIOSDevice({userAgent:'Mozilla/5.0 (Macintosh)',platform:'MacIntel',maxTouchPoints:5})).toBe(true)
    expect(isIOSDevice({userAgent:'Mozilla/5.0 (Linux; Android 15)',platform:'Linux armv8',maxTouchPoints:5})).toBe(false)
  })
  it('requests microphone-only media and stops every stream track',()=>{
    const source=read('src/services/iosAudioRecorder.ts')
    expect(source).toContain('getUserMedia({ audio: true, video: false })')
    expect(source).toContain('getTracks().forEach(track => track.stop())')
    expect(source).not.toContain('video: true')
  })
  it('uses iOS MediaRecorder while leaving Android native capture intact',()=>{const view=read('src/views/MobileAddView.vue');expect(view).toContain("ios && kind.value === 'audio'");expect(view).toContain('iosAudioRecorder.start()');expect(view).toContain(':capture="captureMode"');expect(view).toContain('iosFallbackInput')})
  it('provides capture-free iOS fallback and safe file extensions',()=>{
    const view=read('src/views/MobileAddView.vue')
    expect(view).toContain('accept="audio/*,.m4a,.mp3,.aac,.wav"')
    expect(view).toContain('iosFallbackInput')
    expect(extensionForMime('audio/mp4')).toBe('.m4a')
    expect(extensionForMime('audio/aac')).toBe('.aac')
    expect(extensionForMime('audio/webm;codecs=opus')).toBe('.webm')
  })
  it('keeps recorded audio in the existing Drive attachment path',()=>{
    const view=read('src/views/MobileAddView.vue')
    expect(view).toContain('applyFiles([iosAudioRecorder.toFile(blob)])')
    expect(view).toContain('localNotes.create')
    const board=read('src/views/BoardView.vue')
    expect(board).toContain('new MobileCloudWriter')
    expect(board).toContain('writer.send')
    expect(view).toContain('stopForBackground')
  })
  it('turns organize into a blue thumbnail list with board-equivalent actions',()=>{
    const view=read('src/views/OrganizeView.vue')
    expect(view).toContain("t('付箋検索','Note search')")
    expect(view).toContain('PreviewImage')
    expect(view).toContain('search-result-list')
    expect(view).toContain('openLikeBoard')
    expect(view).not.toContain('BottomNav')
    expect(view).not.toContain('ログアウト')
  })
  it('keeps microphone speech recognition connected to the text body',()=>{
    const view=read('src/views/MobileAddView.vue')
    expect(view).toContain('createSpeechRecognition')
    expect(view).toContain('recognition.interimResults = true')
    expect(view).toContain('body.value =')
  })
  it('keeps active versions aligned',()=>{
    expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`)
    expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)
  })
})
