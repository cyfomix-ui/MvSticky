import { expectReleaseVersionsAligned } from './releaseVersionContract'
import { describe, expect, it } from 'vitest'
import fs from 'node:fs'
import path from 'node:path'

const root = path.resolve(__dirname, '../..')
const app = fs.readFileSync(path.join(root, 'app/AppController.cs'), 'utf8')
const picker = fs.readFileSync(path.join(root, 'app/Windows/WindowPickerForm.cs'), 'utf8')
const browserUrl = fs.readFileSync(path.join(root, 'app/Services/BrowserWindowUrlResolver.cs'), 'utf8')
const csproj = fs.readFileSync(path.join(root, 'MvSticky.csproj'), 'utf8')
const pkg = JSON.parse(fs.readFileSync(path.join(root, 'mobile-pwa/package.json'), 'utf8'))

describe('v0.7.54 selected-window capture note', () => {
  it('renames region selection and adds selected-window capture to desktop actions', () => {
    expect(app).toContain('UiText.T("付箋を矩形で選択", "Select notes by region")')
    expect(app).toContain('UiText.T("ウィンド指定で新規付箋", "New note from selected window")')
    expect(app).toContain('CreateSelectedWindowCaptureNote(screenX, screenY)')
  })

  it('selects a hovered top-level window with an orange target frame', () => {
    expect(picker).toContain('FindTopLevelWindowAt')
    expect(picker).toContain('Color.FromArgb(255, 255, 145, 32)')
    expect(picker).toContain('SelectedHwnd = _targetHwnd')
    expect(picker).toContain('Keys.Escape')
  })

  it('attaches only a resolved browser address-bar URL to the image block', () => {
    expect(app).toContain('BrowserWindowUrlResolver.TryGetCurrentUrl')
    expect(app).toContain('block.LinkUrl = linkUrl')
    expect(browserUrl).toContain('AutomationElement.FromHandle(hwnd)')
    expect(browserUrl).toContain('bestScore >= 20')
    expect(browserUrl).toContain('candidate = "https://" + candidate')
    expect(browserUrl).toContain('LooksLikeHostName')
    expect(browserUrl).toContain('Uri.UriSchemeHttps')
  })

  it('keeps current release versions aligned', () => { expectReleaseVersionsAligned() })
})
