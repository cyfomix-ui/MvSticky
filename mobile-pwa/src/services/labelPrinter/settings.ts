import { getValue,putValue } from '../storage'
import { getPrinterProfile } from './printerProfiles'
import type { LabelPrintSettings,PrinterProfileId } from './types'
const KEY='labelPrinter:settings:v1',LAST='labelPrinter:lastSuccessfulProfile:v1'
export function defaultLabelSettings(profileId:PrinterProfileId='d110'):LabelPrintSettings{const p=getPrinterProfile(profileId);return{profileId,sizeId:p.defaultSizeId,layout:p.supportsImage?'title-body':'title',fontSize:p.supportsImage?28:24,margin:8,density:p.defaultDensity,copies:1,imageFit:'contain',monoMode:'threshold',threshold:150,contrast:1,invert:false,rotation:0,cropX:.5,cropY:.5,printDirection:p.printDirection,dateField:'updated',includeClassification:false,includeSequence:false,includeShortCode:false}}
export async function loadLabelSettings(){const saved=await getValue<LabelPrintSettings>('settings',KEY);const valid=saved&&['d110','d110m','b1'].includes(saved.profileId);return valid?{...defaultLabelSettings(saved.profileId),...saved}:defaultLabelSettings()}
export async function saveLabelSettings(value:LabelPrintSettings){const copy={...value};await putValue('settings',KEY,copy)}

export async function saveLastSuccessfulPrinter(profileId:PrinterProfileId){await putValue('settings',LAST,profileId)}
export async function loadLastSuccessfulPrinter(){const value=await getValue<PrinterProfileId>('settings',LAST);return value&&['d110','d110m','b1'].includes(value)?value:undefined}
