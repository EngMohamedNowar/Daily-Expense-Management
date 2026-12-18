var CACHE = 'masrofy-v25';
var ASSETS = ['/', '/index.html', '/tokens.css', '/styles.css', '/app.js', '/manifest.webmanifest', '/icon.svg', '/locales/ar.json', '/locales/en.json'];

self.addEventListener('install', function (e) {
  e.waitUntil(
    caches.open(CACHE).then(function (c) {
      return Promise.all(ASSETS.map(function (url) {
        // cache: 'reload' bypasses the HTTP cache so a new deploy always lands in the SW cache
        return fetch(new Request(url, { cache: 'reload' })).then(function (resp) {
          if (resp && resp.ok) return c.put(url, resp);
        }).catch(function () {});
      }));
    }).then(function () { return self.skipWaiting(); })
  );
});

self.addEventListener('activate', function (e) {
  e.waitUntil(
    caches.keys().then(function (keys) {
      return Promise.all(keys.filter(function (k) { return k !== CACHE; }).map(function (k) { return caches.delete(k); }));
    }).then(function () { return self.clients.claim(); })
  );
});

self.addEventListener('notificationclick', function (e) {
  e.notification.close();
  e.waitUntil(self.clients.matchAll({ type: 'window', includeUncontrolled: true }).then(function (clients) {
    for (var i = 0; i < clients.length; i++) if ('focus' in clients[i]) return clients[i].focus();
    return self.clients.openWindow('/');
  }));
});

self.addEventListener('fetch', function (e) {
  var url = new URL(e.request.url);
  if (e.request.method !== 'GET' || url.pathname.indexOf('/api/') === 0 || url.pathname === '/health') return;
  if (url.origin !== self.location.origin) return;
  if (url.search) return; // never cache tokenized/parameterized URLs (reset, verify, .)

  // Network-first so a deploy is always picked up (no stale HTML/JS skew).
  // Falls back to the cache when offline.
  e.respondWith(
    fetch(e.request).then(function (resp) {
      if (resp.ok) {
        var clone = resp.clone();
        caches.open(CACHE).then(function (c) { c.put(e.request, clone); });
      }
      return resp;
    }).catch(function () {
      return caches.match(e.request).then(function (cached) {
        if (cached) return cached;
        if (e.request.mode === 'navigate') return caches.match('/index.html');
        return Response.error();
      });
    })
  );
});
