import { describe, it, expect, vi } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { importSamplePackArchive, SAMPLE_PACK_ARCHIVE, SAMPLE_PACK_ID, SAMPLE_PACK_RELEASE_TAG } from '../src/services/samplePackArchive'

// Portable fixture: production sample sources are private operator files.
const archive = vi.hoisted(() => ({ manifest: '', close: vi.fn() }))
vi.mock('@zip.js/zip.js', () => ({
  BlobReader: class {}, TextWriter: class {}, BlobWriter: class {}, configure: vi.fn(),
  ZipReader: class {
    async getEntries() { return [{ filename: 'sample-pack.json', uncompressedSize: archive.manifest.length, compressedSize: archive.manifest.length, getData: async () => archive.manifest }] }
    close = archive.close
  }
}))

describe('sample archive text-note compatibility', () => {
  it('imports a text-only introduction without requiring private sample media', async () => {
    archive.manifest = JSON.stringify({
      schemaVersion: 3, packageType: 'mvsticky-sample-pack', samplePackId: SAMPLE_PACK_ID,
      version: '1.0.0', releaseTag: SAMPLE_PACK_RELEASE_TAG, archiveFileName: SAMPLE_PACK_ARCHIVE,
      title: 'Test pack', notes: [{ sampleItemId: 'sample-introduction', title: 'Introduction', text: 'Sample text', media: [] }]
    })
    const create = vi.fn(async () => ({ localNoteId: 'local-introduction' }))
    const remove = vi.fn()
    const result = await importSamplePackArchive(new File(['test archive'], SAMPLE_PACK_ARCHIVE), vi.fn(), create, remove)
    expect(create).toHaveBeenCalledWith('text', 'Introduction', 'Sample text', [], expect.objectContaining({ sampleItemId: 'sample-introduction', importedFromArchive: true }))
    expect(result.created).toEqual(['local-introduction'])
    expect(remove).not.toHaveBeenCalled()
    expect(archive.close).toHaveBeenCalledOnce()
    expect(readFileSync(resolve(process.cwd(), 'src/views/BoardView.vue'), 'utf8')).toContain('importDownloadedSamplePack')
  })
})
