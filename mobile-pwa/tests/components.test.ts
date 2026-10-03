import { beforeEach,describe,it,expect,vi } from 'vitest'
import { flushPromises,mount } from '@vue/test-utils'
import NoteCard from '../src/components/NoteCard.vue'
import MediaBlock from '../src/components/MediaBlock.vue'
import { createPinia, setActivePinia } from 'pinia'
import { useNotesStore } from '../src/stores/notes'
const note={SchemaVersion:1,NoteId:'abc',Title:'Title',Text:'line1\nline2',Color:'#ffee88',FontFamily:'Arial',FontSize:14,FontColor:'#000000',TitleFontSize:16,TitleFontColor:'#000000',CardFontSize:12,CardFontColor:'#000000',TimestampFontSize:10,TimestampFontColor:'#000000',Opacity:1,Topmost:false,CreatedAt:'2026-01-01T00:00:00Z',UpdatedAt:'2026-01-02T00:00:00Z',TransferredAtUtc:'2026-01-03T00:00:00Z',Width:300,Height:200,Layout:{OriginalWidth:300,OriginalHeight:200,PreferredAspectRatio:1.5},Blocks:[],Media:[],MissingMedia:[],ApplicationVersion:'0.3.38'}
describe('components',()=>{
beforeEach(()=>setActivePinia(createPinia()))
it('renders note card title and body',()=>{const w=mount(NoteCard,{props:{note},global:{stubs:{RouterLink:{template:'<a><slot/></a>'}}}});expect(w.text()).toContain('Title');expect(w.text()).toContain('line1')})
it('renders empty title label',()=>{const w=mount(NoteCard,{props:{note:{...note,Title:''}},global:{stubs:{RouterLink:{template:'<a><slot/></a>'}}}});expect(w.text()).toContain('無題の付箋')})
it('renders media and revokes object URL',async()=>{const notes=useNotesStore();vi.spyOn(notes,'loadStoredMedia').mockResolvedValue(null);const loadMedia=vi.spyOn(notes,'loadMedia').mockResolvedValue({file:{id:'1',name:'a.png'},blob:new Blob(['x'],{type:'image/png'})} as never);const w=mount(MediaBlock,{props:{media:{BlockId:'b',RelativePath:'media/abc/a.png',Category:'Image',SizeBytes:1}}});await flushPromises();await w.get('button.load-media').trigger('click');await new Promise(r=>setTimeout(r,0));expect(loadMedia).toHaveBeenCalled();w.unmount();expect(URL.revokeObjectURL).toHaveBeenCalledWith('blob:test')})
})
