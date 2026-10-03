import { expectReleaseVersionsAligned } from './releaseVersionContract'
﻿import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')

describe('v0.7.30 PC mobile device tabs and rounded buttons',()=>{
  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
  it('adds device metadata to cloud and sticky note models',()=>{
    expect(read('../app/Cloud/CloudTransferModels.cs')).toContain('SourceDeviceName')
    expect(read('../app/Cloud/CloudTransferModels.cs')).toContain('TargetDeviceName')
    expect(read('../app/Models/StickyNote.cs')).toContain('TargetDeviceName')
  })
  it('adds device tabs and cloud-note drag data to the new mobile notes window',()=>{
    const text=read('../app/Windows/NewMobileNotesWindow.cs')
    expect(text).toContain('TabControl _tabs')
    expect(text).toContain('CreateDeviceTab(')
    expect(text).toContain('data.SetData(typeof(CloudNoteDocument), note)')
    expect(text).toContain('MvSticky.LocalNoteId')
  })
  it('rounds the drive manager buttons and enlarges the map title',()=>{
    expect(read('../app/Windows/CloudDriveManagerWindow.cs')).toContain('CreateRoundedButtonTemplate')
    const palette=read('../app/Windows/NotePaletteWindow.cs')
    expect(palette).toContain('FontSize = 21.5')
    expect(palette).toContain('new FontFamily("Segoe UI Rounded")')
  })
})
