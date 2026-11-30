'use strict';

const cachePrefix = `filest:${self.registration.scope}:`;
const cacheName = `${cachePrefix}6`;
const offlineFiles = [
  './', './index.html', './styles.css', './names.js', './app.js',
  './manifest.webmanifest', './assets/icon-192.png', './assets/icon-512.png',
  './assets/hind-regular.woff2', './assets/hind-bold.woff2',
  './FILEst-Windows.zip'
].map(path => new URL(path, self.registration.scope).href);

self.addEventListener('install', event => {
  event.waitUntil((async () => {
    const cache = await caches.open(cacheName);
    await cache.addAll(offlineFiles.map(url => new Request(url, { cache: 'reload' })));
    await self.skipWaiting();
  })());
});

self.addEventListener('activate', event => {
  event.waitUntil((async () => {
    const names = await caches.keys();
    await Promise.all(names.filter(name => name.startsWith(cachePrefix) && name !== cacheName)
      .map(name => caches.delete(name)));
    await self.clients.claim();
  })());
});

self.addEventListener('fetch', event => {
  const { request } = event;
  const url = new URL(request.url);
  if (request.method !== 'GET' || !url.href.startsWith(self.registration.scope)) return;
  if (request.mode !== 'navigate' && !offlineFiles.includes(url.href)) return;

  event.respondWith((async () => {
    const cache = await caches.open(cacheName);
    const home = new URL('./', self.registration.scope);
    if (request.mode === 'navigate' && (url.pathname === home.pathname || url.pathname === `${home.pathname}index.html`)) {
      return await cache.match(home.href) ?? fetch(request);
    }
    return await cache.match(request) ?? fetch(request);
  })());
});
