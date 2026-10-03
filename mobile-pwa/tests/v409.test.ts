import { expectReleaseVersionsAligned } from './releaseVersionContract'
import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.4.09 mobile inbox layout and cache',()=>{
 it('keeps the mobile inbox compact and draggable in the current window layout',()=>{const s=read('../app/Windows/NewMobileNotesWindow.cs');expect(s).toContain('MinWidth');expect(s).toContain('Drag the entire note card onto the desktop or note map.');expect(s).toContain('PlaceOnDesktopAsync');expect(s).toContain('DragDrop.DoDragDrop')})
 it('loads cached mobile notes before refreshing Drive in both windows',()=>{for(const p of ['../app/Windows/NewMobileNotesWindow.cs','../app/Windows/NotePaletteWindow.cs']){const s=read(p);expect(s).toContain('MobileNotesInboxCacheService.Load()');expect(s).toContain('GetRemoteStamp');expect(s).toContain('RemoteUpdatedAtUtc >= remoteStamp')}expect(read('../app/Services/MobileNotesInboxCacheService.cs')).toContain('inbox-cache.json')})
 it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
