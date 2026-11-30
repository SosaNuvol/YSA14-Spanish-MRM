// Cloudflare Worker for the YSA 14 bishopric tool.
//
// The page in ./public is served as static assets. All data now lives in SQL Server (SOS_YSA14SP) behind the
// ASP.NET Core API in Source/, hosted on IIS and reached through a Cloudflare Tunnel. Until the API is in place,
// /api/* answers 503 so the page fails closed instead of showing anything.
//
// Cloudflare Access protects the whole hostname, so nobody reaches this Worker without signing in.

export default {
  async fetch(req, env) {
    const url = new URL(req.url);
    if (url.pathname.startsWith('/api/') || url.pathname.startsWith('/_blob/')) {
      return new Response(JSON.stringify({ error: 'unavailable' }), {
        status: 503,
        headers: { 'Content-Type': 'application/json', 'Cache-Control': 'no-store' },
      });
    }
    return env.ASSETS.fetch(req);
  },
};
