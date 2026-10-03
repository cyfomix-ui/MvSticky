<script setup lang="ts">
import { computed, ref, watch, onMounted, onBeforeUnmount } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useLocalNotesStore } from '../stores/localNotes'
import { useAuthStore } from '../stores/auth'
import { useNotesStore } from '../stores/notes'
import type { LocalNoteKind } from '../services/localNotes'
import { takePendingCapture, clearPendingCapture } from '../services/nativeCapture'
import { getDeviceDisplayName } from '../services/connectionTracker'
import { isIOSDevice } from '../services/devicePlatform'
import { iosAudioRecorder } from '../services/iosAudioRecorder'
import { createSpeechRecognition, type SpeechRecognitionLike } from '../services/speechRecognition'
import { requestMicrophonePermission, type MicrophonePermissionResult } from '../services/microphonePermission'
import { MobileCloudWriter } from '../services/mobileCloudWriter'
import { t } from '../services/i18n'
import { acceptsMedia, mediaAccept, mediaPickerOptions } from '../services/mediaSelection'

const route = useRoute()
const router = useRouter()
const localNotes = useLocalNotesStore()
const auth = useAuthStore()
const notes = useNotesStore()
const ios = isIOSDevice()

const kind = ref<LocalNoteKind>('text')
const title = ref('')
const body = ref('')
const files = ref<File[]>([])
const status = ref('')
const saving = ref(false)
const progress = ref(0)
const input = ref<HTMLInputElement>()
const bodyInput = ref<HTMLTextAreaElement>()
const iosFallbackInput = ref<HTMLInputElement>()
const previewUrl = ref('')
const iosFallback = ref(false)
const recording = ref(false)
const recordingSeconds = ref(0)
const speechListening = ref(false)
const speechSupported = ref(false)
const speechInterim = ref('')
const speechPermissionProblem = ref<MicrophonePermissionResult | ''>('')
const speechInputMode = ref(route.query.speech === '1' || Boolean(route.query.speechPermission))
const speechOverlay = ref('')
const quickCapture=ref(route.query.quick==='1')
const cloudCaptureMode=computed(()=>false)
let recordingTimer = 0
let speechOverlayTimer = 0
let recognition: SpeechRecognitionLike | null = null
let speechStopRequested = false
let speechCommittedText = ''
let speechSessionBase = ''
let speechLatestDraft = ''

type FilePickerWindow = Window & { showOpenFilePicker?: (options: ReturnType<typeof mediaPickerOptions>) => Promise<Array<{getFile(): Promise<File>}>> }
function pickerOptions() { return mediaPickerOptions(kind.value) }

async function chooseDeviceFiles(): Promise<boolean> {
  const options = pickerOptions()
  const picker = (window as FilePickerWindow).showOpenFilePicker
  if (!options || typeof picker !== 'function') return false
  try {
    const handles = await picker(options)
    const incoming = await Promise.all(handles.map(handle => handle.getFile()))
    if (incoming.length) appendFiles(incoming)
    return true
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') return true
    return false
  }
}

const kindInfo = computed(() => ({
  text: { icon: '📝', ja: '文章', en: 'Text', accent: 'text' },
  audio: { icon: '🎙️', ja: '録音', en: 'Recording', accent: 'audio' },
  music: { icon: '🎧', ja: '音楽', en: 'Music', accent: 'music' },
  camera: { icon: '📷', ja: '写真', en: 'Photo', accent: 'camera' },
  video: { icon: '🎦', ja: '録画', en: 'Recording video', accent: 'video' },
  movie: { icon: '🎞️', ja: '動画', en: 'Video file', accent: 'movie' },
  file: { icon: '📎', ja: 'ファイル', en: 'File', accent: 'file' }
}[kind.value]))

