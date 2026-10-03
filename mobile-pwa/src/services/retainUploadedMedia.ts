import type { CloudNoteDocument, DriveFile } from '../models/cloud'
import type { LocalOverlayItem } from './overlayModel'
import { mediaCacheService } from './mediaCache'
import { putValue } from './storage'

// Run before removing the local note. Failed persistence must leave its original files intact.
export async function retainUploadedMedia(accountHash: string, note: CloudNoteDocument, files: File[], overlays: LocalOverlayItem[] = []) {
  for (const media of note.Media) {
    const blob = media.Category === 'OverlayImage'
      ? overlays.find(item => item.Id === media.BlockId)?.ImageBlob
      : files[media.Order ?? -1]
    if (!blob || !media.DriveFileId) throw new Error('送信済みメディアの端末保存を確認できません。元のローカル付箋を保持しています。')
    const file: DriveFile = {id:media.DriveFileId, name:media.RelativePath.split('/').pop() || '', mimeType:media.MimeType || blob.type, size:String(blob.size), modifiedTime:media.ModifiedTime, md5Checksum:media.Md5Checksum}
    const saved = await mediaCacheService.resolve(accountHash, note.NoteId, file, file.mimeType || '', async () => ({blob, contentType:file.mimeType || ''}))
    if (!saved.storedOnDevice) throw new Error('端末の空き容量が不足しています。元のローカル付箋を保持しています。')
    await putValue('settings', `mediaMeta:${accountHash}:${media.RelativePath}`, file)
  }
}
