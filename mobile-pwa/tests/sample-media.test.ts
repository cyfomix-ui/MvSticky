import { afterEach, describe, expect, it, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import SampleMediaLauncher from '../src/components/SampleMediaLauncher.vue'
import { createYouTubeEmbedUrl, createYouTubeThumbnailUrl, sampleMedia } from '../src/config/sampleMedia'

describe('fixed YouTube sample media', () => {
  afterEach(() => {
    Object.defineProperty(navigator, 'onLine', { configurable: true, value: true })
    delete (window as typeof window & { YT?: unknown }).YT
    vi.restoreAllMocks()
  })
  it('creates only approved youtube-nocookie URLs from a valid ID', () => {
    expect(createYouTubeEmbedUrl('8HwzAQjiwek')).toBe('https://www.youtube-nocookie.com/embed/8HwzAQjiwek?playsinline=1&rel=0')
    expect(createYouTubeEmbedUrl('8HwzAQjiwek', true)).toBe('https://www.youtube-nocookie.com/embed/8HwzAQjiwek?playsinline=1&rel=0&autoplay=1')
    expect(createYouTubeThumbnailUrl('8HwzAQjiwek')).toBe('https://i.ytimg.com/vi/8HwzAQjiwek/hqdefault.jpg')
    expect(createYouTubeEmbedUrl('javascript:alert(1)')).toBeNull()
  })
  it('does not create a player before Operator is pressed', () => {
    const Player = vi.fn()
    ;(window as typeof window & { YT?: unknown }).YT = { Player, PlayerState: { PLAYING: 1 } }
    const wrapper = mount(SampleMediaLauncher, { props: { compact: true } })
    expect(Player).not.toHaveBeenCalled()
    expect(wrapper.find('.sample-media-mini-player').exists()).toBe(false)
  })
  it('creates a Player API instance after Operator is pressed and destroys it on close', async () => {
    const destroy = vi.fn(), playVideo = vi.fn()
    const Player = vi.fn((_element: HTMLElement, options: any) => {
      queueMicrotask(() => {
        options.events.onReady({ target: { destroy, playVideo } })
        options.events.onStateChange({ data: 1 })
      })
      return { destroy, playVideo }
    })
    ;(window as typeof window & { YT?: unknown }).YT = { Player, PlayerState: { PLAYING: 1 } }
    const wrapper = mount(SampleMediaLauncher, { props: { compact: true } })
    await wrapper.get('button.sample-media-operator').trigger('click')
    await vi.waitFor(() => expect(Player).toHaveBeenCalled())
    expect(Player).toHaveBeenCalledWith(expect.any(HTMLElement), expect.objectContaining({
      host: 'https://www.youtube-nocookie.com',
      videoId: '8HwzAQjiwek',
      playerVars: expect.objectContaining({ autoplay: 1, playsinline: 1, enablejsapi: 1 })
    }))
    await wrapper.get('.sample-media-mini-header button').trigger('click')
    expect(destroy).toHaveBeenCalled()
    expect(wrapper.find('.sample-media-mini-player').exists()).toBe(false)
  })
  it('offers the approved external watch URL as fallback', async () => {
    const open = vi.spyOn(window, 'open').mockImplementation(() => null)
    ;(window as typeof window & { YT?: unknown }).YT = { Player: vi.fn(() => ({ destroy: vi.fn(), playVideo: vi.fn() })), PlayerState: { PLAYING: 1 } }
    const wrapper = mount(SampleMediaLauncher, { props: { compact: true } })
    await wrapper.get('button.sample-media-operator').trigger('click')
    await wrapper.get('.sample-media-mini-player footer button').trigger('click')
    expect(open).toHaveBeenCalledWith(sampleMedia.watchUrl, '_blank', 'noopener,noreferrer')
  })
  it('blocks playback while offline without breaking the board', async () => {
    Object.defineProperty(navigator, 'onLine', { configurable: true, value: false })
    const wrapper = mount(SampleMediaLauncher, { props: { compact: true } })
    await wrapper.get('button.sample-media-operator').trigger('click')
    expect(wrapper.find('.sample-media-mini-player').exists()).toBe(false)
    expect(wrapper.text()).toContain('インターネット接続が必要です')
  })
})
