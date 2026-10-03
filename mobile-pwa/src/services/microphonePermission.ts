export type MicrophonePermissionResult = 'granted' | 'denied' | 'unsupported' | 'error'

function stopTracks(stream: MediaStream) {
  for (const track of stream.getTracks()) track.stop()
}

export async function requestMicrophonePermission(): Promise<MicrophonePermissionResult> {
  if (!window.isSecureContext || !navigator.mediaDevices?.getUserMedia) return 'unsupported'

  try {
    const stream = await navigator.mediaDevices.getUserMedia({ audio: true, video: false })
    stopTracks(stream)
    return 'granted'
  } catch (error) {
    const name = error instanceof DOMException ? error.name : ''
    if (name === 'NotAllowedError' || name === 'SecurityError') return 'denied'
    return 'error'
  }
}
