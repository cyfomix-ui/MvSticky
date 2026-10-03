import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.5.49 Windows sticky title and frame resize',()=>{
 it('adds version and created time to the Windows sticky window title and visible timestamp',()=>{const sticky=read('../app/Windows/StickyNoteWindow.cs');expect(sticky).toContain('private string BuildWindowTitle()');expect(sticky).toContain('MvSticky{versionText}');expect(sticky).toContain('UiText.T("作成", "Created")');expect(sticky).toContain('_timestampLabel.Text = stamp');expect(sticky).toContain('_timestampLabel.FontWeight = _note.IsEditMode')})
 it('allows resizing from the sticky frame instead of only the corner grip',()=>{const sticky=read('../app/Windows/StickyNoteWindow.cs');expect(sticky).toContain('WmNcHitTest');expect(sticky).toContain('HitTestResizeFrame');expect(sticky).toContain('HtLeft');expect(sticky).toContain('HtBottomRight');expect(sticky).toContain('IsFrameResizeEnabled()')})
 it('keeps package and project versions aligned',()=>{const pkg=JSON.parse(read('package.json'));const csproj=read('../MvSticky.csproj');expect(csproj).toContain(`<Version>${pkg.version}</Version>`);expect(csproj).toContain(`<InformationalVersion>${pkg.version}</InformationalVersion>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)})
})
