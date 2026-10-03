import { expectReleaseVersionsAligned } from './releaseVersionContract'
﻿import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.7.30 PC mobile cursor and map multi-select menu',()=>{
 it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
 it('does not globally force the wait cursor in the mobile notes window',()=>{const s=read('../app/Windows/NewMobileNotesWindow.cs');expect(s).not.toContain('Mouse.OverrideCursor = Cursors.Wait');expect(s).toContain('Cursor = Cursors.Wait');expect(s).toContain('Cursor = Cursors.Arrow')})
 it('suppresses preview for ctrl selection and exposes selected alignment commands',()=>{const s=read('../app/Windows/NotePaletteWindow.cs');expect(s).toContain('_ctrlSelectionClickActive');expect(s).toContain('ShowSelectedNotesContextMenu');for(const x of ['AlignTop','AlignLeft','AlignRight','AlignBottom','MatchWidth','MatchHeight','Distribute'])expect(s).toContain(x)})
})
