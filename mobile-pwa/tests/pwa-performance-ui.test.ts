import {beforeEach,describe,expect,it,vi} from 'vitest'
import {flushPromises,mount} from '@vue/test-utils'
import {createMemoryHistory,createRouter} from 'vue-router'
const mocks=vi.hoisted(()=>({loadMedia:vi.fn(),loadStoredMedia:vi.fn(),resolvePreview:vi.fn(),resolveStoredPreview:vi.fn(),create:vi.fn(),update:vi.fn(),connect:vi.fn()}))
vi.mock('../src/stores/notes',()=>({useNotesStore:()=>({...mocks,previewsRootId:'',reader:mocks})}))
vi.mock('../src/stores/localNotes',()=>({useLocalNotesStore:()=>({create:mocks.create,update:mocks.update,notes:[]})}))
vi.mock('../src/stores/auth',()=>({useAuthStore:()=>({authenticated:false,ensureConnected:mocks.connect})}))
vi.mock('../src/services/connectionTracker',()=>({getDeviceDisplayName:()=> 'Test device'}))
vi.mock('../src/services/i18n',()=>({t:(ja:string)=>ja}))
import MediaBlock from '../src/components/MediaBlock.vue'
import PreviewImage from '../src/components/PreviewImage.vue'
import MobileAddView from '../src/views/MobileAddView.vue'
import BottomDrawer from '../src/components/BottomDrawer.vue'
import {setPendingCapture,clearPendingCapture} from '../src/services/nativeCapture'
import {acceptsMedia,mediaAccept,mediaPickerOptions} from '../src/services/mediaSelection'
const media={BlockId:'image',RelativePath:'media/note1/image.png',Category:'Image',SizeBytes:4,MimeType:'image/png'}
const local=()=>({blob:new Blob(['data'],{type:'image/png'}),contentType:'image/png',file:{id:'image',name:'image.png'},cacheHit:true})
beforeEach(()=>{vi.resetAllMocks();mocks.loadStoredMedia.mockResolvedValue(null);mocks.resolveStoredPreview.mockResolvedValue(null);mocks.create.mockResolvedValue({localNoteId:'created'});clearPendingCapture();Object.defineProperty(Image.prototype,'decode',{configurable:true,value:vi.fn(async()=>{})});vi.mocked(URL.createObjectURL).mockReturnValue('blob:test')})
async function routerAt(url:string){const router=createRouter({history:createMemoryHistory(),routes:[{path:'/:pathMatch(.*)*',component:{template:'<div />'}}]});await router.push(url);await router.isReady();return router}
describe('quiet local media display',()=>{
 it('shows a cached attachment automatically without download or loading text',async()=>{
  mocks.loadStoredMedia.mockResolvedValue(local())
  const wrapper=mount(MediaBlock,{props:{media}})
  expect(wrapper.text()).not.toContain('読み込み中');await flushPromises()
  expect(wrapper.find('img').attributes('src')).toBe('blob:test');expect(mocks.loadMedia).not.toHaveBeenCalled();expect(wrapper.text()).not.toContain('読み込み中');wrapper.unmount()
 })
 it('shows progress only after the reader starts downloading',async()=>{
  let finish:(v:ReturnType<typeof local>)=>void=()=>{}
  mocks.loadMedia.mockImplementation((_path,_progress,options)=>{options.onDownloadStart();return new Promise(resolve=>{finish=resolve})})
  const wrapper=mount(MediaBlock,{props:{media,autoplay:true}});await flushPromises()
  expect(wrapper.text()).toContain('読み込み中');finish(local());await flushPromises();expect(wrapper.text()).not.toContain('読み込み中');wrapper.unmount()
 })
 it('uses a saved preview before the original image or Drive',async()=>{
  mocks.resolveStoredPreview.mockResolvedValue('blob:preview')
  const wrapper=mount(PreviewImage,{props:{alt:'Test',smallPath:'previews/note1/preview.png',fallbackMediaPath:media.RelativePath}});await flushPromises()
  expect(wrapper.find('img').attributes('src')).toBe('blob:preview');expect(mocks.loadStoredMedia).not.toHaveBeenCalled();expect(mocks.resolvePreview).not.toHaveBeenCalled();wrapper.unmount()
 })
 it('uses the local original when a thumbnail has not been downloaded',async()=>{
  mocks.loadStoredMedia.mockResolvedValue(local())
  const wrapper=mount(PreviewImage,{props:{alt:'Test',smallPath:'previews/note1/preview.png',fallbackMediaPath:media.RelativePath}});await flushPromises()
  expect(wrapper.find('img').exists()).toBe(true);expect(mocks.resolvePreview).not.toHaveBeenCalled();wrapper.unmount()
 })
 it('does not fetch thumbnails for hidden board pages',async()=>{
  const wrapper=mount(PreviewImage,{props:{alt:'Test',smallPath:'previews/note1/preview.png',allowRemote:false}});await flushPromises();expect(mocks.resolvePreview).not.toHaveBeenCalled();wrapper.unmount()
 })
})
describe('consistent add and review flow',()=>{
 it.each(['music','movie','camera','video','audio','file'])('routes %s to the review screen without launching a picker',async kind=>{
  const router=await routerAt('/board'),wrapper=mount(BottomDrawer,{props:{updatePhase:'idle',updateMessage:'',updateAvailable:false},global:{plugins:[router]}})
  const selectors:Record<string,string>={music:'.add-music-file',movie:'.add-movie-file',camera:'.add-camera-photo',video:'.add-record-video',audio:'.add-record-audio',file:'.add-file'}
  const button=kind==='file'?wrapper.findAll('.add-fan button').at(-1)!:wrapper.find(selectors[kind])
  await button.trigger('click');await flushPromises();expect(router.currentRoute.value.query.kind).toBe(kind);expect(router.currentRoute.value.query.quick).toBeUndefined();expect(mocks.connect).not.toHaveBeenCalled();wrapper.unmount()
 })
 it('accepts M4A from the file input and saves only after review',async()=>{
  const router=await routerAt('/add?kind=music'),wrapper=mount(MobileAddView,{global:{plugins:[router]}});await flushPromises()
  const input=wrapper.find('input[type=file]'),file=new File(['audio'],'sample.m4a',{type:'audio/mp4'})
  Object.defineProperty(input.element,'files',{configurable:true,value:[file]});await input.trigger('change');await flushPromises()
  expect(mocks.create).not.toHaveBeenCalled();expect(wrapper.text()).toContain('sample.m4a');expect(wrapper.text()).toContain('端末に保存')
  await wrapper.find('.add-save-button').trigger('click');await flushPromises()
  expect(mocks.create).toHaveBeenCalledWith('music','sample','',[file]);expect(mocks.update).not.toHaveBeenCalled();expect(mocks.connect).not.toHaveBeenCalled();expect(router.currentRoute.value.path).toBe('/board');wrapper.unmount()
 })
 it('reviews legacy quick-capture files instead of silently saving them',async()=>{
  setPendingCapture('music',[new File(['audio'],'sample.mp3',{type:'audio/mpeg'})])
  const router=await routerAt('/add?kind=music&quick=1'),wrapper=mount(MobileAddView,{global:{plugins:[router]}});await flushPromises();expect(wrapper.text()).toContain('sample.mp3');expect(mocks.create).not.toHaveBeenCalled();wrapper.unmount()
 })
 it('uses the same supported formats in native picker, input and validation',()=>{
  for(const [kind,name,type] of [['music','song.m4a','audio/mp4'],['music','song.flac','audio/flac'],['movie','movie.mov','video/quicktime'],['movie','movie.webm','video/webm']] as const){expect(acceptsMedia(kind,{name,type})).toBe(true);expect(mediaAccept(kind)).toContain('.'+name.split('.').pop());expect(JSON.stringify(mediaPickerOptions(kind))).toContain('.'+name.split('.').pop())}
  expect(acceptsMedia('music',{name:'document.pdf',type:'application/pdf'})).toBe(false)
 })
})
