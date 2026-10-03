import {beforeEach,describe,expect,it,vi} from 'vitest'
import {createPinia,setActivePinia} from 'pinia'
const mock=vi.hoisted(()=>({loadAll:vi.fn(),getQuota:vi.fn(),getDiagnosticSnapshot:vi.fn(),resetAccountContext:vi.fn(),loadCachedBoard:vi.fn(),cacheBoard:vi.fn(),purge:vi.fn()}))
vi.mock('../src/services/drive',()=>({DriveReader:class{loadAll=mock.loadAll;getQuota=mock.getQuota;getDiagnosticSnapshot=mock.getDiagnosticSnapshot;resetAccountContext=mock.resetAccountContext}}))
vi.mock('../src/stores/auth',()=>({useAuthStore:()=>({saved:{accountHash:'account-a',sub:'account-a'},account:null,accessToken:'token'})}))
vi.mock('../src/services/storage',()=>({loadCachedBoard:mock.loadCachedBoard,cacheBoard:mock.cacheBoard}))
vi.mock('../src/services/connectionTracker',()=>({connectionTracker:{heartbeat:vi.fn(async()=>{})}}))
vi.mock('../src/services/cloudTrash',()=>({CloudTrashService:class{purgeExpired=mock.purge}}))
import {useNotesStore} from '../src/stores/notes'
import {parseNote} from '../src/models/cloud'
const note=parseNote({SchemaVersion:2,NoteId:'one',UpdatedAt:'2026-09-05T00:00:00Z'})
const manifest={SchemaVersion:2,UpdatedAtUtc:note.UpdatedAt,Notes:[{NoteId:'one',UpdatedAtUtc:note.UpdatedAt}]}
const cached={manifest,notes:[note],meta:{driveRootId:'root',syncState:'clean',manifestModifiedTime:note.UpdatedAt}}
const result=()=>({manifest,notes:[note],roots:{rootId:'root',mediaId:'media',previewsId:'previews'},manifestFile:{id:'manifest',modifiedTime:note.UpdatedAt},unchanged:true,duplicateRootCount:0,safeSupersetRecovery:false})
beforeEach(()=>{vi.resetAllMocks();setActivePinia(createPinia());mock.loadCachedBoard.mockResolvedValue(cached);mock.getDiagnosticSnapshot.mockResolvedValue({});mock.getQuota.mockResolvedValue({usage:0,limit:0});mock.purge.mockResolvedValue(0)})
describe('single refresh per account',()=>{
 it('coalesces repeated refresh clicks and skips rewriting unchanged board data',async()=>{
  let complete:(value:ReturnType<typeof result>)=>void=()=>{}
  mock.loadAll.mockImplementation(()=>new Promise(resolve=>{complete=resolve}))
  const store=useNotesStore(),first=store.refresh(),second=store.refresh()
  await vi.waitFor(()=>expect(mock.loadAll).toHaveBeenCalledTimes(1));complete(result());await Promise.all([first,second])
  expect(store.notes.map(n=>n.NoteId)).toEqual(['one']);expect(mock.cacheBoard).not.toHaveBeenCalled();expect(store.loading).toBe(false)
 })
 it('does not hold the board open while quota or housekeeping is pending',async()=>{
  mock.loadAll.mockResolvedValue(result());mock.getQuota.mockImplementation(()=>new Promise(()=>{}));mock.purge.mockImplementation(()=>new Promise(()=>{}))
  const store=useNotesStore();await store.refresh();expect(store.loading).toBe(false);expect(store.notes).toHaveLength(1)
 })
 it('ignores an old account result after switching accounts',async()=>{
  let complete:(value:ReturnType<typeof result>)=>void=()=>{}
  mock.loadAll.mockImplementation(()=>new Promise(resolve=>{complete=resolve}))
  const store=useNotesStore(),pending=store.refresh();await vi.waitFor(()=>expect(mock.loadAll).toHaveBeenCalledTimes(1));store.resetForAccountSwitch();complete(result());await pending
  expect(store.notes).toEqual([]);expect(store.mediaRootId).toBe('');expect(store.loading).toBe(false);expect(mock.cacheBoard).not.toHaveBeenCalled()
 })
})
