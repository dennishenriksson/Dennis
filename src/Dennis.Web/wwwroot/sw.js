// dennis. service worker — deliberately conservative.
// Caches ONLY immutable public static assets (css/js/icons/fonts).
// NEVER caches HTML, API responses, audio or anything authenticated:
// logout or account switching can therefore never leak private data.
const CACHE = 'dennis-static-v1';
const STATIC_DESTINATIONS = ['style', 'script', 'font', 'image'];
const NEVER_CACHE_PATHS = ['/account', '/admin', '/apps', '/health'];

self.addEventListener('install', (event) => {
  self.skipWaiting();
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches.keys().then((keys) =>
      Promise.all(keys.filter((k) => k !== CACHE).map((k) => caches.delete(k)))
    ).then(() => self.clients.claim())
  );
});

self.addEventListener('fetch', (event) => {
  const request = event.request;
  if (request.method !== 'GET') return;

  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;
  if (NEVER_CACHE_PATHS.some((p) => url.pathname.toLowerCase().startsWith(p))) return;
  if (!STATIC_DESTINATIONS.includes(request.destination)) return;

  // Cache-first for fingerprinted/static assets; network fallback.
  event.respondWith(
    caches.match(request).then((cached) =>
      cached ||
      fetch(request).then((response) => {
        if (response.ok && (url.search.includes('v=') || url.pathname.startsWith('/icons/'))) {
          const copy = response.clone();
          caches.open(CACHE).then((cache) => cache.put(request, copy));
        }
        return response;
      })
    )
  );
});
