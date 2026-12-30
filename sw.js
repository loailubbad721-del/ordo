// الشبكة أولاً عشان التحديثات توصل، والنسخة المحفوظة لما ما في نت
const CACHE = 'ordo-11';
const FILES = ['./', 'index.html', 'app.html', 'style.css', 'app.js', 'commands.js', 'manifest.webmanifest', 'icons/180.png', 'icons/192.png', 'photos/me.jpg',
  'fonts/alexandria-arabic-wght-normal.woff2', 'fonts/alexandria-latin-wght-normal.woff2'];
self.addEventListener('install', e => e.waitUntil(caches.open(CACHE).then(c => c.addAll(FILES)).then(() => self.skipWaiting())));
self.addEventListener('activate', e => e.waitUntil(caches.keys().then(k => Promise.all(k.filter(x => x.startsWith('ordo-') && x !== CACHE).map(x => caches.delete(x)))).then(() => self.clients.claim())));
self.addEventListener('fetch', e => {
  if (e.request.method !== 'GET' || new URL(e.request.url).origin !== location.origin) return;
  e.respondWith(fetch(e.request).then(r => {
    if (r.ok && !new URL(e.request.url).search) { const copy = r.clone(); e.waitUntil(caches.open(CACHE).then(c => c.put(e.request, copy))); }
    return r;
  }).catch(async () => (await caches.match(e.request, { ignoreSearch: true })) || Response.error()));
});
