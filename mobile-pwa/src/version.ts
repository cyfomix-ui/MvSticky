import packageInfo from '../package.json'

export const APP_VERSION = packageInfo.version
export const BUILD_ID = __MVSTICKY_BUILD_ID__
export const BUILT_AT = __MVSTICKY_BUILT_AT__
export const APP_DISPLAY_NAME = `MvSticky Mobile PWA v${APP_VERSION}`
export const SHELL_CACHE_NAME = `mvsticky-shell-v${APP_VERSION}`
