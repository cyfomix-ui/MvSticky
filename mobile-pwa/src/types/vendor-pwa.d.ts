// Minimal compatibility declarations for optional vite-plugin-pwa helpers.
// Application source remains strictly type-checked; these declarations only bridge
// optional external package types that are not used directly by MvSticky.
declare module '@vite-pwa/assets-generator/api' {
  export type ImageAssetsInstructions = unknown
  export type IconAsset = unknown
  export type FaviconLink = unknown
  export type HtmlLink = unknown
  export type AppleSplashScreenLink = unknown
  export type HtmlLinkPreset = unknown
}

declare module '@vite-pwa/assets-generator/config' {
  export type BuiltInPreset = unknown
  export type Preset = unknown
}

interface ExtendableEvent extends Event {
  waitUntil(promise: Promise<unknown>): void
}
