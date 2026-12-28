// Service worker for ysa14.nuvol9.com: makes the site installable as an app and shows a friendly page offline.
//
// What it never touches (the browser handles these exactly as without a service worker):
//   /api/*, /cita/api/*, /proveedor/api, /auth/*, /cdn-cgi/*  sign-in, the session cookie and every member's data
//   anything that is not a GET, and anything on another host (fonts, the identity server)
// It never stores a page: /app, /, /cita and /mensaje always come from the network, so nobody's data stays on the phone and a
// sign-out takes effect at once. Only the static files (icons, page code) are kept, to open faster, and an offline page.
//
// To ship new static files to installed apps, change VERSION: the old cache is dropped when the new worker starts.

const VERSION = 'v1';
const CACHE = 'ysa14-static-' + VERSION;
const OFFLINE = '/offline'; // public/offline.html (the assets binding serves it without .html)
const PRECACHE = [OFFLINE, '/favicon.svg', '/icon-192.png', '/brand/escudo_barrio14_ES_360.png'];
const BYPASS = /^\/(api|cita\/api|proveedor\/api|auth|cdn-cgi|_blob)(\/|$)/;

self.addEventListener('install', (event) => {
  event.waitUntil(caches.open(CACHE).then((c) => c.addAll(PRECACHE)).then(() => self.skipWaiting()));
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches.keys()
      .then((keys) => Promise.all(keys.filter((k) => k.startsWith('ysa14-') && k !== CACHE).map((k) => caches.delete(k))))
      .then(() => self.clients.claim()),
  );
});

self.addEventListener('fetch', (event) => {
  const req = event.request;
  if (req.method !== 'GET') return;
  const url = new URL(req.url);
  if (url.origin !== self.location.origin) return;
  if (BYPASS.test(url.pathname)) return;

  // Pages: always the network (redirects to sign-in pass through untouched); the offline page only if it fails.
  if (req.mode === 'navigate') {
    event.respondWith(fetch(req).catch(() => caches.match(OFFLINE).then((r) => r || Response.error())));
    return;
  }

  // Page code (.js, .css, .webmanifest): network first so a deploy shows up at once; the cached copy only offline.
  if (/\.(js|css|webmanifest)$/.test(url.pathname)) {
    event.respondWith(
      fetch(req)
        .then((res) => { if (res.ok) { const copy = res.clone(); caches.open(CACHE).then((c) => c.put(req, copy)); } return res; })
        .catch(() => caches.match(req).then((r) => r || Response.error())),
    );
    return;
  }

  // Images and icons: from the cache when there, refreshed in the background.
  if (/\.(png|jpg|jpeg|svg|ico|webp|gif)$/.test(url.pathname)) {
    event.respondWith(
      caches.open(CACHE).then(async (c) => {
        const hit = await c.match(req);
        const net = fetch(req).then((res) => { if (res.ok) c.put(req, res.clone()); return res; });
        if (hit) { event.waitUntil(net.catch(() => {})); return hit; }
        return net;
      }),
    );
  }
});
