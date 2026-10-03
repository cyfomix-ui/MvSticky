/* MvSticky Web Share Target receiver. Imported by the generated Workbox service worker. */
(() => {
  const DB_NAME = 'mvsticky-share-target-v1'
  const STORE = 'inbox'

  function openDb() {
    return new Promise((resolve, reject) => {
      const request = indexedDB.open(DB_NAME, 1)
      request.onupgradeneeded = () => {
        const db = request.result
        if (!db.objectStoreNames.contains(STORE)) db.createObjectStore(STORE, { keyPath: 'id' })
      }
      request.onsuccess = () => resolve(request.result)
      request.onerror = () => reject(request.error)
    })
  }

  async function savePayload(payload) {
    const db = await openDb()
    await new Promise((resolve, reject) => {
      const transaction = db.transaction(STORE, 'readwrite')
      transaction.objectStore(STORE).put(payload)
      transaction.oncomplete = resolve
      transaction.onerror = () => reject(transaction.error)
    })
    db.close()
  }

  self.addEventListener('fetch', event => {
    const url = new URL(event.request.url)
    if (event.request.method !== 'POST' || url.origin !== self.location.origin || url.pathname !== '/share-target') return

    event.respondWith((async () => {
      try {
        const form = await event.request.formData()
        const files = []
        for (const entry of form.getAll('files')) {
          if (!(entry instanceof File) || !entry.size) continue
          files.push({ name: entry.name || 'shared-image', type: entry.type || 'application/octet-stream', lastModified: entry.lastModified || Date.now(), blob: entry })
        }
        await savePayload({
          id: crypto.randomUUID(),
          createdAt: new Date().toISOString(),
          title: String(form.get('title') || ''),
          text: String(form.get('text') || ''),
          url: String(form.get('url') || ''),
          files
        })
      } catch (error) {
        console.error('MvSticky share target failed', error)
      }
      return Response.redirect(new URL('/share-target?received=1', self.location.origin).href, 303)
    })())
  })
})()
