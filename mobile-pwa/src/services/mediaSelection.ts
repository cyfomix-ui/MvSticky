import type { LocalNoteKind } from './localNotes'

const audioExtensions = ['.mp3','.m4a','.aac','.wav','.flac','.ogg','.opus']
const videoExtensions = ['.mp4','.m4v','.mov','.webm','.3gp','.mkv','.avi']
export function mediaAccept(kind: LocalNoteKind) {
  if (kind === 'music' || kind === 'audio') return ['audio/*', ...audioExtensions].join(',')
  if (kind === 'movie' || kind === 'video') return ['video/*', ...videoExtensions].join(',')
  return kind === 'camera' ? 'image/*' : ''
}
export function acceptsMedia(kind: LocalNoteKind, file: Pick<File, 'name' | 'type'>) {
  const ext = '.' + file.name.split('.').pop()?.toLowerCase()
  if (kind === 'music') return file.type.startsWith('audio/') || audioExtensions.includes(ext)
  if (kind === 'movie') return file.type.startsWith('video/') || videoExtensions.includes(ext)
  return true
}
export function mediaPickerOptions(kind: LocalNoteKind) {
  if (kind === 'music') return {multiple:true, excludeAcceptAllOption:false, types:[{description:'Audio', accept:{'audio/*':audioExtensions}}]}
  if (kind === 'movie') return {multiple:true, excludeAcceptAllOption:false, types:[{description:'Video', accept:{'video/*':videoExtensions}}]}
  if (kind === 'file') return {multiple:true, excludeAcceptAllOption:false, types:[]}
  return null
}
