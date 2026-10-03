import { describe, it, expect } from 'vitest'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
const read=(p:string)=>readFileSync(resolve(process.cwd(),p),'utf8')
describe('v0.6.31 splash version contract',()=>{
  it('shows the executing version at the lower-right of the splash image',()=>{
    const s=read('../app/Windows/SplashWindow.cs')
    expect(s).toContain('AssemblyInformationalVersionAttribute')
    expect(s).toContain('HorizontalAlignment = WpfHorizontalAlignment.Right')
    expect(s).toContain('VerticalAlignment = WpfVerticalAlignment.Bottom')
    expect(s).toContain('Text = $"v{version}"')
  })
})
