// Cloudflare Worker for the YSA 14 bishopric tool.
// Serves the static page from ./public and a small JSON API backed by D1 (documents) and R2 (photos).
// Every API request must carry a valid Cloudflare Access token. Emails in ADMIN_EMAILS (bishopric,
// clerks) can read and write everything; anyone else Access lets in only sees the ward directory.

const COLLECTIONS = new Set(['members', 'callings', 'missionaries', 'converts', 'agendas']);
const ID_RE = /^[A-Za-z0-9_.~:@+-]{1,200}$/;
const MAX_DOC_BYTES = 256 * 1024;
const MAX_PHOTO_BYTES = 5 * 1024 * 1024;

export default {
  async fetch(req, env) {
    const url = new URL(req.url);
    const path = url.pathname;
    if (!path.startsWith('/api/') && !path.startsWith('/_blob/')) return env.ASSETS.fetch(req);

    let who;
    try {
      who = await identify(req, env);
    } catch (e) {
      return json({ error: 'unauthorized' }, 401);
    }

    const write = req.method !== 'GET' && req.method !== 'HEAD';
    if (write) {
      if (who.role !== 'admin') return json({ error: 'forbidden' }, 403);
      // Simple CSRF guard: browsers will not add this header on a cross-site form post.
      if (req.headers.get('X-Requested-With') !== 'ysa14') return json({ error: 'bad request' }, 400);
    }

    try {
      if (path === '/api/me' && req.method === 'GET') return json({ email: who.email, role: who.role });

      const db = path.match(/^\/api\/db\/([^/]+)(?:\/([^/]+))?$/);
      if (db) {
        const col = decodeURIComponent(db[1]);
        const id = db[2] ? decodeURIComponent(db[2]) : null;
        if (!COLLECTIONS.has(col) || (id !== null && !ID_RE.test(id))) return json({ error: 'not found' }, 404);
        if (!id && req.method === 'GET') return json({ docs: await listDocs(env, col, who.role) });
        if (id && req.method === 'PUT') return putDoc(env, col, id, req);
        if (id && req.method === 'DELETE') {
          await env.DB.prepare('DELETE FROM docs WHERE col = ? AND id = ?').bind(col, id).run();
          return json({ ok: true });
        }
        return json({ error: 'method not allowed' }, 405);
      }

      if (path === '/api/assets' && req.method === 'POST') {
        const type = req.headers.get('Content-Type') || '';
        if (!/^image\/(jpeg|png|webp|gif)$/.test(type)) return json({ error: 'images only' }, 415);
        const body = await req.arrayBuffer();
        if (body.byteLength > MAX_PHOTO_BYTES) return json({ error: 'too large' }, 413);
        const id = crypto.randomUUID();
        await env.PHOTOS.put(id, body, { httpMetadata: { contentType: type } });
        return json({ id, url: '/_blob/' + id, sizeBytes: body.byteLength, contentType: type });
      }

      const asset = path.match(/^\/api\/assets\/([^/]+)$/);
      if (asset && req.method === 'DELETE') {
        const id = decodeURIComponent(asset[1]);
        if (!ID_RE.test(id)) return json({ error: 'not found' }, 404);
        await env.PHOTOS.delete(id);
        return json({ ok: true });
      }

      const blob = path.match(/^\/_blob\/([^/]+)$/);
      if (blob && req.method === 'GET') {
        const id = decodeURIComponent(blob[1]);
        if (!ID_RE.test(id)) return new Response('Not found', { status: 404 });
        const obj = await env.PHOTOS.get(id);
        if (!obj) return new Response('Not found', { status: 404 });
        return new Response(obj.body, {
          headers: {
            'Content-Type': obj.httpMetadata?.contentType || 'application/octet-stream',
            'Cache-Control': 'private, max-age=86400',
            'X-Content-Type-Options': 'nosniff',
          },
        });
      }

      return json({ error: 'not found' }, 404);
    } catch (e) {
      console.error(e);
      return json({ error: 'server error' }, 500);
    }
  },
};

async function listDocs(env, col, role) {
  if (role !== 'admin' && col !== 'members' && col !== 'callings') return [];
  const { results } = await env.DB.prepare('SELECT id, data, updated FROM docs WHERE col = ?').bind(col).all();
  let docs = results.map((r) => ({ id: r.id, data: JSON.parse(r.data), updated: r.updated }));
  if (role === 'admin') return docs;

  // Members only see who holds a calling now, and only the fields the directory shows.
  const callings = await activeCallings(env);
  if (col === 'callings') {
    return callings.map((c) => ({
      id: c.id,
      updated: c.updated,
      data: pick(c.data, ['memberId', 'name', 'position', 'org', 'since', 'kind', 'done', 'released']),
    }));
  }
  const holders = new Set(callings.map((c) => c.data.memberId).filter(Boolean));
  return docs
    .filter((d) => holders.has(d.id))
    .map((d) => ({ ...d, data: pick(d.data, ['given', 'surname', 'pref', 'photo', 'phone', 'email']) }));
}

