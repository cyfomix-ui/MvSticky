import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'

const windowSource = readFileSync('../app/Windows/CloudDriveManagerWindow.cs', 'utf8')
const transferModels = readFileSync('../app/Cloud/CloudTransferModels.cs', 'utf8')
const driveService = readFileSync('../app/Cloud/GoogleDriveCloudService.cs', 'utf8')
const settings = readFileSync('../app/Models/AppSettings.cs', 'utf8')

describe('v0.4.50 Drive manager transfer visibility', () => {
  it('uses visible selected and highlighted combo box colors', () => {
    expect(windowSource).toContain('ComboBoxItem.IsSelectedProperty')
    expect(windowSource).toContain('ComboBoxItem.IsHighlightedProperty')
    expect(windowSource).toContain('Color.FromRgb(54, 91, 126)')
    expect(windowSource).toContain('Color.FromRgb(82, 96, 116)')
  })

  it('reports transferred bytes and total bytes for speed display', () => {
    expect(transferModels).toContain('TransferredBytes')
    expect(transferModels).toContain('TotalBytes')
    expect(driveService).toContain('TransferredBytes = Math.Min(transferredBytes, totalBytes)')
    expect(windowSource).toContain('HumanSpeed')
    expect(windowSource).toContain('転送:')
  })

  it('offers explicit force transfer without importing Drive-only notes', () => {
    expect(windowSource).toContain('選択を強制転送')
    expect(windowSource).toContain('ForceTransferAsync')
    expect(windowSource).toContain('Driveのみの付箋はPCへ自動取り込みせず')
    expect(windowSource).not.toContain('ImportMobileNoteAtAsync(parent.NoteId')
  })

  it('never persists NaN geometry defaults', () => {
    expect(settings).toContain('CloudDriveManagerWindowLeft { get; set; } = -1')
    expect(settings).toContain('CloudDriveManagerWindowTop { get; set; } = -1')
    expect(settings).not.toContain('CloudDriveManagerWindowLeft { get; set; } = double.NaN')
  })
})
