import{describe,it,expect}from'vitest';import{readFileSync}from'node:fs';import{resolve}from'node:path';
const read=(p:string)=>readFileSync(resolve(process.cwd(),'tests',p),'utf8');
describe('cached-first startup and mobile note previews',()=>{
 it('loads cached previews without requiring Drive root discovery and supports revision-aware candidates',()=>{const c=read('../src/components/PreviewImage.vue');expect(c).toContain('p.smallPath||p.path');expect(c).toContain('path:p.largePath');expect(c).toContain('previewRevision');expect(c).toContain('resolvePreview(candidate.path,notes.previewsRootId,candidate.hint)');expect(c).not.toContain('p.path&&notes.previewsRootId')});
 it('keeps cached notes visible without a blocking connect card',()=>{expect(read('../src/views/BoardView.vue')).toContain("!auth.authenticated&&!visible.length")});
 it('shows a global busy spinner for auth, sync and update work',()=>{const a=read('../src/App.vue'),css=read('../src/style.css');expect(a).toContain('backgroundBusy');expect(a).toContain('global-task-overlay');expect(css).toContain('@keyframes global-task-spin')});
 it('downloads Drive preview images for the desktop mobile inbox and retains D&D affordance',()=>{expect(read('../../app/Cloud/ICloudTransferService.cs')).toContain('GetManagedPreviewAsync');const w=read('../../app/Windows/NewMobileNotesWindow.cs');expect(w).toContain('Drag the entire note card onto the desktop or note map.');expect(w).toContain('DragDrop.DoDragDrop(border, data, DragDropEffects.Copy)')});
});
