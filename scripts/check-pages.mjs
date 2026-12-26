// Syntax-checks the inline <script> blocks of public/*.html and the public/*.js files, so a typo (such as an
// unescaped apostrophe in a quoted string) can't break a whole page in production. Runs before `npm run deploy`.
import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import vm from 'node:vm';

const dir = new URL('../public/', import.meta.url).pathname;
let failed = 0;
function check(code, where) {
  try { new vm.Script(code, { filename: where }); }
  catch (e) { failed++; console.error(`${where}: ${e.message}`); }
}
for (const f of readdirSync(dir).filter(f => /\.(js|html)$/.test(f))) {
  const text = readFileSync(join(dir, f), 'utf8');
  if (f.endsWith('.js')) check(text, f);
  if (!f.endsWith('.html')) continue;
  const re = /<script(\s[^>]*)?>([\s\S]*?)<\/script>/g;
  let m, n = 0;
  while ((m = re.exec(text))) {
    const attrs = m[1] || '';
    if (/\bsrc=/.test(attrs) || /type="(application\/json|module)"/.test(attrs)) continue;
    check(m[2], `${f} <script> #${++n}`);
  }
}
if (failed) { console.error(`${failed} script(s) with syntax errors.`); process.exit(1); }
console.log('Page scripts OK.');
