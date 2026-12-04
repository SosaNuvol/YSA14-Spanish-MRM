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

function json(body, status) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' },
  });
}
