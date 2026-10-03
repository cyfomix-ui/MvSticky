export type NativeCaptureKind='audio'|'music'|'camera'|'video'|'movie'|'file'
let pending:{kind:NativeCaptureKind;files:File[]}|null=null
export function setPendingCapture(kind:NativeCaptureKind,files:File[]){pending={kind,files}}
export function takePendingCapture(kind:string){if(!pending||pending.kind!==kind)return[];const files=pending.files;pending=null;return files}
export function clearPendingCapture(){pending=null}
