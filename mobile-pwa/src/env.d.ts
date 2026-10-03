/// <reference types="vite/client" />
/// <reference types="vite-plugin-pwa/vue" />

interface ImportMetaEnv {
  readonly VITE_GOOGLE_WEB_CLIENT_ID?: string
}
interface ImportMeta { readonly env: ImportMetaEnv }
declare const __MVSTICKY_BUILD_ID__: string
declare const __MVSTICKY_BUILT_AT__: string