const accept = computed(() => mediaAccept(kind.value))
const photoLibrary = ref(false)
const captureMode = computed<'environment' | undefined>(() => (kind.value === 'camera' && !photoLibrary.value) || kind.value === 'video' ? 'environment' : undefined)
const allowMultiple = computed(() => ['music','movie','file'].includes(kind.value))
const needsFile = computed(() => kind.value !== 'text')
const iosAudioMode = computed(() => ios && kind.value === 'audio')
const previewFile = computed(() => files.value.at(-1))
const previewKind = computed(() => {
  const file = previewFile.value
  if (!file) return 'none'
  if (file.type.startsWith('image/')) return 'image'
  if (file.type.startsWith('video/')) return 'video'
  if (file.type.startsWith('audio/')) return 'audio'
  if (file.type === 'application/pdf' || file.name.toLowerCase().endsWith('.pdf')) return 'pdf'
  return 'file'
})
type SelectedBadgeKind = 'movie' | 'music' | 'image' | 'file'
type SelectedBadge = { kind: SelectedBadgeKind; text: string; aria: string }
function selectedBadge(file?: File | null): SelectedBadge {
  const name = String(file?.name ?? '').toLowerCase()
  const type = String(file?.type ?? '').toLowerCase()
  if (type.startsWith('video/') || name.endsWith('.mp4') || name.endsWith('.m4v') || name.endsWith('.mov') || name.endsWith('.webm')) {
    return { kind: 'movie', text: '▶', aria: t('動画', 'Video') }
  }
  if (type.startsWith('audio/') || name.endsWith('.mp3') || name.endsWith('.wav') || name.endsWith('.m4a') || name.endsWith('.aac') || name.endsWith('.flac') || name.endsWith('.ogg') || name.endsWith('.opus')) {
    return { kind: 'music', text: '♫', aria: t('音楽', 'Music') }
  }
  if (type.startsWith('image/')) return { kind: 'image', text: '🎨', aria: t('静止画', 'Image') }
  return { kind: 'file', text: '📎', aria: t('添付', 'Attachment') }
}
const previewBadge = computed(() => selectedBadge(previewFile.value))
const recordingTime = computed(() => {
  const minutes = Math.floor(recordingSeconds.value / 60)
  const seconds = recordingSeconds.value % 60
  return `${String(minutes).padStart(2, '0')}:${String(seconds).padStart(2, '0')}`
})

function timestamp(date = new Date()) {
  const pad = (value: number) => String(value).padStart(2, '0')
  return `${date.getFullYear()}${pad(date.getMonth() + 1)}${pad(date.getDate())}_${pad(date.getHours())}${pad(date.getMinutes())}${pad(date.getSeconds())}`
}
function generatedTitle() { return `${getDeviceDisplayName()}_${timestamp()}` }
function updatePreview() {
  if (previewUrl.value) URL.revokeObjectURL(previewUrl.value)
  previewUrl.value = previewFile.value ? URL.createObjectURL(previewFile.value) : ''
}
function applyFiles(next: File[]) {
  files.value = next
  updatePreview()
  if (!next.length) return
  if (['camera', 'audio', 'video'].includes(kind.value)) title.value = generatedTitle()
  else if (!title.value) title.value = next[0].name.replace(/\.[^.]+$/, '')
}
function microphoneMessage() {
  return t(
    'マイクを使用できません。iPhoneの設定でMvStickyまたはSafariのマイク使用を許可してください。',
    'The microphone is unavailable. Allow microphone access for MvSticky or Safari in iPhone Settings.'
  )
}

function speechPermissionMessage(problem: MicrophonePermissionResult) {
  if (problem === 'denied') {
    return t(
      'マイクの使用が拒否されています。端末またはWebサイトの設定でマイクを許可し、MvStickyへ戻って「再試行」を押してください。',
      'Microphone access is denied. Allow it in the device or website settings, return to MvSticky, then tap Retry.'
    )
  }
  if (problem === 'unsupported') {
    return t(
      'この環境ではマイク権限を要求できません。HTTPSで開いていることと、対応ブラウザであることを確認してください。',
      'This environment cannot request microphone access. Confirm that the app is opened over HTTPS in a supported browser.'
    )
  }
  return t(
    'マイクを開始できませんでした。ほかのアプリがマイクを使用していないか確認して再試行してください。',
    'The microphone could not be started. Check whether another app is using it, then retry.'
  )
}

