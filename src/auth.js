// Sign-in with the NOAH identity server (identity.nuvol9.com), done by this Worker.
//
// The Worker is a confidential OpenID Connect client (ysa14-web: authorization code + PKCE + client secret). After
// sign-in it keeps the person's tokens in an encrypted, HttpOnly cookie on this browser only:
//   __Host-ysa14_s   { rt: refresh token, at: access token, exp: when the access token expires }
//   __Host-ysa14_id  the ID token, only to end the identity server session on "Salir"
//   __Host-ysa14_tx  the sign-in in progress (state, PKCE verifier, nonce, where to go back), 10 minutes
// Every device and browser has its own refresh token, so signing in or out on one never touches another. The
// access token (1 hour) is renewed with the refresh token when it is about to expire; the refresh token lasts as
// long as the identity server's ysa14-web client allows (sliding: each use extends it).
//
// The page never sees a token. /api/* calls get "Authorization: Bearer <access token>" from this Worker, and the API
// checks it (issuer, audience ysa14-api, the ward's tenant, a verified email) and gives the email its role from
// YSA.AppUsers, as before.
//
// Settings (wrangler.toml [vars]): NOAH_AUTHORITY, NOAH_CLIENT_ID, NOAH_TENANT_ID.
// Secrets (npx wrangler secret put): NOAH_CLIENT_SECRET, SESSION_SECRET (32+ random characters; changing it signs
// everyone out). Until both secrets are set, the site keeps using Cloudflare Access as before.

const SESSION = '__Host-ysa14_s';
const ID_TOKEN = '__Host-ysa14_id';
const TX = '__Host-ysa14_tx';
const SESSION_MAX_AGE = 400 * 24 * 3600; // browsers cap cookies at 400 days; the refresh token decides the real end
const TX_MAX_AGE = 600;
const RENEW_BEFORE = 120; // seconds before the access token expires
const SCOPE = 'openid profile email ysa14-api offline_access';

export function noahEnabled(env) {
  return !!(env.NOAH_AUTHORITY && env.NOAH_CLIENT_ID && env.NOAH_TENANT_ID && env.NOAH_CLIENT_SECRET && env.SESSION_SECRET);
}

// ---------------------------------------------------------------------------------------------------------------
// Routes: /auth/login, /auth/callback, /auth/logout
// ---------------------------------------------------------------------------------------------------------------

export async function handleAuth(req, url, env) {
  if (url.pathname === '/auth/logout') return logout(req, url, env);
  if (!noahEnabled(env)) return redirect('/app');
  if (url.pathname === '/auth/login') return login(req, url, env);
  if (url.pathname === '/auth/callback') return callback(req, url, env);
  return new Response('Not found', { status: 404 });
}

async function login(req, url, env) {
  const meta = await discovery(env);
  const tx = {
    state: randomString(24),
    nonce: randomString(24),
    verifier: randomString(48),
    returnTo: safeReturn(url.searchParams.get('returnTo')),
  };
  const auth = new URL(meta.authorization_endpoint);
  auth.search = new URLSearchParams({
    client_id: env.NOAH_CLIENT_ID,
    response_type: 'code',
    scope: SCOPE,
    redirect_uri: url.origin + '/auth/callback',
    state: tx.state,
    nonce: tx.nonce,
    code_challenge: await s256(tx.verifier),
    code_challenge_method: 'S256',
    // Only members of the ward's tenant may sign in; anyone else is refused on the identity server's page.
    acr_values: 'tenant:' + env.NOAH_TENANT_ID,
    ui_locales: 'es',
  }).toString();
  return redirect(auth.toString(), [cookie(TX, await seal(env, tx), TX_MAX_AGE)]);
}

async function callback(req, url, env) {
  const tx = await open(env, readCookie(req, TX));
  const clearTx = cookie(TX, '', 0);
  if (url.searchParams.get('error')) {
    return problem('No se pudo iniciar sesión',
      'El servidor de identidad no permitió la entrada (' + url.searchParams.get('error') + '). Si te acaban de dar acceso, revisa tu correo para crear tu contraseña.',
      [clearTx]);
  }
  if (!tx || !url.searchParams.get('code') || url.searchParams.get('state') !== tx.state) {
    // An old tab or a link opened twice: just start again.
    return redirect('/auth/login?returnTo=' + encodeURIComponent(tx?.returnTo || '/app'), [clearTx]);
  }

  const meta = await discovery(env);
  const res = await tokenRequest(env, meta, {
    grant_type: 'authorization_code',
    code: url.searchParams.get('code'),
    redirect_uri: url.origin + '/auth/callback',
    code_verifier: tx.verifier,
  });
  if (!res.ok) return problem('No se pudo iniciar sesión', 'El servidor de identidad no aceptó la entrada. Inténtalo de nuevo.', [clearTx]);
  const tokens = await res.json();

  // The ID token comes straight from the token endpoint over TLS with the client secret (OpenID Connect Core 3.1.3.7),
  // so its claims are checked here without its signature. The API checks the access token's signature on every call.
  const id = jwtPayload(tokens.id_token);
  const aud = Array.isArray(id?.aud) ? id.aud : [id?.aud];
  if (!id || id.nonce !== tx.nonce || trimSlash(id.iss) !== trimSlash(meta.issuer) || !aud.includes(env.NOAH_CLIENT_ID)
      || !tokens.access_token || !tokens.refresh_token) {
    return problem('No se pudo iniciar sesión', 'La respuesta del servidor de identidad no era válida. Inténtalo de nuevo.', [clearTx]);
  }

  const session = { rt: tokens.refresh_token, at: tokens.access_token, exp: now() + Number(tokens.expires_in || 3600) };
  return redirect(tx.returnTo, [
    clearTx,
    cookie(SESSION, await seal(env, session), SESSION_MAX_AGE),
    cookie(ID_TOKEN, await seal(env, tokens.id_token), SESSION_MAX_AGE),
  ]);
}

