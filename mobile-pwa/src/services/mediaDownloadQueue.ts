import { getAllRows, putValue, deleteValue } from './storage'
export type QueueState='waiting'|'running'|'paused'|'failed'|'complete'|'cancelled'
export interface MediaDownloadJob{jobId:string;accountHash:string;noteId:string;relativePath:string;state:QueueState;retryCount:number;createdAt:string;lastErrorCode:string}
export class MediaDownloadQueue{
  private running=0;private paused=false;private cancelled=new Set<string>()
  constructor(private readonly worker:(job:MediaDownloadJob)=>Promise<void>,private readonly concurrency=1){}
  async enqueue(job:Omit<MediaDownloadJob,'state'|'retryCount'|'createdAt'|'lastErrorCode'>){const full:MediaDownloadJob={...job,state:'waiting',retryCount:0,createdAt:new Date().toISOString(),lastErrorCode:''};await putValue('uploads',`account:${full.accountHash}:media:${full.jobId}`,full);void this.pump();return full}
  async restore(){const rows=await getAllRows('uploads');for(const row of rows){const j=row.value as MediaDownloadJob;if(String(row.key).includes(':media:')&&['running','waiting'].includes(j.state)){j.state='waiting';await putValue('uploads',row.key,j)}}void this.pump()}
  pause(){this.paused=true}resume(){this.paused=false;void this.pump()}cancel(jobId:string){this.cancelled.add(jobId)}
  async cancelAll(){this.paused=true;for(const row of await getAllRows('uploads'))if(String(row.key).includes(':media:')){const j=row.value as MediaDownloadJob;j.state='cancelled';await putValue('uploads',row.key,j)}}
  private async pump(){if(this.paused)return;const rows=(await getAllRows('uploads')).filter(x=>String(x.key).includes(':media:')&&(x.value as MediaDownloadJob).state==='waiting');for(const row of rows){if(this.paused||this.running>=this.concurrency)break;const job=row.value as MediaDownloadJob;this.running++;void this.run(row.key,job)}}
  private async run(key:string,job:MediaDownloadJob){try{if(this.cancelled.has(job.jobId)){job.state='cancelled';return}job.state='running';await putValue('uploads',key,job);await this.worker(job);job.state='complete';await putValue('uploads',key,job);await deleteValue('uploads',key)}catch(e){job.retryCount++;job.lastErrorCode=e instanceof Error?e.message:'DOWNLOAD_FAILED';job.state=job.retryCount<3?'waiting':'failed';await putValue('uploads',key,job);if(job.state==='waiting')setTimeout(()=>void this.pump(),Math.min(30000,1000*2**job.retryCount))}finally{this.running--;void this.pump()}}
}