function showSpeechOverlay(message: string) {
  window.clearTimeout(speechOverlayTimer)
  speechOverlay.value = message
  speechOverlayTimer = window.setTimeout(() => { speechOverlay.value = '' }, 2200)
}

async function startIOSRecording() {
  status.value = ''
  const started = await iosAudioRecorder.start()
  if (!started) {
    status.value = iosAudioRecorder.state === 'unsupported'
      ? t('この端末ではPWA内録音を利用できません。録音済み音声ファイルを選択してください。', 'In-app recording is unavailable. Choose a previously recorded audio file.')
      : microphoneMessage()
    iosFallback.value = iosAudioRecorder.state === 'unsupported'
    return
  }
  recording.value = true
  recordingSeconds.value = 0
  window.clearInterval(recordingTimer)
  recordingTimer = window.setInterval(() => { recordingSeconds.value += 1 }, 1000)
}

async function stopIOSRecording(background = false) {
  if (!recording.value && iosAudioRecorder.state !== 'recording') return
  window.clearInterval(recordingTimer)
  const blob = background
    ? await iosAudioRecorder.stopForBackground()
    : await iosAudioRecorder.stop()
  recording.value = false
  if (blob?.size) {
    applyFiles([iosAudioRecorder.toFile(blob)])
    status.value = background
      ? t('録音を安全に停止しました。内容を確認して保存してください。', 'Recording stopped safely. Review it before saving.')
      : t('録音しました。試聴して保存してください。', 'Recording complete. Preview and save it.')
  }
}

async function retakeIOSRecording() {
  window.clearInterval(recordingTimer)
  if (recording.value) await iosAudioRecorder.cancel()
  else iosAudioRecorder.resetResult()
  recording.value = false
  recordingSeconds.value = 0
  applyFiles([])
  status.value = ''
}

function appendFiles(incoming: File[]) {
  if (!incoming.length) return
  const accepted = incoming.filter(file => acceptsMedia(kind.value, file))
  if (accepted.length !== incoming.length) {
    status.value = kind.value === 'music'
      ? t('音声ファイルを選択してください。','Choose audio files.')
      : kind.value === 'movie'
        ? t('動画ファイルを選択してください。','Choose video files.')
        : status.value
  }
  if (!accepted.length) return
  if (allowMultiple.value) {
    const merged = [...files.value]
    for (const file of accepted) {
      const duplicate = merged.some(x => x.name === file.name && x.size === file.size && x.lastModified === file.lastModified)
      if (!duplicate) merged.push(file)
    }
    applyFiles(merged)
  } else applyFiles(accepted)
}
function selected(event: Event) {
  const element = event.target as HTMLInputElement
  appendFiles([...(element.files ?? [])])
  element.value = ''
}
async function openPicker() {
  if (iosAudioMode.value && iosFallback.value) { iosFallbackInput.value?.click(); return }
  if (await chooseDeviceFiles()) return
  input.value?.click()
}
function removeFile(index: number) {
  applyFiles(files.value.filter((_, fileIndex) => fileIndex !== index))
}
async function discard() {
  if (iosAudioMode.value) await iosAudioRecorder.cancel()
  stopSpeechRecognition(false)
  clearPendingCapture()
  sessionStorage.removeItem('mvsticky.local-draft')
  sessionStorage.setItem('mvsticky.skip-next-board-sync', '1')
  await router.push('/board')
}

