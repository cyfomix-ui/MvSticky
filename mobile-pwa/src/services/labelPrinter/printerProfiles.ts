import type { LabelSizePreset,PrinterProfile,PrinterProfileId } from './types'
export const NIIMBOT_SERVICE_UUID='e7810a71-73ae-499d-8c15-faa9aef0c3f2'
export function mmToPixels(mm:number,dpi=203){return Math.max(1,Math.round(mm*dpi/25.4))}
function size(id:string,label:string,widthMm:number,heightMm:number,rasterWidth:number,rasterHeight:number):LabelSizePreset{return{id,label,widthMm,heightMm,rasterWidth,rasterHeight}}
export const printerProfiles:Record<PrinterProfileId,PrinterProfile>={
 d110:{id:'d110',displayName:'NIIMBOT D110',printTask:'D110',printDirection:'left',supportsImage:false,dpi:203,printheadPixels:96,defaultDensity:2,densityMin:1,densityMax:3,serviceUuids:[NIIMBOT_SERVICE_UUID],characteristicUuid:'auto',deviceNamePatterns:[/^D110/i,/NIIMBOT.*D110/i],defaultSizeId:'15x30',sizes:[size('15x30','15×30mm',15,30,192,96),size('12x30','12×30mm',12,30,192,96),size('15x40','15×40mm',15,40,256,96)],layouts:['title','title-body','title-date']},
 d110m:{id:'d110m',displayName:'NIIMBOT D110_M',printTask:'B1',printDirection:'left',supportsImage:false,dpi:203,printheadPixels:96,defaultDensity:2,densityMin:1,densityMax:3,serviceUuids:[NIIMBOT_SERVICE_UUID],characteristicUuid:'auto',deviceNamePatterns:[/^D110[_ -]?M/i,/NIIMBOT.*D110[_ -]?M/i],defaultSizeId:'15x30',sizes:[size('15x30','15×30mm',15,30,192,96),size('12x30','12×30mm',12,30,192,96),size('15x40','15×40mm',15,40,256,96)],layouts:['title','title-body','title-date']},
 b1:{id:'b1',displayName:'NIIMBOT B1',printTask:'B1',printDirection:'top',supportsImage:true,dpi:203,printheadPixels:384,defaultDensity:3,densityMin:1,densityMax:5,serviceUuids:[NIIMBOT_SERVICE_UUID],characteristicUuid:'auto',deviceNamePatterns:[/^B1/i,/NIIMBOT.*B1/i],defaultSizeId:'50x30',sizes:[size('50x30','50×30mm',50,30,384,240),size('40x30','40×30mm',40,30,320,240),size('50x50','50×50mm',50,50,384,384)],layouts:['title-body','preview','composite','attachment','image-title','title-qr']}
}
export function getPrinterProfile(id:PrinterProfileId){return printerProfiles[id]}
export function getSizePreset(profile:PrinterProfile,sizeId:string){return profile.sizes.find(x=>x.id===sizeId)??profile.sizes[0]}
