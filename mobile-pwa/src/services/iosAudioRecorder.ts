import { isIOSDevice } from './devicePlatform'

export type IOSRecorderState = 'idle' | 'ready' | 'recording' | 'review' | 'error' | 'unsupported'

const mimeCandidates = [
  'audio/mp4',
  'audio/mp4;codecs=mp4a.40.2',
  'audio/webm;codecs=opus',
  'audio/webm'
]

function extensionForMime(mimeType: string): string {
  const value = mimeType.toLowerCase()
  if (value.includes('audio/mp4')) return '.m4a'
  if (value.includes('audio/aac')) return '.aac'
  if (value.includes('audio/webm')) return '.webm'
  if (value.includes('audio/wav')) return '.wav'
  return '.m4a'
}

function chooseMimeType(): string | undefined {
  if (typeof MediaRecorder === 'undefined') return undefined
  return mimeCandidates.find(value => MediaRecorder.isTypeSupported(value))
}

class IOSAudioRecorderService {
  private stream: MediaStream | null = null
  private recorder: MediaRecorder | null = null
  private chunks: BlobPart[] = []
  private resultBlob: Blob | null = null
  private stopPromise: Promise<Blob | null> | null = null
  private discardOnStop = false

  state: IOSRecorderState = 'idle'
  lastErrorCode = ''
  startedAt = 0

  isSupported(): boolean {
    return isIOSDevice() &&
      typeof MediaRecorder !== 'undefined' &&
      Boolean(navigator.mediaDevices?.getUserMedia)
  }

  hasPreparedStream(): boolean {
    return Boolean(this.stream?.active)
  }

  getResult(): Blob | null {
    return this.resultBlob
  }

  async prepare(): Promise<boolean> {
    this.lastErrorCode = ''
    if (!this.isSupported()) {
      this.state = 'unsupported'
      return false
    }
    if (this.stream?.active) {
      this.state = 'ready'
      return true
    }
    try {
      this.stream = await navigator.mediaDevices.getUserMedia({ audio: true, video: false })
      this.state = 'ready'
      return true
    } catch (error) {
      const name = error instanceof DOMException ? error.name : 'MICROPHONE_ERROR'
      this.lastErrorCode = name
      this.state = 'error'
      console.warn('[MvSticky iOS audio recorder]', name)
      return false
    }
  }

  async start(): Promise<boolean> {
    if (!(await this.prepare()) || !this.stream) return false
    this.resultBlob = null
    this.chunks = []
    this.discardOnStop = false
    const mimeType = chooseMimeType()
    try {
      this.recorder = mimeType
        ? new MediaRecorder(this.stream, { mimeType })
        : new MediaRecorder(this.stream)
      this.recorder.ondataavailable = event => {
        if (event.data.size > 0) this.chunks.push(event.data)
      }
      this.recorder.onerror = event => {
        this.lastErrorCode = event.error?.name || 'MEDIA_RECORDER_ERROR'
        this.state = 'error'
        console.warn('[MvSticky iOS audio recorder]', this.lastErrorCode)
      }
      this.startedAt = Date.now()
      this.recorder.start(1000)
      this.state = 'recording'
      return true
    } catch (error) {
      this.lastErrorCode = error instanceof DOMException ? error.name : 'MEDIA_RECORDER_START_FAILED'
      this.state = 'error'
      this.releaseStream()
      return false
    }
  }

  async stop(): Promise<Blob | null> {
    if (this.stopPromise) return this.stopPromise
    if (!this.recorder || this.recorder.state === 'inactive') {
      this.releaseStream()
      return this.resultBlob
    }
    this.stopPromise = new Promise(resolve => {
      const recorder = this.recorder!
      recorder.onstop = () => {
        const type = recorder.mimeType || chooseMimeType() || 'audio/mp4'
        const blob = this.discardOnStop ? null : new Blob(this.chunks, { type })
        this.resultBlob = blob && blob.size > 0 ? blob : null
        this.state = this.resultBlob ? 'review' : 'idle'
        this.recorder = null
        this.chunks = []
        this.stopPromise = null
        this.releaseStream()
        resolve(this.resultBlob)
      }
      try {
        recorder.requestData()
      } catch {
        // Some Safari versions do not allow requestData immediately before stop.
      }
      recorder.stop()
    })
    return this.stopPromise
  }

  async stopForBackground(): Promise<Blob | null> {
    return await this.stop()
  }

  async cancel(): Promise<void> {
    this.discardOnStop = true
    if (this.recorder && this.recorder.state !== 'inactive') await this.stop()
    this.resultBlob = null
    this.chunks = []
    this.state = 'idle'
    this.releaseStream()
  }

  resetResult(): void {
    this.resultBlob = null
    this.state = 'idle'
    this.lastErrorCode = ''
  }

  releaseStream(): void {
    this.stream?.getTracks().forEach(track => track.stop())
    this.stream = null
  }

  toFile(blob: Blob, date = new Date()): File {
    const pad = (value: number) => String(value).padStart(2, '0')
    const timestamp = `${date.getFullYear()}${pad(date.getMonth() + 1)}${pad(date.getDate())}_${pad(date.getHours())}${pad(date.getMinutes())}${pad(date.getSeconds())}`
    const mimeType = blob.type || 'audio/mp4'
    return new File([blob], `recording_${timestamp}${extensionForMime(mimeType)}`, {
      type: mimeType,
      lastModified: date.getTime()
    })
  }
}

export const iosAudioRecorder = new IOSAudioRecorderService()
export { chooseMimeType, extensionForMime }
