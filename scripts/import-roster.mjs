// Turns a roster JSON file into SQL you can load into D1.
// Input: a JSON array of {id, given, surname, gender, age}. Keep that file out of git (it is member data).
// Usage:
//   node scripts/import-roster.mjs roster-members.json > roster.sql
//   npx wrangler d1 execute ysa14-mrm --remote --file roster.sql
import { readFileSync } from 'node:fs';

const file = process.argv[2];
if (!file) {
  console.error('Usage: node scripts/import-roster.mjs <roster.json>');
  process.exit(1);
}
const rows = JSON.parse(readFileSync(file, 'utf8'));
const q = (s) => "'" + String(s).replace(/'/g, "''") + "'";
const now = Date.now();
for (const r of rows) {
  const { id, ...data } = r;
  if (!/^[A-Za-z0-9_.~:@+-]{1,200}$/.test(id)) throw new Error('Bad id: ' + id);
  // INSERT OR IGNORE keeps any phone, email or photo already added for that person.
  console.log(`INSERT OR IGNORE INTO docs (col, id, data, updated) VALUES ('members', ${q(id)}, ${q(JSON.stringify(data))}, ${now});`);
}
