import { defineConfig } from 'vitest/config'
import { createLogger } from 'vite'
import vue from '@vitejs/plugin-vue'
import { VitePWA } from 'vite-plugin-pwa'
import packageInfo from './package.json'

const viteLogger=createLogger()
const originalWarn=viteLogger.warn.bind(viteLogger)
viteLogger.warn=(message,options)=>{
  if(String(message).includes('is dynamically imported by')&&String(message).includes('also statically imported'))return
  originalWarn(message,options)
}
const builtAt=new Date().toISOString()
const buildId=(process.env.GITHUB_SHA||process.env.MVSTICKY_BUILD_ID||builtAt.replace(/[-:.TZ]/g,'')).slice(0,16)
const versionJson={version:packageInfo.version,buildId,builtAt,schemaVersion:1}
export default defineConfig({
  logLevel:'error',
  customLogger:viteLogger,
  define:{__MVSTICKY_BUILD_ID__:JSON.stringify(buildId),__MVSTICKY_BUILT_AT__:JSON.stringify(builtAt)},
  plugins:[vue(),{
    name:'mvsticky-version-json',generateBundle(){this.emitFile({type:'asset',fileName:'version.json',source:JSON.stringify(versionJson,null,2)})}
  },VitePWA({
    registerType:'prompt',injectRegister:'auto',includeAssets:['favicon.ico','apple-touch-icon.png','icons/*.png'],
    manifest:{id:'/',name:'MvSticky Mobile',short_name:'MvSticky',description:'Windows版MvStickyからGoogle Driveへ転送した付箋を表示します。',theme_color:'#54c98c',background_color:'#101615',display:'standalone',orientation:'portrait-primary',start_url:'/',scope:'/',share_target:{action:'/share-target',method:'POST',enctype:'multipart/form-data',params:{title:'title',text:'text',url:'url',files:[{name:'files',accept:['image/*','image/png','image/jpeg','image/webp','.png','.jpg','.jpeg','.webp']}] }},icons:[{src:'/icons/pwa-192x192.png',sizes:'192x192',type:'image/png'},{src:'/icons/pwa-512x512.png',sizes:'512x512',type:'image/png'},{src:'/icons/pwa-512x512-maskable.png',sizes:'512x512',type:'image/png',purpose:'maskable'}]},
    workbox:{globPatterns:['**/*.{js,css,html,ico,png,svg,webmanifest,json}'],importScripts:['/share-target-sw.js'],navigateFallback:'/index.html',navigateFallbackAllowlist:[/^\/$/,/^\/share-target$/],cleanupOutdatedCaches:true,skipWaiting:false,clientsClaim:true,runtimeCaching:[{urlPattern:({url})=>url.pathname==='/version.json'||url.pathname==='/index.html',handler:'NetworkFirst',options:{cacheName:`mvsticky-shell-meta-v${packageInfo.version}`,networkTimeoutSeconds:3,expiration:{maxEntries:4,maxAgeSeconds:3600}}}]},devOptions:{enabled:false}
  })],
  build:{sourcemap:false,target:'es2022',chunkSizeWarningLimit:650,rollupOptions:{output:{manualChunks(id){if(id.includes('@zip.js/zip.js'))return 'sample-pack-zip';if(id.includes('node_modules/vue')||id.includes('node_modules/pinia')||id.includes('node_modules/vue-router'))return 'vue-vendor'}},onwarn(warning,warn){if(String(warning.message).includes('is dynamically imported by')&&String(warning.message).includes('also statically imported'))return;warn(warning)}}},test:{environment:'jsdom',globals:true,setupFiles:['./tests/setup.ts'],css:true}
})
