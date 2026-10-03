import { cancelAllTransfers } from './transferProgress'
export type SwitchStage='idle'|'authenticating'|'clearing'|'loading-cache'|'loading-drive'|'complete'|'failed'
let generation=0
export function accountSwitchGeneration(){return generation}
export function cancelAccountActivity(reason='Googleアカウントを切り替えています'){generation++;cancelAllTransfers(reason);window.dispatchEvent(new CustomEvent('mvsticky-account-activity-cancel',{detail:{reason,generation}}))}
export function announceSwitchStage(stage:SwitchStage,message:string){window.dispatchEvent(new CustomEvent('mvsticky-account-switch-stage',{detail:{stage,message}}))}
