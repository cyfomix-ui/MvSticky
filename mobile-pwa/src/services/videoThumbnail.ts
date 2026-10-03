const waitForEvent=(target:EventTarget,eventName:string,timeoutMs:number)=>new Promise<void>((resolve,reject)=>{
  let timer=0
  const cleanup=()=>{target.removeEventListener(eventName,onEvent);target.removeEventListener('error',onError);window.clearTimeout(timer)}
  const onEvent=()=>{cleanup();resolve()}
  const onError=()=>{cleanup();reject(new Error('動画を読み込めませんでした。'))}
  target.addEventListener(eventName,onEvent,{once:true})
  target.addEventListener('error',onError,{once:true})
  timer=window.setTimeout(()=>{cleanup();reject(new Error('動画サムネイルの生成がタイムアウトしました。'))},timeoutMs)
})

export async function createVideoThumbnail(source:Blob,timeoutMs=6000):Promise<Blob|undefined>{
  if(!source.size||typeof document==='undefined')return undefined
  const url=URL.createObjectURL(source)
  const video=document.createElement('video')
  video.muted=true
  video.playsInline=true
  video.preload='auto'
  video.src=url
  video.style.position='fixed'
  video.style.left='-10000px'
  video.style.top='-10000px'
  video.style.width='1px'
  video.style.height='1px'
  video.style.opacity='0'
  document.body.appendChild(video)
  try{
    video.load()
    if(video.readyState<1)await waitForEvent(video,'loadedmetadata',timeoutMs)
    if(video.readyState<2)await waitForEvent(video,'loadeddata',timeoutMs)
    const duration=Number.isFinite(video.duration)?video.duration:0
    const target=duration>0?Math.min(Math.max(duration*.08,.08),.8):.08
    if(video.seekable.length&&Math.abs(video.currentTime-target)>.02){
      video.currentTime=Math.min(target,Math.max(0,duration-.02))
      await waitForEvent(video,'seeked',timeoutMs).catch(()=>{})
    }
    const sourceWidth=video.videoWidth||640,sourceHeight=video.videoHeight||360
    const scale=Math.min(1,960/sourceWidth,720/sourceHeight)
    const canvas=document.createElement('canvas')
    canvas.width=Math.max(1,Math.round(sourceWidth*scale))
    canvas.height=Math.max(1,Math.round(sourceHeight*scale))
    const context=canvas.getContext('2d')
    if(!context)return undefined
    context.drawImage(video,0,0,canvas.width,canvas.height)
    return await new Promise<Blob|undefined>(resolve=>canvas.toBlob(blob=>resolve(blob??undefined),'image/jpeg',.84))
  }catch{
    return undefined
  }finally{
    video.pause()
    video.removeAttribute('src')
    video.load()
    video.remove()
    URL.revokeObjectURL(url)
  }
}
