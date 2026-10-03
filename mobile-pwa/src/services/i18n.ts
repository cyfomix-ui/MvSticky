export const useJapanese = /^ja(?:-|$)/i.test(navigator.language || '')
export function t(japanese:string, english:string){ return useJapanese ? japanese : english }
