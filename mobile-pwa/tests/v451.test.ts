import{describe,expect,it}from'vitest';import{readFileSync}from'node:fs';import{resolve}from'node:path';
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8');
describe('v0.4.56 iOS pseudo fullscreen fallback',()=>{
 it('uses pseudo fullscreen on iOS and hides the detail chrome',()=>{const viewer=read('src/components/MediaGestureViewer.vue'),detail=read('src/views/NoteDetailView.vue');expect(viewer).toContain('function isiOS()');expect(viewer).toContain('pseudoFullscreen.value=true');expect(viewer).toContain("emit('fullscreenChange',active)");expect(detail).toContain('v-if="!fullscreen"');expect(detail).toContain('@fullscreen-change="fullscreen=$event"')});
 it('keeps both control timers at five seconds',()=>{const viewer=read('src/components/MediaGestureViewer.vue');expect((viewer.match(/5000/g)||[]).length).toBeGreaterThanOrEqual(2)});
 it('pins pseudo fullscreen to the viewport and provides an escape control',()=>{const viewer=read('src/components/MediaGestureViewer.vue'),css=read('src/style.css');expect(viewer).toContain('fullscreen-exit-button');expect(viewer).toContain("t('通常表示へ戻る','Return to normal view')");expect(css).toContain('100dvh');expect(css).toContain('pseudo-fullscreen')});
});