// "Salir": signs out this browser only. Its refresh token is revoked, its cookies are cleared, and the identity
// server's own session in this browser ends, so the next visit asks for the password again. Other devices keep theirs.
async function logout(req, url, env) {
  if (!noahEnabled(env)) return redirect('/cdn-cgi/access/logout');
  const cleared = [cookie(SESSION, '', 0), cookie(ID_TOKEN, '', 0), cookie(TX, '', 0)];
  let meta = null;
  try {
    meta = await discovery(env);
    const session = await open(env, readCookie(req, SESSION));
    if (session?.rt && meta.revocation_endpoint) {
      await fetch(meta.revocation_endpoint, {
        method: 'POST',
        headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
        body: new URLSearchParams({
          token: session.rt,
          token_type_hint: 'refresh_token',
          client_id: env.NOAH_CLIENT_ID,
          client_secret: env.NOAH_CLIENT_SECRET,
        }),
      });
    }
  } catch (e) {
    // The cookies are cleared either way.
  }
  const idToken = await open(env, readCookie(req, ID_TOKEN));
  if (meta?.end_session_endpoint && typeof idToken === 'string') {
    const end = new URL(meta.end_session_endpoint);
    end.search = new URLSearchParams({ id_token_hint: idToken, post_logout_redirect_uri: url.origin + '/' }).toString();
    return redirect(end.toString(), cleared);
  }
  return redirect('/', cleared);
}

// ---------------------------------------------------------------------------------------------------------------
// The session of a request
// ---------------------------------------------------------------------------------------------------------------

export function hasSessionCookie(req) {
  return !!readCookie(req, SESSION);
}

// { accessToken, setCookies } for a signed-in browser, renewing the access token when it is about to expire;
// { accessToken: null, setCookies } when there is no session (or it ended: the cookies are then cleared);
// { error: 'unavailable' } when the identity server could not be reached (the session is kept).
export async function currentSession(req, env) {
  const session = await open(env, readCookie(req, SESSION));
  if (!session?.rt) {
    return { accessToken: null, setCookies: readCookie(req, SESSION) ? [cookie(SESSION, '', 0), cookie(ID_TOKEN, '', 0)] : [] };
  }
  if (session.at && session.exp - now() > RENEW_BEFORE) return { accessToken: session.at, setCookies: [] };

  let res;
  try {
    res = await tokenRequest(env, await discovery(env), { grant_type: 'refresh_token', refresh_token: session.rt });
  } catch (e) {
    return { error: 'unavailable' };
  }
  if (res.status === 400 || res.status === 401) {
    // invalid_grant: the refresh token expired, was revoked ("Salir"), or the person lost access to the ward.
    return { accessToken: null, setCookies: [cookie(SESSION, '', 0), cookie(ID_TOKEN, '', 0)] };
  }
  if (!res.ok) return { error: 'unavailable' };
  const tokens = await res.json();
  const renewed = {
    rt: tokens.refresh_token || session.rt,
    at: tokens.access_token,
    exp: now() + Number(tokens.expires_in || 3600),
  };
  const setCookies = [cookie(SESSION, await seal(env, renewed), SESSION_MAX_AGE)];
  if (tokens.id_token) setCookies.push(cookie(ID_TOKEN, await seal(env, tokens.id_token), SESSION_MAX_AGE));
  return { accessToken: renewed.at, setCookies };
}

export function loginUrl(returnTo) {
  return '/auth/login?returnTo=' + encodeURIComponent(safeReturn(returnTo));
}

// ---------------------------------------------------------------------------------------------------------------
// Helpers
// ---------------------------------------------------------------------------------------------------------------

let cachedMeta = null;
let cachedMetaAt = 0;

