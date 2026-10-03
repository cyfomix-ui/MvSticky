export interface SubtitleCue { start:number; end:number; text:string }

function parseTimestamp(value:string){
  const match=value.trim().match(/(?:(\d{1,2}):)?(\d{1,2}):(\d{1,2})[,.](\d{1,3})/)
  if(!match)return Number.NaN
  const hours=Number(match[1]||0),minutes=Number(match[2]),seconds=Number(match[3]),milliseconds=Number(match[4].padEnd(3,'0').slice(0,3))
  return hours*3600+minutes*60+seconds+milliseconds/1000
}

function cleanLine(value:string){
  return value.replace(/<[^>]*>/g,'').replace(/\{\\[^}]+\}/g,'').replace(/&nbsp;/gi,' ').replace(/\s+/g,' ').trim()
}

export function parseSrt(value:string):SubtitleCue[]{
  const normalized=value.replace(/^\uFEFF/,'').replace(/\r\n?/g,'\n').trim()
  if(!normalized)return[]
  const cues:SubtitleCue[]=[]
  for(const block of normalized.split(/\n{2,}/)){
    const lines=block.split('\n').map(line=>line.trimEnd())
    const timingIndex=lines.findIndex(line=>line.includes('-->'))
    if(timingIndex<0)continue
    const [startText,endText]=lines[timingIndex].split('-->').map(x=>x.trim())
    const start=parseTimestamp(startText),end=parseTimestamp(endText)
    if(!Number.isFinite(start)||!Number.isFinite(end)||end<=start)continue
    const text=lines.slice(timingIndex+1).map(cleanLine).filter(Boolean).join(' ')
    if(text)cues.push({start,end,text})
  }
  return cues.sort((a,b)=>a.start-b.start)
}

export function subtitleAt(cues:readonly SubtitleCue[],time:number){
  if(!Number.isFinite(time)||!cues.length)return''
  let low=0,high=cues.length-1,result=-1
  while(low<=high){
    const mid=(low+high)>>1
    if(cues[mid].start<=time){result=mid;low=mid+1}else high=mid-1
  }
  if(result<0)return''
  const cue=cues[result]
  return time<cue.end?cue.text:''
}
