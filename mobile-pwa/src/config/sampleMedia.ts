export const sampleMedia = {
  enabled: true,
  title: 'MvSticky サンプル動画',
  description: 'MvStickyの動画サンプルを視聴できます',
  youtubeVideoId: '8HwzAQjiwek',
  watchUrl: 'https://www.youtube.com/watch?v=8HwzAQjiwek',
  channelUrl: 'https://www.youtube.com/@cyfomix'
} as const

const youtubeVideoIdPattern = /^[A-Za-z0-9_-]{11}$/

export function isValidYouTubeVideoId(value: string): boolean {
  return youtubeVideoIdPattern.test(value)
}

export function createYouTubeEmbedUrl(videoId: string, autoplay = false): string | null {
  if (!isValidYouTubeVideoId(videoId)) return null
  const autoplayValue = autoplay ? '&autoplay=1' : ''
  return `https://www.youtube-nocookie.com/embed/${videoId}?playsinline=1&rel=0${autoplayValue}`
}

export function createYouTubeThumbnailUrl(videoId: string): string | null {
  if (!isValidYouTubeVideoId(videoId)) return null
  return `https://i.ytimg.com/vi/${videoId}/hqdefault.jpg`
}
