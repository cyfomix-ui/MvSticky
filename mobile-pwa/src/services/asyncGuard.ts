export class TimeoutError extends Error { constructor(public readonly operation:string){super(`${operation} timed out`);this.name='TimeoutError'} }
export async function withTimeout<T>(promise:Promise<T>,milliseconds:number,operation:string,signal?:AbortSignal):Promise<T>{
  let timer=0
  const timeout=new Promise<never>((_,reject)=>{timer=window.setTimeout(()=>reject(new TimeoutError(operation)),milliseconds)})
  const aborted=signal?new Promise<never>((_,reject)=>{if(signal.aborted)reject(new DOMException('Aborted','AbortError'));else signal.addEventListener('abort',()=>reject(new DOMException('Aborted','AbortError')),{once:true})}):null
  try{return await Promise.race(aborted?[promise,timeout,aborted]:[promise,timeout])}finally{clearTimeout(timer)}
}
export function safeMessage(e:unknown){return e instanceof Error?e.message:String(e)}
