import {describe,it,expect} from 'vitest'
import {readFileSync} from 'node:fs'
import {resolve} from 'node:path'

const read=(path:string)=>readFileSync(resolve(process.cwd(),path),'utf8')

describe('v0.6.88 deploy execution-policy compatibility',()=>{
  it('runs Deploy-PWA in a child PowerShell with process-only ExecutionPolicy Bypass',()=>{
    const wrapper=read('../build.ps1')
    expect(wrapper).toContain("'-ExecutionPolicy', 'Bypass'")
    expect(wrapper).toContain("'-File', $deployPwaScript")
    expect(wrapper).toContain("$PSVersionTable.PSEdition -eq 'Core'")
    expect(wrapper).toContain("Join-Path $PSHOME 'pwsh.exe'")
    expect(wrapper).toContain("Join-Path $PSHOME 'powershell.exe'")
    expect(wrapper).not.toContain('& $deployPwaScript @deployParameters')
  })
  it('keeps -Yes forwarding explicit',()=>{
    const wrapper=read('../build.ps1')
    expect(wrapper).toContain("if ($Yes) { $deployArguments += '-Yes' }")
  })
})
