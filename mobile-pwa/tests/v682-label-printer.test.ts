import { afterEach,describe,expect,it,vi } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { mmToPixels,printerProfiles } from '../src/services/labelPrinter/printerProfiles'
import { computeImageFitPlacement,ellipsizeByMeasure,monochromeRgba } from '../src/services/labelPrinter/labelRenderer'
import { LabelPrintQueue,orderPrintSources } from '../src/services/labelPrinter/printQueue'
import { bluetoothAvailability,shareOrDownloadLabels } from '../src/services/labelPrinter/exportFallback'
import { defaultLabelSettings } from '../src/services/labelPrinter/settings'
import type { LabelPrinterTransport,PrintQueueItem,PrintSource,RenderedLabel } from '../src/services/labelPrinter/types'

const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
const source=(id:string,title=id):PrintSource=>({id,title,body:'本文',createdAt:'2026-01-01T00:00:00Z',updatedAt:`2026-01-0${id}T00:00:00Z`,color:'#fff'})
const rendered=():RenderedLabel=>({canvas:document.createElement('canvas'),blob:new Blob(['png'],{type:'image/png'}),width:8,height:8,blackPixels:new Uint8Array(8)})
const profile=printerProfiles.d110
const settings=defaultLabelSettings('d110')
const renderer=vi.fn(async()=>rendered())

afterEach(()=>vi.restoreAllMocks())

