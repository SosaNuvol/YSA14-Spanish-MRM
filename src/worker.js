// Cloudflare Worker for the YSA 14 bishopric tool (ysa14.nuvol9.com).
//
// Serves the page in ./public and forwards /api/* to the ASP.NET Core API (API_ORIGIN), which runs on IIS and is
// reached through a Cloudflare Tunnel. All data lives in SQL Server (SOS_YSA14SP); this Worker stores nothing.
//
// Public and private paths:
//   /             public welcome page with the link preview (Open Graph) tags, so WhatsApp and other chat apps can
//                 show the ward's image and tagline. A visitor who is already signed in goes straight to /app.
//   /bienvenidos  the same welcome page.
//   /app          the bishopric tool (public/index.html). Needs a sign-in (NOAH, or Cloudflare Access before it).
//   /pmm          the Missionary Mentorship Program's own app (public/pmm.html) for mentors, potential missionaries and
//                 the external managers from Llamados a Servir. Needs a sign-in, like /app; it is installable on its
//                 own (pmm.webmanifest, scope /pmm). Its data comes only from /api/mentorship.
//   /auth/*       NOAH sign-in: /auth/login, /auth/callback, and /auth/logout ("Salir": this browser only).
//   /cita         the public page where members ask for an appointment with the bishop (public/cita.html), no sign-in.
//   /cita/api/*   its few calls, which this Worker forwards to the API's /api/public/citas with the Access service
//                 token (ACCESS_CLIENT_ID, ACCESS_CLIENT_SECRET) and the key the API expects (PUBLIC_KEY). Only free
//                 times go out, never who comes or why; each person sees only their own appointment by its link.
//   (schedule)    the weekly cron (wrangler.toml [triggers]) calls the API's /api/jobs/mentorship-reminders with the job
//                 key (JOB_KEY) and the Access service token; the API sends the PMM's WhatsApp goal reminders. /api/jobs
//                 is never forwarded from a browser.
//   static files  icons, the preview image and the page code. They hold no member data (this repository is public).
//
// Sign-in, two modes:
//   NOAH (when the NOAH_* settings and secrets are set, see src/auth.js): this Worker signs people in at the NOAH
//     identity server and keeps a long-lived session per browser in an encrypted cookie. /app needs that session;
//     /api/* calls go to the API with the person's access token (Authorization: Bearer) and the Access service token
//     (ACCESS_CLIENT_ID, ACCESS_CLIENT_SECRET) that lets the Worker through Cloudflare Access at the API hostname.
//     Cloudflare Access then no longer needs to cover /app or /api on ysa14.nuvol9.com.
//   Cloudflare Access (before that): Access protects /app and /api on ysa14.nuvol9.com, so every /api request that
//     reaches this Worker carries the Access token in Cf-Access-Jwt-Assertion. The API hostname is in the same Access
//     application, so the Worker forwards that token as cf-access-token: Access accepts it at the API hostname.
// Either way the API verifies the token again and decides what the person may see.

import { currentSession, handleAuth, hasSessionCookie, loginUrl, noahEnabled } from './auth.js';

const HOP_BY_HOP = ['host', 'connection', 'keep-alive', 'transfer-encoding', 'upgrade', 'proxy-connection', 'te', 'trailer'];

export default {
  async fetch(req, env) {
    const url = new URL(req.url);
    if (url.pathname === '/api/jobs' || url.pathname.startsWith('/api/jobs/')) return json({ error: 'not found' }, 404);
    if (url.pathname.startsWith('/api/')) return proxyToApi(req, url, env);
    if (url.pathname.startsWith('/auth/')) return handleAuth(req, url, env);
    if (url.pathname.startsWith('/_blob/')) return new Response('Not found', { status: 404 });
    if (url.pathname === '/') return welcome(req, url, env);
    if (url.pathname === '/app' || url.pathname === '/app/') return appPage(req, url, env);
    if (url.pathname === '/pmm' || url.pathname === '/pmm/') return pmmPage(req, url, env);
    if (url.pathname.startsWith('/cita/api/') || url.pathname === '/cita/api') return citaApi(req, url, env);
    if (url.pathname === '/cita' || url.pathname === '/cita/') return citaPage(req, url, env);
    return env.ASSETS.fetch(req);
  },

  // The weekly schedule (wrangler.toml [triggers] crons).
  async scheduled(event, env, ctx) {
    ctx.waitUntil(runJob('/api/jobs/mentorship-reminders', env));
  },
};

// Start a job at the API: the job key, the Access service token and the app header; nothing else. Logs the answer
// (wrangler tail, or the Worker's logs in the dashboard).
async function runJob(path, env) {
  if (!env.API_ORIGIN || !env.JOB_KEY) {
    console.log(`job ${path}: skipped (JOB_KEY is not set)`);
    return;
  }
  const headers = new Headers({ Accept: 'application/json', 'X-Requested-With': 'ysa14', 'X-Ysa14-Job-Key': env.JOB_KEY });
  if (env.ACCESS_CLIENT_ID && env.ACCESS_CLIENT_SECRET) {
    headers.set('CF-Access-Client-Id', env.ACCESS_CLIENT_ID);
    headers.set('CF-Access-Client-Secret', env.ACCESS_CLIENT_SECRET);
  }
  try {
    const res = await fetch(new URL(path, env.API_ORIGIN), { method: 'POST', headers, redirect: 'manual' });
    console.log(`job ${path}: ${res.status} ${(await res.text()).slice(0, 300)}`);
  } catch (e) {
    console.log(`job ${path}: failed ${e && e.message}`);
  }
}