async function activeCallings(env) {
  const { results } = await env.DB.prepare("SELECT id, data, updated FROM docs WHERE col = 'callings'").all();
  return results
    .map((r) => ({ id: r.id, data: JSON.parse(r.data), updated: r.updated }))
    .filter((c) => c.data.kind !== 'release' && c.data.done && !c.data.released);
}

async function putDoc(env, col, id, req) {
  const text = await req.text();
  if (text.length > MAX_DOC_BYTES) return json({ error: 'too large' }, 413);
  let data;
  try {
    data = JSON.parse(text);
  } catch {
    return json({ error: 'invalid json' }, 400);
  }
  if (!data || typeof data !== 'object' || Array.isArray(data)) return json({ error: 'object expected' }, 400);
  const updated = Date.now();
  await env.DB.prepare(
    'INSERT INTO docs (col, id, data, updated) VALUES (?, ?, ?, ?) ON CONFLICT(col, id) DO UPDATE SET data = excluded.data, updated = excluded.updated'
  )
    .bind(col, id, JSON.stringify(data), updated)
    .run();
  return json({ ok: true, updated });
}

function pick(o, keys) {
  const r = {};
  for (const k of keys) if (o[k] !== undefined) r[k] = o[k];
  return r;
}

function json(body, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' },
  });
}

/* ---------- Cloudflare Access ---------- */

async function identify(req, env) {
  // Local development only: `.dev.vars` (never deployed) sets DEV_EMAIL to skip Access.
  // Never add DEV_EMAIL as a var or secret on the deployed Worker.
  if (env.DEV_EMAIL) return withRole(env.DEV_EMAIL, env);

  if (!env.ACCESS_AUD || !env.ACCESS_TEAM_DOMAIN || env.ACCESS_TEAM_DOMAIN.includes('REPLACE')) {
    throw new Error('Access is not configured');
  }
  const token = req.headers.get('Cf-Access-Jwt-Assertion') || cookie(req, 'CF_Authorization');
  if (!token) throw new Error('no token');
  const payload = await verifyJwt(token, env);
  if (!payload.email) throw new Error('no email');
  return withRole(payload.email, env);
}

function withRole(email, env) {
  const admins = (env.ADMIN_EMAILS || '').split(',').map((s) => s.trim().toLowerCase()).filter(Boolean);
  const e = String(email).toLowerCase();
  return { email: e, role: admins.includes(e) ? 'admin' : 'member' };
}

function cookie(req, name) {
  const m = (req.headers.get('Cookie') || '').match(new RegExp('(?:^|;\\s*)' + name + '=([^;]+)'));
  return m ? m[1] : null;
}

let certCache = { at: 0, keys: [] };
async function accessKeys(env) {
  if (Date.now() - certCache.at < 10 * 60 * 1000 && certCache.keys.length) return certCache.keys;
  const team = env.ACCESS_TEAM_DOMAIN.replace(/\/$/, '');
  const r = await fetch(team + '/cdn-cgi/access/certs');
  if (!r.ok) throw new Error('certs');
  const { keys } = await r.json();
  certCache = { at: Date.now(), keys };
  return keys;
}

function b64url(s) {
  s = s.replace(/-/g, '+').replace(/_/g, '/');
  while (s.length % 4) s += '=';
  return Uint8Array.from(atob(s), (c) => c.charCodeAt(0));
}

async function verifyJwt(token, env) {
  const parts = token.split('.');
  if (parts.length !== 3) throw new Error('malformed');
  const header = JSON.parse(new TextDecoder().decode(b64url(parts[0])));
  const payload = JSON.parse(new TextDecoder().decode(b64url(parts[1])));
  if (header.alg !== 'RS256') throw new Error('alg');
  const jwk = (await accessKeys(env)).find((k) => k.kid === header.kid);
  if (!jwk) throw new Error('kid');
  const key = await crypto.subtle.importKey('jwk', jwk, { name: 'RSASSA-PKCS1-v1_5', hash: 'SHA-256' }, false, ['verify']);
  const ok = await crypto.subtle.verify(
    'RSASSA-PKCS1-v1_5',
    key,
    b64url(parts[2]),
    new TextEncoder().encode(parts[0] + '.' + parts[1])
  );
  if (!ok) throw new Error('signature');
  const now = Math.floor(Date.now() / 1000);
  if (payload.exp && payload.exp < now) throw new Error('expired');
  if (payload.nbf && payload.nbf > now + 60) throw new Error('not yet valid');
  const aud = Array.isArray(payload.aud) ? payload.aud : [payload.aud];
  if (!aud.includes(env.ACCESS_AUD)) throw new Error('aud');
  if (payload.iss && payload.iss.replace(/\/$/, '') !== env.ACCESS_TEAM_DOMAIN.replace(/\/$/, '')) throw new Error('iss');
  return payload;
}
