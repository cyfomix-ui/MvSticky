import type { CloudNoteDocument } from '../../models/cloud'
import type { LocalNote } from '../localNotes'

export type PrinterProfileId='d110'|'d110m'|'b1'
export type PrintDirection='left'|'top'
export type ImageFit='contain'|'cover'
export type MonoMode='threshold'|'floyd-steinberg'
export type LabelLayout='title'|'title-body'|'title-date'|'title-body-date'|'preview'|'composite'|'attachment'|'image-title'|'title-qr'
export type DateField='created'|'updated'
export type QueueState='waiting'|'rendering'|'sending'|'completed'|'failed'|'cancelled'

export interface LabelSizePreset{id:string;label:string;widthMm:number;heightMm:number;rasterWidth:number;rasterHeight:number}
export interface PrinterProfile{
 id:PrinterProfileId;displayName:string;printTask:'D110'|'B1';printDirection:PrintDirection;supportsImage:boolean;dpi:number;printheadPixels:number;defaultDensity:number;densityMin:number;densityMax:number;serviceUuids:string[];characteristicUuid:'auto'|string;deviceNamePatterns:RegExp[];sizes:LabelSizePreset[];defaultSizeId:string;layouts:LabelLayout[]
}
export interface LabelPrintSettings{
 profileId:PrinterProfileId;sizeId:string;layout:LabelLayout;fontSize:number;margin:number;density:number;copies:number;imageFit:ImageFit;monoMode:MonoMode;threshold:number;contrast:number;invert:boolean;rotation:0|90|180|270;cropX:number;cropY:number;printDirection:PrintDirection;rasterWidthOverride?:number;rasterHeightOverride?:number;dateField:DateField;includeClassification:boolean;includeSequence:boolean;includeShortCode:boolean
}
export interface PrintSource{
 id:string;title:string;body:string;createdAt:string;updatedAt:string;color:string;classification?:string;sequence?:number;shortCode?:string;cloud?:CloudNoteDocument;local?:LocalNote
}
export interface RenderedLabel{canvas:HTMLCanvasElement;blob:Blob;width:number;height:number;blackPixels:Uint8Array}
export interface PrintQueueItem{id:string;source:PrintSource;copies:number;state:QueueState;error?:string}
export interface PrintProgress{index:number;total:number;title:string;state:QueueState;message?:string}
export interface TransportConnection{deviceName?:string;connected:boolean;detectedPrintTask?:string}
export interface LabelPrinterTransport{
 readonly supported:boolean;isConnected():boolean;connect(profile:PrinterProfile):Promise<TransportConnection>;disconnect():Promise<void>;print(rendered:RenderedLabel,profile:PrinterProfile,settings:LabelPrintSettings,copies:number,onProgress?:(percent:number)=>void):Promise<void>;cancelCurrent?():Promise<void>;onDisconnect?(handler:()=>void):()=>void
}
export type ImageLoader=(source:PrintSource,kind:'preview'|'composite'|'attachment')=>Promise<Blob|null>
