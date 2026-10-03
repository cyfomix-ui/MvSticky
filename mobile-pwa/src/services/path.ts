export interface MediaPath { noteId: string; fileName: string }
export function parseMediaRelativePath(path: string): MediaPath {
  if (!path || path.includes('\\') || path.includes('\0') || path.startsWith('/') || path.includes('://')) throw new Error('MEDIA_PATH_INVALID')
  const parts = path.split('/')
  if (parts.length !== 3 || parts[0] !== 'media' || !parts[1] || !parts[2] || parts.some(p => p === '.' || p === '..')) throw new Error('MEDIA_PATH_INVALID')
  if (decodeURIComponentSafe(path).split('/').some(p => p === '..')) throw new Error('MEDIA_PATH_INVALID')
  return { noteId: parts[1], fileName: parts[2] }
}
function decodeURIComponentSafe(value: string): string { try { return decodeURIComponent(value) } catch { return value } }
export function escapeDriveQuery(value: string): string { return value.replace(/\\/g, '\\\\').replace(/'/g, "\\'") }
export function safeExternalUrl(value: string): string | null {
  try { const u = new URL(value); return ['https:', 'http:'].includes(u.protocol) ? u.toString() : null } catch { return null }
}