function quickStamp(){const d=new Date(),pad=(n:number)=>String(n).padStart(2,'0');return `${d.getFullYear()}${pad(d.getMonth()+1)}${pad(d.getDate())}-${pad(d.getHours())}${pad(d.getMinutes())}${pad(d.getSeconds())}`}
function quickPrefix(){return kind.value==='text'?'Txt':kind.value==='audio'?'Rec':kind.value==='camera'?'Pic':kind.value==='video'?'Mov':''}
function normalizedQuickFiles(){const prefix=quickPrefix();if(!prefix)return files.value;const stamp=quickStamp();return files.value.map((f,i)=>{const ext=f.name.includes('.')?f.name.slice(f.name.lastIndexOf('.')):(f.type.startsWith('image/')?'.jpg':f.type.startsWith('video/')?'.mp4':f.type.startsWith('audio/')?'.m4a':'');return new File([f],`${prefix}-${stamp}${i?`-${i+1}`:''}${ext}`,{type:f.type,lastModified:f.lastModified})})}
async function save() {
  if(saving.value)return
  saving.value=true
  status.value=cloudCaptureMode.value?t('Google Driveへ保存しています…','Saving to Google Drive...'):t('Localへ保存しています…','Saving locally...')
  progress.value=0
  try {
    const quickTitle=title.value.trim()||(quickCapture.value&&quickPrefix()?`${quickPrefix()}-${quickStamp()}`:'')
    const payloadFiles=quickCapture.value?normalizedQuickFiles():files.value
    if(cloudCaptureMode.value){
      if(!confirm(t('Google Driveへアップロードしますか？','Upload to Google Drive?'))){status.value=t('アップロードをキャンセルしました。','Upload cancelled.');return}
      if(!auth.authenticated)await auth.ensureConnected(true)
      const writer=new MobileCloudWriter(()=>auth.accessToken)
      const uploaded=await writer.send({title:quickTitle,text:kind.value==='text'?body.value:'',files:payloadFiles,sourceKind:kind.value},p=>{status.value=p.stage+(p.fileName?` : ${p.fileName}`:'');progress.value=p.percent})
      await notes.acceptUploaded(uploaded)
      sessionStorage.setItem('mvsticky.focus-note-id',uploaded.NoteId)
    }else{
      const local=await localNotes.create(kind.value,quickTitle,kind.value==='text'?body.value:'',payloadFiles)
      sessionStorage.setItem('mvsticky.focus-note-id',`local:${local.localNoteId}`)
    }
    sessionStorage.removeItem('mvsticky.local-draft')
    if(iosAudioMode.value)iosAudioRecorder.resetResult()
    clearPendingCapture()
    sessionStorage.setItem('mvsticky.skip-next-board-sync','1')
    await router.push('/board')
  } catch (error) {
    status.value=error instanceof Error?error.message:String(error)
  } finally {
    saving.value=false
  }
}

