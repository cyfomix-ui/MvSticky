import { deleteValue,getAllRows,getValue,putValue } from './storage'

export interface MediaViewTransform {
  noteId:string
  mediaId:string
  scale:number
  rotation:number
  translateX:number
  translateY:number
  updatedAt:string
  viewportWidth:number
  viewportHeight:number
}
export interface MediaTransformPreferences { remember:boolean;snapRotation:boolean }
const prefsKey='mediaTransformPreferences'
const key=(accountId:string,noteId:string,mediaId:string)=>`mediaTransform:${accountId}:${noteId}:${mediaId}`
export async function loadMediaTransformPreferences():Promise<MediaTransformPreferences>{return (await getValue<MediaTransformPreferences>('settings',prefsKey))??{remember:true,snapRotation:true}}
export async function saveMediaTransformPreferences(value:MediaTransformPreferences){await putValue('settings',prefsKey,{remember:Boolean(value.remember),snapRotation:Boolean(value.snapRotation)})}
export async function loadMediaViewTransform(accountId:string,noteId:string,mediaId:string){return await getValue<MediaViewTransform>('settings',key(accountId,noteId,mediaId))}
export async function saveMediaViewTransform(accountId:string,value:MediaViewTransform){if(![value.scale,value.rotation,value.translateX,value.translateY,value.viewportWidth,value.viewportHeight].every(Number.isFinite))return;await putValue('settings',key(accountId,value.noteId,value.mediaId),value)}
export async function clearAllMediaViewTransforms(){for(const row of await getAllRows('settings'))if(String(row.key).startsWith('mediaTransform:'))await deleteValue('settings',String(row.key))}
