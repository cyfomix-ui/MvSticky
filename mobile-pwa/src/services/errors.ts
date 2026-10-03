export type ErrorCode =
  | 'NOT_AUTHENTICATED' | 'TOKEN_EXPIRED' | 'ACCESS_DENIED' | 'SCOPE_INSUFFICIENT'
  | 'DRIVE_API_DISABLED' | 'APPDATA_NOT_FOUND' | 'MVSTICKY_FOLDER_NOT_FOUND'
  | 'MANIFEST_NOT_FOUND' | 'JSON_INVALID' | 'SCHEMA_UNSUPPORTED' | 'FILE_NOT_FOUND'
  | 'RATE_LIMITED' | 'SERVER_ERROR' | 'OFFLINE' | 'UNKNOWN'

export class AppError extends Error {
  constructor(public readonly code: ErrorCode, message: string, public readonly status?: number) { super(message) }
}

export async function createDriveError(response: Response): Promise<AppError> {
  let reason = ''
  let message = ''
  try {
    const body = await response.clone().json() as { error?: { message?: string; errors?: Array<{ reason?: string; message?: string }> } }
    reason = body.error?.errors?.[0]?.reason ?? ''
    message = body.error?.message ?? body.error?.errors?.[0]?.message ?? ''
  } catch { message = 'Google DriveからJSONではないエラーが返されました。' }
  if (response.status === 401) return new AppError('TOKEN_EXPIRED', 'Google認証の有効期限が切れました。もう一度ログインしてください。', 401)
  if (response.status === 403) {
    if (['insufficientPermissions', 'insufficientAuthenticationScopes'].includes(reason)) return new AppError('SCOPE_INSUFFICIENT', 'Google Driveのアプリ専用領域への権限が不足しています。ログアウト後、再度ログインしてください。', 403)
    if (['accessNotConfigured', 'serviceDisabled'].includes(reason)) return new AppError('DRIVE_API_DISABLED', 'Google Drive APIが有効になっていません。管理者へ確認してください。', 403)
    if (['rateLimitExceeded', 'userRateLimitExceeded'].includes(reason)) return new AppError('RATE_LIMITED', 'Google Drive APIの利用上限に達しました。時間を置いて再試行してください。', 403)
    return new AppError('UNKNOWN', `Google Driveへのアクセスが拒否されました。${message ? ` ${message}` : ''}`, 403)
  }
  if (response.status === 404) return new AppError('FILE_NOT_FOUND', 'Google Drive上のファイルが見つかりません。', 404)
  if (response.status === 429) return new AppError('RATE_LIMITED', 'Google Drive APIの利用上限に達しました。時間を置いて再試行してください。', 429)
  if (response.status >= 500) return new AppError('SERVER_ERROR', 'Googleのサービスで一時的な問題が発生しています。', response.status)
  return new AppError('UNKNOWN', `Google Drive APIエラー（HTTP ${response.status}）`, response.status)
}
export function userMessage(error: unknown): string {
  if (error instanceof AppError) return error.message
  if (error instanceof Error) {
    const map: Record<string, string> = {
      MANIFEST_INVALID: 'manifest.jsonが破損しています。', NOTE_JSON_INVALID: '付箋JSONが破損しています。',
      SCHEMA_UNSUPPORTED: 'このPWAでは未対応のデータ形式です。', MVSTICKY_FOLDER_NOT_FOUND: 'MvStickyフォルダが見つかりません。Windows版からCloudへ転送してください。',
      MANIFEST_NOT_FOUND: 'manifest.jsonが見つかりません。Windows版から付箋を再転送してください。'
    }
    return map[error.message] ?? error.message
  }
  return '不明なエラーが発生しました。'
}