async function startSpeechRecognition() {
  if (speechListening.value) {
    stopSpeechRecognition(true)
    return
  }

  speechPermissionProblem.value = ''
  const permission = await requestMicrophonePermission()
  if (permission !== 'granted') {
    speechPermissionProblem.value = permission
    status.value = speechPermissionMessage(permission)
    return
  }

  recognition = recognition || createSpeechRecognition()
  if (!recognition) {
    speechSupported.value = false
    status.value = t('このブラウザでは音声認識を利用できません。iPhone/iPadではSiriが有効か確認してください。', 'Speech recognition is not available in this browser. On iPhone or iPad, confirm that Siri is enabled.')
    return
  }
  speechSupported.value = true
  speechInterim.value = ''
  speechSessionBase = body.value
  speechCommittedText = ''
  speechLatestDraft = ''
  speechStopRequested = false
  recognition.lang = (navigator.language || '').toLowerCase().startsWith('ja') ? 'ja-JP' : (navigator.language || 'ja-JP')
  // Chrome for Android is much more reliable in one-shot mode. The user can
  // tap REC again for the next phrase, while every result is committed below.
  recognition.continuous = !/Android/i.test(navigator.userAgent)
  recognition.interimResults = true
  recognition.maxAlternatives = 1
  const applyRecognizedText = (recognizedText: string) => {
    const recognized = recognizedText.trim()
    const next = recognized
      ? `${speechSessionBase}${speechSessionBase && !speechSessionBase.endsWith('\n') ? '\n' : ''}${recognized}`
      : speechSessionBase
    body.value = next
    // Some Android Chrome/PWA builds do not repaint a focused textarea from a
    // Web Speech callback until the next user event. Updating the actual input
    // element as well keeps the visible editor and the Vue model synchronized.
    if (bodyInput.value && bodyInput.value.value !== next) bodyInput.value.value = next
  }
  recognition.onresult = event => {
    let confirmed = ''
    let interim = ''
    for (let index = 0; index < event.results.length; index += 1) {
      const result = event.results[index]
      const alternative = result[0] ?? result.item?.(0) ?? null
      const text = String(alternative?.transcript ?? '').trim()
      if (result.isFinal) confirmed += text
      else interim += text
    }
    speechCommittedText = confirmed
    speechInterim.value = interim.trim()
    speechLatestDraft = `${confirmed}${interim}`.trim()
    applyRecognizedText(speechLatestDraft)
  }
  recognition.onerror = event => {
    speechListening.value = false
    speechInterim.value = ''
    if (event.error === 'not-allowed' || event.error === 'service-not-allowed') {
      speechPermissionProblem.value = 'denied'
      status.value = speechPermissionMessage('denied')
    } else {
      status.value = t('音声認識を開始できませんでした。', 'Speech recognition could not start.')
    }
  }
  recognition.onend = () => {
    const stoppedByUser = speechStopRequested
    const endedWhileListening = speechListening.value
    speechListening.value = false
    if(speechInterim.value.trim())speechCommittedText=`${speechCommittedText}${speechInterim.value}`
    speechLatestDraft = speechCommittedText.trim()
    applyRecognizedText(speechLatestDraft)
    speechInterim.value = ''
    speechStopRequested = false
    if (endedWhileListening && !stoppedByUser) showSpeechOverlay(t('認識停止', 'Recognition stopped'))
  }
  try {
    recognition.start()
    speechListening.value = true
    status.value = ''
    showSpeechOverlay(t('認識開始', 'Recognition started'))
  } catch {
    speechListening.value = false
    status.value = t('音声認識を開始できませんでした。', 'Speech recognition could not start.')
  }
}

function stopSpeechRecognition(showOverlay = false) {
  speechStopRequested = true
  if (recognition) {
    try { recognition.stop() } catch { /* already stopped */ }
  }
  const wasListening = speechListening.value
  speechListening.value = false
  speechInterim.value = ''
  status.value = ''
  if (showOverlay && wasListening) showSpeechOverlay(t('認識停止', 'Recognition stopped'))
}

async function stopForBackground() {
  if (iosAudioMode.value && recording.value) await stopIOSRecording(true)
}
function visibilityChanged() { if (document.visibilityState === 'hidden') void stopForBackground() }

onMounted(async () => {
  const requestedKind = String(route.query.kind || 'text')
  if (['text', 'audio', 'music', 'camera', 'video', 'movie', 'file'].includes(requestedKind)) kind.value = requestedKind as LocalNoteKind
  const pending = takePendingCapture(kind.value)
  if (pending.length) applyFiles(pending)
  quickCapture.value=route.query.quick==='1'
  const draft = sessionStorage.getItem('mvsticky.local-draft')
  if (draft && !title.value) {
    try {
      const saved = JSON.parse(draft)
      if (saved.kind === kind.value) {
        title.value = saved.title || ''
        body.value = saved.body || ''
      }
    } catch { /* ignore one bad draft */ }
  }

  if (kind.value === 'text') {
    speechInputMode.value = route.query.speech === '1' || Boolean(route.query.speechPermission)
    speechSupported.value = Boolean(createSpeechRecognition())
    const permissionProblem = String(route.query.speechPermission || '')
    if (['denied', 'unsupported', 'error'].includes(permissionProblem)) {
      speechPermissionProblem.value = permissionProblem as MicrophonePermissionResult
      status.value = speechPermissionMessage(speechPermissionProblem.value)
    }
    if (route.query.speech === '1') {
      bodyInput.value?.focus()
      await startSpeechRecognition()
    }
    if (route.query.speech || route.query.speechPermission) {
      const query = { ...route.query }
      delete query.speech
      delete query.speechPermission
      void router.replace({ query })
    }
  }
  if (iosAudioMode.value && !pending.length) {
    const recovered = iosAudioRecorder.getResult()
    if (recovered?.size) applyFiles([iosAudioRecorder.toFile(recovered)])
    iosFallback.value = route.query.iosFallback === '1' || !iosAudioRecorder.isSupported()
    if (iosAudioRecorder.state === 'error') status.value = microphoneMessage()
  }
  document.addEventListener('visibilitychange', visibilityChanged)
  window.addEventListener('pagehide', stopForBackground)
})

