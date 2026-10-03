import { describe,it,expect } from 'vitest'
import { parseManifest,parseNote } from '../src/models/cloud'
const note={SchemaVersion:1,NoteId:'a',Title:'T',Text:'line1\nline2',Color:'#ffee88',Blocks:[],Media:[],MissingMedia:[]}
describe('Cloud JSON compatibility',()=>{
it('parses PascalCase manifest',()=>expect(parseManifest({SchemaVersion:1,UpdatedAtUtc:'x',Notes:[{NoteId:'a',NotePath:'notes/a.json',UpdatedAtUtc:'x'}]}).Notes[0].NotePath).toBe('notes/a.json'))
it('parses empty manifest',()=>expect(parseManifest({SchemaVersion:1,UpdatedAtUtc:'x',Notes:[]}).Notes).toHaveLength(0))
it('rejects broken manifest',()=>expect(()=>parseManifest({SchemaVersion:1})).toThrow('MANIFEST_INVALID'))
it('parses schema 2 manifest',()=>expect(parseManifest({SchemaVersion:2,UpdatedAtUtc:'x',Notes:[]}).SchemaVersion).toBe(2))
it('parses note',()=>expect(parseNote(note).Title).toBe('T'))
it('parses schema 2 preview',()=>expect(parseNote({...note,SchemaVersion:2,Preview:{SmallPath:'previews/a/preview-small.png',LargePath:'',Width:300,Height:200,GeneratedAtUtc:'x'}}).Preview?.SmallPath).toContain('preview-small'))
it('keeps newlines',()=>expect(parseNote(note).Text).toBe('line1\nline2'))
it('supports empty title',()=>expect(parseNote({...note,Title:''}).Title).toBe(''))
it('supports empty body',()=>expect(parseNote({...note,Text:''}).Text).toBe(''))
it('defaults optional arrays',()=>expect(parseNote({SchemaVersion:1,NoteId:'a'}).Media).toEqual([]))
it('rejects broken note',()=>expect(()=>parseNote({SchemaVersion:1})).toThrow('NOTE_JSON_INVALID'))
it('rejects unsupported note schema',()=>expect(()=>parseNote({...note,SchemaVersion:9})).toThrow('SCHEMA_UNSUPPORTED'))
})
