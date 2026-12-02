// Service Worker de Cardi Raite v10: caché PWA de alto rendimiento minimalista y orgánico.
// Serves assets with cache-first and background revalidation.
//
// REGLA CRÍTICA: solo se cachean los archivos de la lista ARCHIVOS.
// Nunca se cachea /api, /swagger, /hubs, ni respuestas JSON para
// mantener la concurrencia y tiempo real 100% íntegros.

const CACHE = 'cardi-raite-v12-logo-vectorizado';
const ARCHIVOS = [
  '/',
  '/index.html',
  '/styles.css',
  '/app.js',
  '/manifest.json',
  '/logo_vectorizado.svg'
];

self.addEventListener('install', (e) => {
  e.waitUntil(
    caches.open(CACHE).then((c) => c.addAll(ARCHIVOS))
  );
  self.skipWaiting();
});

self.addEventListener('activate', (e) => {
  e.waitUntil(
    caches.keys().then((claves) =>
      Promise.all(claves.filter((k) => k !== CACHE).map((k) => caches.delete(k)))
    )
  );
  self.clients.claim();
});

self.addEventListener('fetch', (e) => {
  if (e.request.method !== 'GET') return;
  const url = new URL(e.request.url);
  if (url.origin !== self.location.origin) return;

  const aceptaJson = (e.request.headers.get('accept') || '').includes('application/json');
  if (url.pathname.startsWith('/api') || url.pathname.startsWith('/swagger') || url.pathname.startsWith('/hubs') || aceptaJson) {
    return;
  }

  if (!ARCHIVOS.includes(url.pathname)) return;

  e.respondWith(
    // Las rutas HTML siempre validan primero contra el servidor para evitar
    // que una instalación antigua conserve una versión anterior de la marca.
    (url.pathname === '/' || url.pathname === '/index.html')
      ? fetch(e.request).then((respuesta) => {
          if (respuesta && respuesta.status === 200) {
            const copia = respuesta.clone();
            caches.open(CACHE).then((c) => c.put(e.request, copia));
          }
          return respuesta;
        }).catch(() => caches.match(e.request))
      :
    caches.match(e.request).then((cacheada) => {
      // Retornar caché inmediatamente y actualizar en segundo plano
      const redFetch = fetch(e.request).then((resRed) => {
        if (resRed && resRed.status === 200) {
          const clon = resRed.clone();
          caches.open(CACHE).then((c) => c.put(e.request, clon));
        }
        return resRed;
      }).catch(() => null);

      return cacheada || redFetch;
    })
  );
});
