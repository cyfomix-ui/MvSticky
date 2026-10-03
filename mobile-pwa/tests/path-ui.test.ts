import {describe,it,expect} from 'vitest'
import {parseMediaRelativePath,safeExternalUrl,escapeDriveQuery} from '../src/services/path'
import {safeColor,noteBackground,readableTextColor,excerpt} from '../src/services/ui'
describe('safe paths and UI',()=>{
it('parses media path',()=>expect(parseMediaRelativePath('media/id/file.png')).toEqual({noteId:'id',fileName:'file.png'}))
it('rejects traversal',()=>expect(()=>parseMediaRelativePath('media/../file')).toThrow())
it('rejects encoded traversal',()=>expect(()=>parseMediaRelativePath('media/%2e%2e/file')).toThrow())
it('rejects absolute path',()=>expect(()=>parseMediaRelativePath('/media/id/file')).toThrow())
it('rejects backslash',()=>expect(()=>parseMediaRelativePath('media\\id\\file')).toThrow())
it('accepts https URL',()=>expect(safeExternalUrl('https://example.com')).toContain('https://'))
it('rejects javascript URL',()=>expect(safeExternalUrl('javascript:alert(1)')).toBeNull())
it('escapes Drive query',()=>expect(escapeDriveQuery("a'b")).toBe("a\\'b"))
it('accepts valid color',()=>expect(safeColor('#abcdef')).toBe('#abcdef'))
it('falls back invalid color',()=>expect(safeColor('red')).toBe('#f3e88f'))
it('creates alpha background',()=>expect(noteBackground('#112233',1)).toBe('#112233ff'))
it('picks readable text',()=>expect(readableTextColor('#ffffff')).toBe('#17201d'))
it('truncates excerpt',()=>expect(excerpt('abcdef',3)).toBe('abc…'))
})
