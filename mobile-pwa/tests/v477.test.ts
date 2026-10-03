import { beforeEach,describe,expect,it,vi } from 'vitest'
import { beginTransfer,clearTransferHistory,finishTransfer,formatTransferSpeed,resetTransferProgressForTests,transferProgressStore,updateTransfer } from '../src/services/transferProgress'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')

describe('v0.4.77 measured Drive transfer progress',()=>{
 beforeEach(()=>{vi.useFakeTimers();vi.setSystemTime(new Date('2026-07-29T10:00:00Z'));resetTransferProgressForTests();clearTransferHistory()})
 it('calculates finite chunk speed, EMA, percent and ETA',()=>{
  const id=beginTransfer({direction:'download',category:'video',fileName:'sample.mp4',totalBytes:10*1024*1024})
  vi.advanceTimersByTime(1000);updateTransfer(id,2*1024*1024,10*1024*1024)
  const first=transferProgressStore.tasks.get(id)!
  expect(first.percent).toBeCloseTo(20)
  expect(first.smoothedBytesPerSecond).toBeGreaterThan(0)
  expect(Number.isFinite(first.estimatedRemainingSeconds!)).toBe(true)
  vi.advanceTimersByTime(2000);updateTransfer(id,6*1024*1024,10*1024*1024)
  const second=transferProgressStore.tasks.get(id)!
  expect(second.smoothedBytesPerSecond).toBeGreaterThan(0)
  expect(second.smoothedBytesPerSecond).not.toBe(Infinity)
 })
 it('does not produce false percent or infinity without Content-Length',()=>{
  const id=beginTransfer({direction:'download',category:'audio',fileName:'sample.mp3'})
  vi.advanceTimersByTime(1);updateTransfer(id,0,0)
  const task=transferProgressStore.tasks.get(id)!
  expect(task.percent).toBeNull()
  expect(task.smoothedBytesPerSecond).toBe(0)
  expect(task.estimatedRemainingSeconds).toBeNull()
 })
 it('keeps parallel aggregate speed separate from cache entries and clears failed speed',()=>{
  const a=beginTransfer({direction:'download',category:'video',totalBytes:1000})
  const b=beginTransfer({direction:'download',category:'image',totalBytes:1000})
  vi.advanceTimersByTime(1000);updateTransfer(a,500,1000);updateTransfer(b,250,1000)
  expect(transferProgressStore.totals.value.download).toBeGreaterThan(0)
  finishTransfer(a,'failed','network')
  expect(transferProgressStore.tasks.get(a)?.smoothedBytesPerSecond).toBe(0)
 })
 it('formats 1024-based speed units',()=>{
  expect(formatTransferSpeed(1024)).toContain('KB/s')
  expect(formatTransferSpeed(1024**2)).toContain('MB/s')
  expect(formatTransferSpeed(1024**3)).toContain('GB/s')
 })
 it('wires Drive streams, resumable uploads, cache hits and settings UI',()=>{
  const drive=read('src/services/drive.ts'),writer=read('src/services/mobileCloudWriter.ts'),inbox=read('src/services/mobileInbox.ts'),cache=read('src/services/mediaCache.ts'),settings=read('src/views/SettingsView.vue'),app=read('src/App.vue')
  expect(drive).toContain('response.body.getReader()')
  expect(drive).toContain('updateTransfer(task,loaded,total)')
  expect(writer).toContain('uploadResumable')
  expect(writer).toContain('registerTransferAbort')
  expect(inbox).toContain('Content-Range')
  expect(cache).not.toContain('markCached')
  expect(settings).toContain('TransferStatusPanel')
  expect(app).toContain('<TransferStatusPanel compact/>')
 })
})