describe('v0.6.88 NIIMBOT label printer',()=>{
 it('converts millimeters to pixels at 203dpi',()=>{
  expect(mmToPixels(25.4,203)).toBe(203)
  expect(mmToPixels(15,203)).toBe(120)
  expect(mmToPixels(50,203)).toBe(400)
 })

 it('defines D110, D110_M and B1 profiles and layouts',()=>{
  expect(printerProfiles.d110.printheadPixels).toBe(96)
  expect(printerProfiles.d110.printDirection).toBe('left')
  expect(printerProfiles.d110.layouts).toEqual(expect.arrayContaining(['title','title-body','title-date']))
  expect(printerProfiles.d110m.printDirection).toBe('left')
  expect(printerProfiles.b1.printheadPixels).toBe(384)
  expect(printerProfiles.b1.printDirection).toBe('top')
  expect(printerProfiles.b1.layouts).toEqual(expect.arrayContaining(['title-body','preview','composite','attachment','image-title','title-qr']))
 })

 it('keeps NIIMBOT and QR libraries exact-pinned in package and lock files',()=>{
  const pkg=JSON.parse(read('package.json'))
  expect(pkg.dependencies['@mmote/niimbluelib']).toBe('0.0.1-alpha.42')
  expect(pkg.dependencies['qrcode-generator']).toBe('2.0.4')
  const lock=read('pnpm-lock.yaml')
  expect(lock).toContain("'@mmote/niimbluelib@0.0.1-alpha.42'")
  expect(lock).toContain('qrcode-generator@2.0.4')
 })

 it('ellipsizes long Japanese text without byte-level corruption',()=>{
  const result=ellipsizeByMeasure('日本語のとても長いタイトルです',7,v=>[...v].length)
  expect(result.endsWith('…')).toBe(true)
  expect(result).toMatch(/^[日本語のとても長いタイトルです…]+$/)
  expect([...result].length).toBeLessThanOrEqual(7)
 })

 it('calculates contain and cover placement while preserving aspect ratio',()=>{
  const contain=computeImageFitPlacement(400,200,0,0,200,200,'contain',.5,.5)
  expect(contain).toEqual({x:0,y:50,width:200,height:100})
  const cover=computeImageFitPlacement(400,200,0,0,200,200,'cover',.5,.5)
  expect(cover).toEqual({x:-100,y:0,width:400,height:200})
  const rightCrop=computeImageFitPlacement(400,200,0,0,200,200,'cover',1,.5)
  expect(rightCrop.x).toBe(-200)
 })

 it('converts RGBA to strict one-bit threshold output and supports inversion',()=>{
  const input=new Uint8ClampedArray([0,0,0,255,255,255,255,255])
  const normal=monochromeRgba(input,2,1,'threshold',128,1,false)
  expect([...normal.data]).toEqual([0,0,0,255,255,255,255,255])
  expect(normal.bits[0]&0x80).toBe(0x80)
  const inverted=monochromeRgba(input,2,1,'threshold',128,1,true)
  expect(inverted.bits[0]&0x80).toBe(0)
  expect(inverted.bits[0]&0x40).toBe(0x40)
 })

 it('runs Floyd-Steinberg and leaves only black or white output pixels',()=>{
  const input=new Uint8ClampedArray([
   64,64,64,255, 128,128,128,255,
   192,192,192,255, 96,96,96,255,
  ])
  const result=monochromeRgba(input,2,2,'floyd-steinberg',128,1,false)
  for(let i=0;i<result.data.length;i+=4)expect([0,255]).toContain(result.data[i])
  expect(result.bits.byteLength).toBe(1)
 })

 it('sorts batches by title/date and leaves selection order unchanged',()=>{
  const items=[source('2','B'),source('1','A')]
  expect(orderPrintSources(items,'selection').map(v=>v.id)).toEqual(['2','1'])
  expect(orderPrintSources(items,'title').map(v=>v.id)).toEqual(['1','2'])
  expect(orderPrintSources(items,'date').map(v=>v.id)).toEqual(['1','2'])
 })

 it('executes printer jobs strictly serially',async()=>{
  let active=0,maxActive=0
  const calls:string[]=[]
  const transport:LabelPrinterTransport={supported:true,isConnected:()=>true,connect:async()=>({connected:true}),disconnect:async()=>{},print:async(_r,_p,_s,_c)=>{active++;maxActive=Math.max(maxActive,active);calls.push(`start${calls.length}`);await new Promise(r=>setTimeout(r,5));active--}}
  const queue=new LabelPrintQueue(transport,renderer)
  const items:PrintQueueItem[]=[source('1'),source('2')].map(s=>({id:s.id,source:s,copies:1,state:'waiting'}))
  await queue.run(items,profile,settings,undefined,()=>{})
  expect(maxActive).toBe(1)
  expect(items.map(x=>x.state)).toEqual(['completed','completed'])
 })

 it('cancels remaining queued jobs after the current printer write',async()=>{
  let queue!:LabelPrintQueue,prints=0
  const transport:LabelPrinterTransport={supported:true,isConnected:()=>true,connect:async()=>({connected:true}),disconnect:async()=>{},print:async()=>{prints++;queue.cancel()}}
  queue=new LabelPrintQueue(transport,renderer)
  const items:PrintQueueItem[]=[source('1'),source('2'),source('3')].map(s=>({id:s.id,source:s,copies:1,state:'waiting'}))
  await queue.run(items,profile,settings,undefined,()=>{})
  expect(prints).toBe(1)
  expect(items[0].state).toBe('completed')
  expect(items.slice(1).every(x=>x.state==='cancelled')).toBe(true)
 })

 it('continues after an item failure and can retry only the failed item',async()=>{
  let fail=true
  const transport:LabelPrinterTransport={supported:true,isConnected:()=>true,connect:async()=>({connected:true}),disconnect:async()=>{},print:async(_r,_p,_s,_c)=>{if(fail){fail=false;throw new Error('paper')}}}
  const queue=new LabelPrintQueue(transport,renderer)
  const items:PrintQueueItem[]=[source('1'),source('2')].map(s=>({id:s.id,source:s,copies:1,state:'waiting'}))
  await queue.run(items,profile,settings,undefined,()=>{},true)
  expect(items[0].state).toBe('failed')
  expect(items[1].state).toBe('completed')
  await queue.run([items[0]],profile,settings,undefined,()=>{},true)
  expect(items[0].state).toBe('completed')
 })

 it('provides safe unsupported-browser fallback including iPhone/iPad guidance',()=>{
  vi.spyOn(navigator,'userAgent','get').mockReturnValue('Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)')
  const result=bluetoothAvailability()
  expect(result.supported).toBe(false)
  expect(result.reason).toContain('印刷用PNG')
 })

 it('revokes object URLs after PNG download fallback',async()=>{
  Object.defineProperty(navigator,'share',{value:undefined,configurable:true})
  const create=vi.spyOn(URL,'createObjectURL').mockReturnValue('blob:test')
  const revoke=vi.spyOn(URL,'revokeObjectURL').mockImplementation(()=>{})
  vi.spyOn(HTMLAnchorElement.prototype,'click').mockImplementation(()=>{})
  vi.useFakeTimers()
  await (await import('../src/services/labelPrinter/exportFallback')).shareOrDownloadLabels([{title:'日本語',rendered:rendered()}])
  expect(create).toHaveBeenCalledOnce()
  await vi.runAllTimersAsync()
  expect(revoke).toHaveBeenCalledWith('blob:test')
  vi.useRealTimers()
 })

 it('does not persist BluetoothDevice objects or expose NIIMBOT library to the Vue UI',()=>{
  const saved=read('src/services/labelPrinter/settings.ts')
  expect(saved).not.toContain('BluetoothDevice')
  expect(saved).toContain('loadLastSuccessfulPrinter')
  expect(read('src/components/LabelPrintDialog.vue')).not.toContain('@mmote/niimbluelib')
  expect(read('src/services/labelPrinter/printQueue.ts')).not.toContain('Promise.all');expect(read('src/services/labelPrinter/labelRenderer.ts')).toContain('ctx.rotate(rotation*Math.PI/180)')
  expect(read('src/views/BoardView.vue')).toContain('userInitiated:true')
 })
})