// The welcome page. Someone already signed in (NOAH session cookie, or Access's CF_Authorization) is sent on to the tool;
// everyone else, including link preview crawlers, gets the welcome page with its preview tags.
async function welcome(req, url, env) {
  const signedIn = noahEnabled(env) ? hasSessionCookie(req) : /(?:^|;\s*)CF_Authorization=/.test(req.headers.get('Cookie') || '');
  if (signedIn) {
    return new Response(null, { status: 302, headers: { Location: '/app', 'Cache-Control': 'no-store' } });
  }
  const res = await env.ASSETS.fetch(new Request(new URL('/bienvenidos', url), req));
  const out = new Headers(res.headers);
  out.set('Cache-Control', 'no-store');
  out.set('Vary', 'Cookie');
  return new Response(res.body, { status: res.status, headers: out });
}

// The tool itself: public/index.html, which the assets binding serves at '/'.
// With NOAH sign-in, someone without a session is sent to sign in first.
async function appPage(req, url, env) {
  if (url.pathname === '/app/') return new Response(null, { status: 301, headers: { Location: '/app' } });
  let setCookies = [];
  if (noahEnabled(env)) {
    const session = await currentSession(req, env);
    if (session.error) return new Response('El servidor de identidad no responde. Inténtalo en un momento.', { status: 503, headers: { 'Cache-Control': 'no-store' } });
    if (!session.accessToken) return redirectWith(loginUrl('/app'), session.setCookies);
    setCookies = session.setCookies;
  }
  const res = await env.ASSETS.fetch(new Request(new URL('/', url), req));
  const out = new Headers(res.headers);
  out.set('Cache-Control', 'no-store');
  for (const c of setCookies) out.append('Set-Cookie', c);
  return new Response(res.body, { status: res.status, headers: out });
}

// The PMM app: public/pmm.html, which the assets binding serves at /pmm. Like /app, it needs a session first.
async function pmmPage(req, url, env) {
  if (url.pathname === '/pmm/') return new Response(null, { status: 301, headers: { Location: '/pmm' } });
  let setCookies = [];
  if (noahEnabled(env)) {
    const session = await currentSession(req, env);
    if (session.error) return new Response('El servidor de identidad no responde. Inténtalo en un momento.', { status: 503, headers: { 'Cache-Control': 'no-store' } });
    if (!session.accessToken) return redirectWith(loginUrl('/pmm'), session.setCookies);
    setCookies = session.setCookies;
  }
  const res = await env.ASSETS.fetch(new Request(new URL('/pmm', url), req));
  const out = new Headers(res.headers);
  out.set('Cache-Control', 'no-store');
  out.set('X-Robots-Tag', 'noindex');
  for (const c of setCookies) out.append('Set-Cookie', c);
  return new Response(res.body, { status: res.status, headers: out });
}

function redirectWith(location, setCookies) {
  const headers = new Headers({ Location: location, 'Cache-Control': 'no-store' });
  for (const c of setCookies || []) headers.append('Set-Cookie', c);
  return new Response(null, { status: 302, headers });
}

async function proxyToApi(req, url, env) {
  if (!env.API_ORIGIN) return json({ error: 'unavailable' }, 503);

  const target = new URL(url.pathname + url.search, env.API_ORIGIN);
  const headers = new Headers(req.headers);
  for (const h of HOP_BY_HOP) headers.delete(h);
  let setCookies = [];
  if (noahEnabled(env)) {
    // Nothing of the browser's own credentials goes on: only the session's access token and the service token.
    for (const h of ['cookie', 'authorization', 'cf-access-jwt-assertion', 'cf-access-token', 'cf-access-client-id', 'cf-access-client-secret']) headers.delete(h);
    const session = await currentSession(req, env);
    if (session.error) return json({ error: 'unavailable' }, 503);
    if (!session.accessToken) return withCookies(json({ error: 'unauthorized', login: loginUrl('/app') }, 401, { 'X-Ysa14-Login': '/auth/login' }), session.setCookies);
    setCookies = session.setCookies;
    headers.set('Authorization', 'Bearer ' + session.accessToken);
    if (env.ACCESS_CLIENT_ID && env.ACCESS_CLIENT_SECRET) {
      headers.set('CF-Access-Client-Id', env.ACCESS_CLIENT_ID);
      headers.set('CF-Access-Client-Secret', env.ACCESS_CLIENT_SECRET);
    }
  } else {
    const token = req.headers.get('Cf-Access-Jwt-Assertion');
    if (token) headers.set('cf-access-token', token);
  }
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
  for (const c of setCookies) out.append('Set-Cookie', c);
  return new Response(res.body, { status: res.status, headers: out });
}

function withCookies(res, setCookies) {
  for (const c of setCookies || []) res.headers.append('Set-Cookie', c);
  return res;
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

// The public page's calls, and only these: GET slots, POST (a request), GET {token}, POST {token}/accept|cancel|reason.
const CITA_ROUTES = [
  ['GET', /^\/cita\/api\/slots$/],
  ['POST', /^\/cita\/api$/],
  ['GET', /^\/cita\/api\/[0-9a-fA-F-]{32,36}$/],
  ['POST', /^\/cita\/api\/[0-9a-fA-F-]{32,36}\/(accept|cancel|reason)$/],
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

function json(body, status, extra) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store', ...(extra || {}) },
  });
}
