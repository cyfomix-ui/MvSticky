import { describe,it,expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import pkg from '../package.json'
const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')
describe('v0.4.97 note palette drive manager placement',()=>{
 it('places Drive Manager immediately before the account control in the title actions',()=>{const source=read('../app/Windows/NotePaletteWindow.cs');const drive=source.indexOf('actionsHost.Children.Add(CreateDriveManagerButton())');const account=source.indexOf('Grid.SetColumn(_accountButton, 2)');expect(drive).toBeGreaterThan(-1);expect(account).toBeGreaterThan(drive);expect(source).toContain('Orientation = Orientation.Horizontal');expect(source).toContain('ConfigureAccountButton()')})
 it('keeps versions aligned',()=>{expect(read('../MvSticky.csproj')).toContain(`<Version>${pkg.version}</Version>`);expect(read('src/views/BoardView.vue')).toContain(`ApplicationVersion:'${pkg.version}'`)})
})
