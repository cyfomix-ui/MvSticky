import{describe,it,expect}from'vitest'
import{readFileSync}from'node:fs'
import{resolve}from'node:path'
const projectRoot=resolve(process.cwd(),'..')
const read=(p:string)=>readFileSync(resolve(projectRoot,p),'utf8')
describe('v0.4.59 drive manager dark interaction UI',()=>{
 it('keeps expand local and avoids themed button focus white',()=>{const s=read('app/Windows/CloudDriveManagerWindow.cs');expect(s).toContain('typeof(TextBlock)');expect(s).toContain('r.IsExpanded = !r.IsExpanded');expect(s).toContain('RebuildVisible()')})
 it('adds status inset and dark menu template',()=>{const s=read('app/Windows/CloudDriveManagerWindow.cs');expect(s).toContain('new Thickness(4, 3, 4, 3)');expect(s).toContain('CreateDarkMenuItemStyle');expect(s).toContain('ContentPresenter.ContentSourceProperty')})
 it('overrides combo system selection brushes',()=>{const s=read('app/Windows/CloudDriveManagerWindow.cs');expect(s).toContain('SystemColors.HighlightBrushKey');expect(s).toContain('SystemColors.InactiveSelectionHighlightBrushKey')})
})
