// Cloudflare Worker for the YSA 14 bishopric tool (ysa14.nuvol9.com).
//
// Serves the page in ./public and forwards /api/* to the ASP.NET Core API (API_ORIGIN), which runs on IIS and is
// reached through a Cloudflare Tunnel. All data lives in SQL Server (SOS_YSA14SP); this Worker stores nothing.
//
// Cloudflare Access protects ysa14.nuvol9.com, so every request that reaches this Worker is signed in and carries
// the Access token in Cf-Access-Jwt-Assertion. The API hostname is in the same Access application, so the Worker
// forwards that token as cf-access-token: Access accepts it at the API hostname and passes the request through,
// and the API verifies the token again and decides what the person may see.

const HOP_BY_HOP = ['host', 'connection', 'keep-alive', 'transfer-encoding', 'upgrade', 'proxy-connection', 'te', 'trailer'];

export default {
  async fetch(req, env) {
    const url = new URL(req.url);
    if (url.pathname.startsWith('/api/')) return proxyToApi(req, url, env);
    if (url.pathname.startsWith('/_blob/')) return new Response('Not found', { status: 404 });
    return env.ASSETS.fetch(req);
  },
};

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
