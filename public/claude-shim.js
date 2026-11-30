// Provides the small `claude.use("db" | "user" | "assets")` API the page was written against,
// backed by this site's own Worker API (/api/...). When the page runs as a claude.ai artifact,
// the platform already defines window.claude and this file does nothing.
(function () {
  if (window.claude) return;
  const H = { 'Content-Type': 'application/json', 'X-Requested-With': 'ysa14' };
  let me = null;
  const ready = fetch('/api/me', { credentials: 'same-origin' })
    .then((r) => (r.ok ? r.json() : null))
    .catch(() => null)
    .then((m) => (me = m));

  const err = (status) => ({ code: status === 401 || status === 403 ? 'revoked' : 'unavailable', message: 'HTTP ' + status });
  async function call(method, url, body, headers) {
    const r = await fetch(url, { method, headers: headers || H, body, credentials: 'same-origin' });
    if (!r.ok) throw err(r.status);
    return r.json();
  }
  const snapDoc = (x) => ({ id: x.id, exists: true, data: () => x.data, metadata: { fromCache: false, hasPendingWrites: false } });
  const snapList = (rows) => {
    const docs = rows.map(snapDoc);
    return { docs, size: docs.length, empty: !docs.length, metadata: { fromCache: false, hasPendingWrites: false }, docChanges: () => [] };
  };
  const split = (path) => {
    const p = path.split('/');
    if (p.length !== 2) throw new TypeError('Only collection/doc paths are supported: ' + path);
    return p;
  };

  const listeners = {}; // collection -> Set<{next, error, first}>
  async function refresh(col) {
    const set = listeners[col];
    if (!set || !set.size) return;
    let rows;
    try {
      rows = (await call('GET', '/api/db/' + encodeURIComponent(col))).docs;
    } catch (e) {
      set.forEach((l) => {
        if (l.first && l.error) {
          l.error(e);
          set.delete(l);
        }
      });
      return;
    }
    set.forEach((l) => {
      l.first = false;
      l.next(snapList(rows));
    });
  }
  setInterval(() => Object.keys(listeners).forEach(refresh), 20000);
  document.addEventListener('visibilitychange', () => {
    if (document.visibilityState === 'visible') Object.keys(listeners).forEach(refresh);
  });

  function docRef(path) {
    const [col, id] = split(path);
    const url = '/api/db/' + encodeURIComponent(col) + '/' + encodeURIComponent(id);
    return {
      id,
      path,
      async get() {
        const rows = (await call('GET', '/api/db/' + encodeURIComponent(col))).docs;
        const x = rows.find((r) => r.id === id);
        return x ? snapDoc(x) : { id, exists: false, data: () => undefined, metadata: { fromCache: false, hasPendingWrites: false } };
      },
      async set(data) {
        await call('PUT', url, JSON.stringify(data));
        refresh(col);
      },
      async update(data) {
        const cur = await this.get();
        if (!cur.exists) throw { code: 'invalid_argument', message: 'document does not exist' };
        await this.set({ ...cur.data(), ...data });
      },
      async delete() {
        await call('DELETE', url);
        refresh(col);
      },
    };
  }

  const db = {
    doc: docRef,
    collection(col) {
      return {
        path: col,
        doc: (id) => docRef(col + '/' + (id || Date.now().toString(36) + Math.random().toString(36).slice(2, 8))),
        onSnapshot(next, error) {
          const l = { next, error, first: true };
          (listeners[col] = listeners[col] || new Set()).add(l);
          refresh(col);
          return () => listeners[col].delete(l);
        },
      };
    },
  };

  const user = {
    get role() {
      return me && me.role;
    },
    get email() {
      return me && me.email;
    },
    id: async () => (me ? me.email : null),
    can: async () => !!(me && me.role === 'admin'),
    canEdit: async () => !!(me && me.role === 'admin'),
    isOwner: async () => !!(me && me.role === 'admin'),
  };

  const assets = {
    async upload(blob) {
      return call('POST', '/api/assets', blob, { 'Content-Type': blob.type || 'image/jpeg', 'X-Requested-With': 'ysa14' });
    },
    async delete(id) {
      await call('DELETE', '/api/assets/' + encodeURIComponent(id));
    },
  };

  window.claude = {
    use: async (name) => {
      await ready;
      if (!me) return null;
      if (name === 'db') return db;
      if (name === 'user') return user;
      if (name === 'assets') return me.role === 'admin' ? assets : null;
      return null;
    },
  };
})();