watch([title, body, kind], () => {
  sessionStorage.setItem('mvsticky.local-draft', JSON.stringify({ kind: kind.value, title: title.value, body: body.value }))
})

onBeforeUnmount(() => {
  window.clearInterval(recordingTimer)
  window.clearTimeout(speechOverlayTimer)
  stopSpeechRecognition(false)
  document.removeEventListener('visibilitychange', visibilityChanged)
  window.removeEventListener('pagehide', stopForBackground)
  if (iosAudioMode.value && recording.value) void stopIOSRecording(true)
  else if (iosAudioMode.value) iosAudioRecorder.releaseStream()
  if (previewUrl.value) URL.revokeObjectURL(previewUrl.value)
})
</script>

<template>
<main class="add-page padded-page native-add-page" :class="[`add-kind-${kindInfo.accent}`,{'speech-input-page':speechInputMode}]">
  <div v-if="speechOverlay" class="speech-state-overlay" role="status" aria-live="polite">{{speechOverlay}}</div>
  <header class="native-add-header"><button v-if="quickCapture&&kind==='text'" type="button" class="quick-speech-save" @click="save">保存</button><span aria-hidden="true">{{kindInfo.icon}}</span><h1>{{speechInputMode?t('音声入力で追加','Add by dictation'):t(kindInfo.ja+'を追加','Add '+kindInfo.en)}}</h1></header>
  <div class="add-flow-header"><p>{{t('内容を確認して「端末に保存」を押してください。','Review your note, then choose Save to device.')}}</p></div>
  <label v-if="kind==='camera'" class="photo-source-choice"><input v-model="photoLibrary" type="checkbox">{{t('撮影せず、端末の写真から選ぶ','Choose an existing photo')}}</label>
  <label class="floating-input-field add-title-field"><span>{{t('タイトル','Title')}}</span><input v-model="title" :placeholder="t('タイトルを入力','Enter a title')"></label>

  <section v-if="kind==='text'" class="text-body-field">
    <div v-if="speechPermissionProblem" class="speech-permission-panel" role="alert">
      <strong>{{t('マイクの許可が必要です','Microphone permission is required')}}</strong>
      <p>{{status}}</p>
      <p v-if="ios&&speechPermissionProblem==='denied'">{{t('iPhone/iPadでは「設定」→「プライバシーとセキュリティ」→「マイク」でSafariまたはMvStickyを許可してください。Safariで拒否した場合は、MvStickyのWebサイト設定でもマイクを「許可」にしてください。','On iPhone or iPad, open Settings → Privacy & Security → Microphone and allow Safari or MvSticky. If the site was denied in Safari, also set Microphone to Allow in the MvSticky website settings.')}}</p>
      <button type="button" @click="startSpeechRecognition">{{t('再試行','Retry')}}</button>
    </div>
    <div v-if="speechInputMode" class="text-body-input-wrap speech">
      <label class="floating-area-label text-body-label" for="text-body-input">{{t('本文','Body')}}</label>
      <button type="button" class="speech-rec-button" :class="{listening:speechListening}" :aria-label="speechListening?t('音声認識を停止','Stop speech recognition'):t('音声認識を開始','Start speech recognition')" @click="startSpeechRecognition">{{speechListening?'■':'REC'}}</button>
      <textarea id="text-body-input" ref="bodyInput" v-model="body" rows="16"></textarea>
      <small v-if="speechInterim" class="speech-interim">{{speechInterim}}</small>
    </div>
    <template v-else>
      <div class="floating-textarea-field"><label for="text-body-input">{{t('本文','Body')}}</label><textarea id="text-body-input" ref="bodyInput" v-model="body" rows="16"></textarea></div>
    </template>
    <small v-if="speechInputMode&&!speechSupported&&!speechPermissionProblem">{{t('音声認識は対応ブラウザで利用できます。','Speech recognition is available in supported browsers.')}}</small>
  </section>

  <section v-if="iosAudioMode&&!files.length&&!iosFallback" class="ios-recorder-panel" :class="{recording}">
    <div class="ios-recorder-status">
      <i :class="{active:recording}" aria-hidden="true"/>
      <strong>{{recording?t('録音中','Recording'):t('iOSマイク録音','iOS microphone recording')}}</strong>
      <time>{{recordingTime}}</time>
    </div>
    <div class="ios-recorder-actions">
      <button v-if="!recording" type="button" class="primary" @click="startIOSRecording">{{t('録音開始','Start recording')}}</button>
      <button v-else type="button" class="record-stop-button" @click="stopIOSRecording()">{{t('録音停止','Stop recording')}}</button>
      <button type="button" @click="discard">{{t('キャンセル','Cancel')}}</button>
    </div>
  </section>

  <section v-if="iosAudioMode&&iosFallback&&!files.length" class="ios-audio-fallback">
    <p>{{t('ボイスメモなどで録音し、“ファイルに保存”した音声を選択してください。','Record with Voice Memos, save it to Files, then select the audio file.')}}</p>
    <input ref="iosFallbackInput" class="native-picker-input" type="file" accept="audio/*,.m4a,.mp3,.aac,.wav" @change="selected">
    <button type="button" class="native-picker-button" @click="openPicker">{{t('録音済み音声を選択','Choose recorded audio')}}</button>
  </section>

  <section v-if="needsFile&&!files.length&&!iosAudioMode" class="native-picker-card">
    <input ref="input" class="native-picker-input" type="file" :accept="accept" :capture="captureMode" :multiple="allowMultiple" @change="selected">
    <button type="button" class="native-picker-button" @click="openPicker">{{kind==='camera'?(photoLibrary?t('写真を選択','Choose photo'):t('カメラを起動','Open camera')):kind==='audio'?t('録音アプリを起動','Open recorder'):kind==='video'?t('動画撮影を起動','Open video recorder'):kind==='music'?t('端末の音楽を選択','Choose music from device'):kind==='movie'?t('端末の動画を選択','Choose video from device'):t('端末のファイルを選択','Choose a device file')}}</button>
    <small>{{t('端末やブラウザによって利用できるアプリが表示されます。','Available apps depend on the device and browser.')}}</small>
  </section>

  <section v-if="files.length" class="captured-media-preview" :class="`preview-${previewKind}`">
    <div v-if="previewKind!=='none'" class="selected-preview-badge" :class="`badge-${previewBadge.kind}`" :aria-label="previewBadge.aria">
      <template v-if="previewBadge.kind==='movie'">
        <span class="film-edge left" aria-hidden="true"></span>
        <span class="badge-symbol">{{previewBadge.text}}</span>
        <span class="film-edge right" aria-hidden="true"></span>
      </template>
      <template v-else>
        <span class="badge-symbol">{{previewBadge.text}}</span>
      </template>
    </div>
    <img v-if="previewKind==='image'" :src="previewUrl" :alt="title">
    <video v-else-if="previewKind==='video'" :src="previewUrl" controls playsinline></video>
    <audio v-else-if="previewKind==='audio'" :src="previewUrl" controls preload="metadata"></audio>
    <iframe v-else-if="previewKind==='pdf'" :src="previewUrl" :title="title"></iframe>
    <div v-else class="generic-file-preview"><span aria-hidden="true">📎</span><strong>{{files.length===1?t('添付ファイルを選択済み','Attachment selected'):t(`${files.length}件のファイルを選択済み`,`${files.length} files selected`)}}</strong></div>
    <ul v-if="files.length" class="selected-file-list" :aria-label="t('選択済みファイル','Selected files')">
      <li v-for="(file,index) in files" :key="`${file.name}:${file.size}:${file.lastModified}`" :class="{current:file===previewFile}">
        <button type="button" class="selected-file-name" @click="applyFiles([...files.slice(0,index),...files.slice(index+1),file])">
          <span class="selected-file-kind" :class="`badge-${selectedBadge(file).kind}`" :aria-label="selectedBadge(file).aria">
            <template v-if="selectedBadge(file).kind==='movie'">
              <span class="film-edge left" aria-hidden="true"></span>
              <span class="badge-symbol">{{selectedBadge(file).text}}</span>
              <span class="film-edge right" aria-hidden="true"></span>
            </template>
            <template v-else>
              <span class="badge-symbol">{{selectedBadge(file).text}}</span>
            </template>
          </span>
          <span class="selected-file-label">{{file.name}}</span>
        </button>
        <button type="button" class="selected-file-remove" :aria-label="t('選択から外す','Remove from selection')" @click="removeFile(index)">×</button>
      </li>
    </ul>
    <button v-if="iosAudioMode" type="button" class="replace-media-button" :disabled="saving" @click="retakeIOSRecording">{{t('録り直す','Record again')}}</button>
    <button v-else type="button" class="replace-media-button" :disabled="saving" @click="openPicker">{{allowMultiple?t('ファイルを追加','Add more files'):t('撮り直す／選び直す','Retake / choose again')}}</button>
    <input v-if="!iosAudioMode" ref="input" class="native-picker-input" type="file" :accept="accept" :capture="captureMode" :multiple="allowMultiple" @change="selected">
  </section>

  <progress v-if="saving&&progress" max="100" :value="progress"/>
  <div class="form-actions add-send-actions">
    <button class="primary add-save-button" :class="{busy:saving,'cloud-save':cloudCaptureMode,'local-save':!cloudCaptureMode}" :disabled="saving||(needsFile&&!files.length)||(!title.trim()&&!body.trim()&&!files.length)" :title="saving?(cloudCaptureMode?t('ドライブへ保存中…','Saving to Drive...'):t('Localへ保存中…','Saving locally...')):(cloudCaptureMode?t('ドライブへ保存','Save to Drive'):t('端末に保存','Save to device'))" :aria-label="saving?t('保存中…','Saving...'):(cloudCaptureMode?t('ドライブへ保存','Save to Drive'):t('端末に保存','Save to device'))" @click="save">
      <svg v-if="cloudCaptureMode" viewBox="0 0 24 24" aria-hidden="true"><path class="save-cloud" d="M7.5 19h10a4.5 4.5 0 0 0 .8-8.9A6.5 6.5 0 0 0 5.7 8.7 5.2 5.2 0 0 0 7.5 19Z"/><path class="save-arrow" d="M11 16V9.8L8.6 12.2 7.2 10.8 12 6l4.8 4.8-1.4 1.4L13 9.8V16h-2Z"/></svg>
      <svg v-else viewBox="0 0 24 24" aria-hidden="true"><path class="save-cloud" d="M4 4h16v16H4z"/><path class="save-arrow" d="M12 17.4 7.2 12.6l1.4-1.4 2.4 2.4V7h2v6.6l2.4-2.4 1.4 1.4-4.8 4.8Z"/></svg>
      <span>{{saving?t('保存中…','Saving...'):t('端末に保存','Save to device')}}</span>
    </button>
    <button class="add-discard-button" :disabled="saving" :title="t('キャンセル','Cancel')" :aria-label="t('キャンセル','Cancel')" @click="discard">
      <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8 3h8l1 2h4v2H3V5h4l1-2Zm-2 6h12l-1 12H7L6 9Zm3 2v7h2v-7H9Zm4 0v7h2v-7h-2Z"/></svg>
    <span>{{t('キャンセル','Cancel')}}</span></button>
  </div>
  <p role="status">{{status}}</p>
</main>
</template>
