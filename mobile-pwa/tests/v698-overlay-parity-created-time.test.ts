import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
import pkg from'../package.json'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
const root=(p:string)=>readFileSync(resolve(process.cwd(),'..',p),'utf8')
describe('v0.6.98 overlay parity and created timestamp',()=>{
 it('scales cloud overlays from source note coordinates and exposes cloud shape editing',()=>{const c=read('src/components/OverlayLayer.vue'),d=read('src/views/NoteDetailView.vue');expect(c).toContain('sourceWidth');expect(c).toContain('sourceHeight');expect(d).toContain('overlaySourceWidth');expect(d).toContain('queueLocalOverlayDraft');expect(d).toContain('syncOverlayDraft');expect(d).toContain("t('図形編集','Edit shapes')")})
 it('allows existing cloud notes without overlays to enter editor and add shapes',()=>{const d=read('src/views/NoteDetailView.vue');expect(d).toContain('overlayItems.length||overlayEditing');expect(d).toContain('newOverlay(pendingShape.value');expect(d).toContain("newOverlay('Text'")})
 it('uses readable labeled detail actions and does not synthesize untitled heading',()=>{const d=read('src/views/NoteDetailView.vue');expect(d).toContain('detail-action-pill');expect(d).toContain("note.Title?.trim()");expect(d).not.toContain("note.Title||t('無題の付箋'")})
 it('shows PC titlebar timestamp from CreatedAt and keeps large timestamp on fill-media notes',()=>{const w=root('app/Windows/StickyNoteWindow.cs');expect(w).toContain('_note.CreatedAt.ToString("yyyy/MM/dd HH:mm"');expect(w).toContain('UiText.T("作成", "Created")');expect(w).not.toContain('if (fillMediaMode || _displayCycleMode == StickyDisplayCycleMode.Thumbnail)')})
 it('keeps active versions aligned',()=>{expect(root('MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)})
})