async function discovery(env) {
  if (cachedMeta && Date.now() - cachedMetaAt < 3600_000 && cachedMeta._authority === env.NOAH_AUTHORITY) return cachedMeta;
  const res = await fetch(trimSlash(env.NOAH_AUTHORITY) + '/.well-known/openid-configuration');
  if (!res.ok) throw new Error('discovery ' + res.status);
  cachedMeta = { ...(await res.json()), _authority: env.NOAH_AUTHORITY };
  cachedMetaAt = Date.now();
  return cachedMeta;
}

function tokenRequest(env, meta, params) {
  return fetch(meta.token_endpoint, {
    method: 'POST',
    headers: { 'Content-Type': 'application/x-www-form-urlencoded', Accept: 'application/json' },
    body: new URLSearchParams({ ...params, client_id: env.NOAH_CLIENT_ID, client_secret: env.NOAH_CLIENT_SECRET }),
  });
}

// Only a path on this site, never another site ("//evil.com" or "https://...").
export function safeReturn(value) {
  return typeof value === 'string' && /^\/(?![\/\\])/.test(value) ? value : '/app';
}

function cookie(name, value, maxAge) {
  return `${name}=${value}; Path=/; Max-Age=${maxAge}; HttpOnly; Secure; SameSite=Lax`;
}

export function readCookie(req, name) {
  const header = req.headers.get('Cookie') || '';
  for (const part of header.split(';')) {
    const i = part.indexOf('=');
    if (i > 0 && part.slice(0, i).trim() === name) return part.slice(i + 1).trim();
  }
  return '';
}

function redirect(location, setCookies = []) {
  const headers = new Headers({ Location: location, 'Cache-Control': 'no-store' });
  for (const c of setCookies) headers.append('Set-Cookie', c);
  return new Response(null, { status: 302, headers });
}

function problem(title, message, setCookies = []) {
  const e = (s) => String(s).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
  const headers = new Headers({ 'Content-Type': 'text/html; charset=utf-8', 'Cache-Control': 'no-store' });
  for (const c of setCookies) headers.append('Set-Cookie', c);
  return new Response(`<!DOCTYPE html><html lang="es"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>${e(title)}</title><style>body{font-family:system-ui,sans-serif;max-width:32rem;margin:4rem auto;padding:0 1rem;line-height:1.5}a{color:#1f4e8c}</style></head>
<body><h1>${e(title)}</h1><p>${e(message)}</p><p><a href="/auth/login?returnTo=%2Fapp">Intentar de nuevo</a> · <a href="/">Inicio</a></p></body></html>`,
  { status: 400, headers });
}

const now = () => Math.floor(Date.now() / 1000);
const trimSlash = (s) => String(s || '').replace(/\/+$/, '');

function jwtPayload(jwt) {
  try {
    return JSON.parse(new TextDecoder().decode(b64urlDecode(String(jwt).split('.')[1])));
  } catch (e) {
    return null;
  }
}

function randomString(bytes) {
  return b64urlEncode(crypto.getRandomValues(new Uint8Array(bytes)));
}

async function s256(text) {
  return b64urlEncode(new Uint8Array(await crypto.subtle.digest('SHA-256', new TextEncoder().encode(text))));
}

function b64urlEncode(bytes) {
  let s = '';
  for (const b of bytes) s += String.fromCharCode(b);
  return btoa(s).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
}

function b64urlDecode(text) {
  const s = atob(text.replace(/-/g, '+').replace(/_/g, '/') + '==='.slice((text.length + 3) % 4));
  return Uint8Array.from(s, (c) => c.charCodeAt(0));
}

// AES-GCM with a key derived from SESSION_SECRET. A cookie that was changed, or sealed with another secret, opens as null.
const keys = new Map();
async function sessionKey(env) {
  if (!keys.has(env.SESSION_SECRET)) {
    const raw = await crypto.subtle.digest('SHA-256', new TextEncoder().encode('ysa14-session:' + env.SESSION_SECRET));
    keys.set(env.SESSION_SECRET, await crypto.subtle.importKey('raw', raw, 'AES-GCM', false, ['encrypt', 'decrypt']));
  }
  return keys.get(env.SESSION_SECRET);
}

export async function seal(env, value) {
  const iv = crypto.getRandomValues(new Uint8Array(12));
  const data = new TextEncoder().encode(JSON.stringify(value));
  const ct = new Uint8Array(await crypto.subtle.encrypt({ name: 'AES-GCM', iv }, await sessionKey(env), data));
  const out = new Uint8Array(iv.length + ct.length);
  out.set(iv);
  out.set(ct, iv.length);
  return b64urlEncode(out);
}

export async function open(env, sealed) {
  if (!sealed || !env.SESSION_SECRET) return null;
  try {
    const bytes = b64urlDecode(sealed);
    const plain = await crypto.subtle.decrypt({ name: 'AES-GCM', iv: bytes.slice(0, 12) }, await sessionKey(env), bytes.slice(12));
    return JSON.parse(new TextDecoder().decode(plain));
  } catch (e) {
    return null;
  }
}
