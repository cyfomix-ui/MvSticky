export function safeColor(value: string, fallback = '#f3e88f'): string {
  if(/^#[0-9a-f]{6}$/i.test(value)) return value
  if(/^#[0-9a-f]{8}$/i.test(value)){
    const hex=value.slice(1)
    return `#${hex.slice(2)}`
  }
  return fallback
}
export function noteBackground(color: string, opacity: number): string { const c=safeColor(color); const a=Math.min(1,Math.max(.35,Number.isFinite(opacity)?opacity:1)); return `${c}${Math.round(a*255).toString(16).padStart(2,'0')}` }
export function readableTextColor(color: string): string { const c=safeColor(color).slice(1); const [r,g,b]=[0,2,4].map(i=>parseInt(c.slice(i,i+2),16)); return (r*299+g*587+b*114)/1000 > 145 ? '#17201d' : '#f7fffb' }
export function formatDate(value: string): string { const d=new Date(value); return Number.isNaN(d.getTime()) ? '-' : new Intl.DateTimeFormat('ja-JP',{dateStyle:'medium',timeStyle:'short'}).format(d) }
export function excerpt(value: string, max=120): string { const t=(value??'').trim(); return t.length>max ? `${t.slice(0,max)}…` : t }
