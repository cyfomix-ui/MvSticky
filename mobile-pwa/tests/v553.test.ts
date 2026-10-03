import {describe,it,expect} from 'vitest'
import {buildDriveHealthSummary,isManifestOrphanJson,makeManifestEntry,mediaKindForNote,nextGeneration,referencedManifestSets,validateOrphanCandidate} from '../src/services/driveRecovery'
import type {CloudManifest,CloudNoteDocument,DriveFile} from '../src/models/cloud'

describe('v0.5.53 PWA orphan JSON recovery contracts',()=>{
  const manifest:CloudManifest={SchemaVersion:2,UpdatedAtUtc:'2026-07-31T00:00:00Z',Generation:8,RevisionId:'old',Notes:[{NoteId:'a',NotePath:'notes/a.json',UpdatedAtUtc:'2026-07-30T00:00:00Z',DriveFileId:'fa'}]}
  const file=(id:string,name:string):DriveFile=>({id,name,size:'123',modifiedTime:'2026-07-31T00:00:00Z'})
  const note=(id:string):CloudNoteDocument=>({SchemaVersion:2,NoteId:id,Title:'T',Text:'',Color:'',FontFamily:'',FontSize:14,FontColor:'',TitleFontSize:16,TitleFontColor:'',CardFontSize:13,CardFontColor:'',TimestampFontSize:11,TimestampFontColor:'',Opacity:1,Topmost:false,CreatedAt:'2026-07-30T00:00:00Z',UpdatedAt:'2026-07-31T00:00:00Z',TransferredAtUtc:'',Width:100,Height:100,Layout:{OriginalWidth:100,OriginalHeight:100,PreferredAspectRatio:1},Blocks:[],Media:[],MissingMedia:[],ApplicationVersion:'0.5.53'})
  it('distinguishes manifest health from orphan JSON count',()=>{
    const summary=buildDriveHealthSummary({rootId:'r',manifestFileId:'m',complete:true,manifestEntries:8,uniqueManifestNoteIds:8,notesJsonFiles:27,resolvedNotes:8,missingJson:0,orphanJson:19,generation:1,revisionId:'',manifestUpdatedAtUtc:'',manifestModifiedTime:'',rootModifiedTime:''} as any)
    expect(summary.state).toBe('recovery-required')
    expect(summary.message).toContain('修復必要（19件）')
  })
  it('does not treat DriveFileId or NotePath referenced JSON as orphan',()=>{
    expect(isManifestOrphanJson(file('fa','other-name.json'),manifest)).toBe(false)
    expect(isManifestOrphanJson(file('x','a.json'),manifest)).toBe(false)
    expect(isManifestOrphanJson(file('x','orphan.json'),manifest)).toBe(true)
  })
  it('excludes invalid and duplicate candidates while preserving valid ones',()=>{
    const seen=new Set<string>()
    expect(validateOrphanCandidate(file('x','b.json'),note('b'),manifest,seen).valid).toBe(true)
    seen.add('b')
    expect(validateOrphanCandidate(file('x','b2.json'),note('b'),manifest,seen).valid).toBe(false)
    expect(validateOrphanCandidate(file('x','a2.json'),note('a'),manifest,new Set()).valid).toBe(false)
    expect(validateOrphanCandidate(file('x','empty.json'),note(''),manifest,new Set()).valid).toBe(false)
  })
  it('creates manifest entries from existing Drive JSON without rebuilding from local cache',()=>{
    const n=note('b'),f=file('fb','b.json'),entry=makeManifestEntry(n,f)
    expect(entry.NoteId).toBe('b')
    expect(entry.NotePath).toBe('notes/b.json')
    expect(entry.DriveFileId).toBe('fb')
    expect(nextGeneration(manifest)).toBeGreaterThan(manifest.Generation!)
  })
  it('classifies media kinds and exposes manifest reference sets',()=>{
    const n=note('v');n.Media=[{BlockId:'1',RelativePath:'media/v/movie.mp4',Category:'Video',SizeBytes:20_000_000,MimeType:'video/mp4'}]
    expect(mediaKindForNote(n)).toBe('video')
    const refs=referencedManifestSets(manifest)
    expect(refs.driveFileIds.has('fa')).toBe(true)
    expect(refs.notePathNames.has('a.json')).toBe(true)
  })
})
