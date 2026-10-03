export interface NavigatorPlatformInfo {
  userAgent: string
  platform: string
  maxTouchPoints: number
}

export function isIOSDevice(info: NavigatorPlatformInfo = navigator): boolean {
  return /iPad|iPhone|iPod/.test(info.userAgent) ||
    (info.platform === 'MacIntel' && info.maxTouchPoints > 1)
}

export function isAndroidDevice(info: Pick<NavigatorPlatformInfo, 'userAgent'> = navigator): boolean {
  return /Android/i.test(info.userAgent)
}

export function isStandaloneDisplay(): boolean {
  const displayMode = typeof window !== 'undefined' && typeof window.matchMedia === 'function' && window.matchMedia('(display-mode: standalone)').matches
  const iosStandalone = typeof navigator !== 'undefined' && Boolean((navigator as Navigator & { standalone?: boolean }).standalone)
  return displayMode || iosStandalone
}

export function normalizeLegacyPwaSourceUrl(locationLike: Location = window.location, historyLike: History = window.history): boolean {
  const url = new URL(locationLike.href)
  if (!url.searchParams.has('source') || url.searchParams.get('source') !== 'pwa') return false
  url.searchParams.delete('source')
  const query = url.searchParams.toString()
  historyLike.replaceState(historyLike.state, '', `${url.pathname}${query ? `?${query}` : ''}${url.hash}`)
  return true
}
