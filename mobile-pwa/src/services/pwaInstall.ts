export type PwaInstallKind='installed'|'prompt'|'ios-instructions'|'browser-instructions'

interface BeforeInstallPromptEvent extends Event{
  prompt:()=>Promise<void>
  userChoice:Promise<{outcome:'accepted'|'dismissed';platform:string}>
}

let deferredPrompt:BeforeInstallPromptEvent|null=null
let initialized=false
const listeners=new Set<()=>void>()

function notify(){for(const listener of listeners)listener()}
export function isStandalone(){return window.matchMedia?.('(display-mode: standalone)').matches||(navigator as Navigator&{standalone?:boolean}).standalone===true}
export function isIos(){return /iphone|ipad|ipod/i.test(navigator.userAgent)}
export function getPwaInstallKind():PwaInstallKind{if(isStandalone())return'installed';if(deferredPrompt)return'prompt';return isIos()?'ios-instructions':'browser-instructions'}
export function initializePwaInstall(){
  if(initialized)return
  initialized=true
  window.addEventListener('beforeinstallprompt',event=>{event.preventDefault();deferredPrompt=event as BeforeInstallPromptEvent;notify()})
  window.addEventListener('appinstalled',()=>{deferredPrompt=null;notify()})
}
export function subscribePwaInstall(listener:()=>void){listeners.add(listener);return()=>listeners.delete(listener)}
export async function requestPwaInstall(){
  if(isStandalone())return'installed' as const
  if(!deferredPrompt)return'instructions' as const
  const prompt=deferredPrompt
  deferredPrompt=null
  await prompt.prompt()
  const choice=await prompt.userChoice
  notify()
  return choice.outcome
}
