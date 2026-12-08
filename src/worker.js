// Cloudflare Worker for the YSA 14 bishopric tool (ysa14.nuvol9.com).
//
// Serves the page in ./public and forwards /api/* to the ASP.NET Core API (API_ORIGIN), which runs on IIS and is
// reached through a Cloudflare Tunnel. All data lives in SQL Server (SOS_YSA14SP); this Worker stores nothing.
//
// Public and private paths:
//   /             public welcome page with the link preview (Open Graph) tags, so WhatsApp and other chat apps can
//                 show the ward's image and tagline. A visitor who already has an Access session goes straight to /app.
//   /bienvenidos  the same welcome page.
//   /app          the bishopric tool (public/index.html). Cloudflare Access protects /app and /api.
//   /cita         the public page where members ask for an appointment with the bishop (public/cita.html), no sign-in.
//   /cita/api/*   its few calls, which this Worker forwards to the API's /api/public/citas with the Access service
//                 token (ACCESS_CLIENT_ID, ACCESS_CLIENT_SECRET) and the key the API expects (PUBLIC_KEY). Only free
//                 times go out, never who comes or why; each person sees only their own appointment by its link.
//   static files  icons, the preview image and the page code. They hold no member data (this repository is public).
//
// Cloudflare Access protects /app and /api on ysa14.nuvol9.com, so every /api request that reaches this Worker is
// signed in and carries the Access token in Cf-Access-Jwt-Assertion. The API hostname is in the same Access application, so the Worker
// forwards that token as cf-access-token: Access accepts it at the API hostname and passes the request through,
// and the API verifies the token again and decides what the person may see.

const HOP_BY_HOP = ['host', 'connection', 'keep-alive', 'transfer-encoding', 'upgrade', 'proxy-connection', 'te', 'trailer'];

export default {
  async fetch(req, env) {
    const url = new URL(req.url);
    if (url.pathname.startsWith('/api/')) return proxyToApi(req, url, env);
    if (url.pathname.startsWith('/_blob/')) return new Response('Not found', { status: 404 });
    if (url.pathname === '/') return welcome(req, url, env);
    if (url.pathname === '/app' || url.pathname === '/app/') return appPage(req, url, env);
    if (url.pathname.startsWith('/cita/api/') || url.pathname === '/cita/api') return citaApi(req, url, env);
    if (url.pathname === '/cita' || url.pathname === '/cita/') return citaPage(req, url, env);
    return env.ASSETS.fetch(req);
  },
};

// The welcome page. Someone already signed in to Access (CF_Authorization cookie) is sent on to the tool; everyone else,
// including link preview crawlers, gets the welcome page with its preview tags.
async function welcome(req, url, env) {
  if (/(?:^|;\s*)CF_Authorization=/.test(req.headers.get('Cookie') || '')) {
    return new Response(null, { status: 302, headers: { Location: '/app', 'Cache-Control': 'no-store' } });
  }
  const res = await env.ASSETS.fetch(new Request(new URL('/bienvenidos', url), req));
  const out = new Headers(res.headers);
  out.set('Cache-Control', 'no-store');
  out.set('Vary', 'Cookie');
  return new Response(res.body, { status: res.status, headers: out });
}

// The tool itself: public/index.html, which the assets binding serves at '/'.
async function appPage(req, url, env) {
  if (url.pathname === '/app/') return new Response(null, { status: 301, headers: { Location: '/app' } });
  const res = await env.ASSETS.fetch(new Request(new URL('/', url), req));
  const out = new Headers(res.headers);
  out.set('Cache-Control', 'no-store');
  return new Response(res.body, { status: res.status, headers: out });
}

async function proxyToApi(req, url, env) {
  if (!env.API_ORIGIN) return json({ error: 'unavailable' }, 503);

  const target = new URL(url.pathname + url.search, env.API_ORIGIN);
  const headers = new Headers(req.headers);
  for (const h of HOP_BY_HOP) headers.delete(h);
  const token = req.headers.get('Cf-Access-Jwt-Assertion');
  if (token) headers.set('cf-access-token', token);
  headers.set('X-Forwarded-Host', url.host);

  let res;
  try {
    res = await fetch(target, {
      method: req.method,
      headers,
      body: req.method === 'GET' || req.method === 'HEAD' ? undefined : req.body,
      redirect: 'manual',
    });
  } catch (e) {
    return json({ error: 'unavailable' }, 502);
  }

  // Never pass a redirect through (for example to an Access login page on the API hostname).
  if (res.status >= 300 && res.status < 400) return json({ error: 'unauthorized' }, 401);

  const out = new Headers(res.headers);
  if (!out.has('Cache-Control')) out.set('Cache-Control', 'no-store');
  return new Response(res.body, { status: res.status, headers: out });
}

// The public request page.
async function citaPage(req, url, env) {
  if (url.pathname === '/cita/') return new Response(null, { status: 301, headers: { Location: '/cita' + url.search } });
  const res = await env.ASSETS.fetch(new Request(new URL('/cita', url), req));
  const out = new Headers(res.headers);
  out.set('Cache-Control', 'no-store');
  out.set('Referrer-Policy', 'no-referrer'); // the status link carries the person's token
  out.set('X-Robots-Tag', 'noindex');
  return new Response(res.body, { status: res.status, headers: out });
}

// The public page's calls, and only these: GET slots, POST (a request), GET {token}, POST {token}/accept|cancel.
const CITA_ROUTES = [
  ['GET', /^\/cita\/api\/slots$/],
  ['POST', /^\/cita\/api$/],
  ['GET', /^\/cita\/api\/[0-9a-fA-F-]{32,36}$/],
  ['POST', /^\/cita\/api\/[0-9a-fA-F-]{32,36}\/(accept|cancel)$/],
];

async function citaApi(req, url, env) {
  if (!env.API_ORIGIN || !env.PUBLIC_KEY) return json({ error: 'not found' }, 404);
  if (!CITA_ROUTES.some(([m, re]) => m === req.method && re.test(url.pathname))) return json({ error: 'not found' }, 404);

  let body;
  if (req.method === 'POST') {
    body = await req.text();
    if (body.length > 8000) return json({ error: 'too large' }, 413);
  }
  const path = '/api/public/citas' + url.pathname.slice('/cita/api'.length);
  const target = new URL(path + (url.pathname.endsWith('/slots') ? url.search : ''), env.API_ORIGIN);
  // A fresh set of headers: nothing of the visitor's (cookies, tokens) goes on.
  const headers = new Headers({
    Accept: 'application/json',
    'X-Requested-With': 'ysa14',
    'X-Ysa14-Public-Key': env.PUBLIC_KEY,
    'X-Ysa14-Client-IP': req.headers.get('CF-Connecting-IP') || '',
    'X-Forwarded-Host': url.host,
  });
  if (body !== undefined) headers.set('Content-Type', 'application/json');
  if (env.ACCESS_CLIENT_ID && env.ACCESS_CLIENT_SECRET) {
    headers.set('CF-Access-Client-Id', env.ACCESS_CLIENT_ID);
    headers.set('CF-Access-Client-Secret', env.ACCESS_CLIENT_SECRET);
  }

  let res;
  try {
    res = await fetch(target, { method: req.method, headers, body, redirect: 'manual' });
  } catch (e) {
    return json({ error: 'unavailable' }, 502);
  }
  if (res.status >= 300 && res.status < 400) return json({ error: 'unavailable' }, 502);
  return new Response(res.body, {
    status: res.status,
    headers: { 'Content-Type': res.headers.get('Content-Type') || 'application/json', 'Cache-Control': 'no-store' },
  });
}

function json(body, status) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' },
  });
}
