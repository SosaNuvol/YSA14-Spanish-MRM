// Sync the callings with LCR (view "lcrsync", from the Llamamientos tab; SuperAdmin and Admin only, like callings).
//
// LCR (Leader and Clerk Resources) has no export for "Callings by Organization", so the bishopric copies that page
// (Ctrl+A, Ctrl+C on https://lcr.churchofjesuschrist.org/mlt/orgs?lang=eng) and pastes it here. Nothing leaves the
// browser except the changes the person approves, which go through the same API as the callings board:
//
//   1. parse()   reads the pasted page into rows: organization, group, calling, person, sustained date.
//   2. Callings that LCR has and the catalog does not are settled first: add them to the catalog (in a group the page
//      suggests), say which catalog calling they are (its English name becomes LCR's name, so the next sync matches it
//      by itself), or ignore them (remembered in this browser).
//   3. plan()    compares LCR with the app's callings and lists the changes, each with a checkbox:
//        - add:      someone LCR shows in a calling who is not serving in it in the app;
//        - complete: a board card (in progress) for that same person and calling: it is marked done;
//        - since:    the app has no "since" date and LCR has the sustained date;
//        - seats:    LCR has more people in a calling than the catalog allows: the seats go up;
//        - release:  the app shows someone serving in a calling LCR tracks, and LCR no longer shows them.
//      Callings that exist only in the app (no LCR calling has their name) are never touched. Cards still in
//      progress on the board are never changed, except to be marked done when LCR shows the calling held.
//   4. apply     saves the checked changes, then records them in the sync history (/api/sync-runs), which shows what
//      each sync added, changed or released, for callings and for member imports.
//
// index.html calls window.ysaLcr.render(el, ctx) with its own state and helpers (see lcrCtx() there).
(function () {
  const L = {
    es: {
      title: 'Sincronizar con LCR',
      back: '← Llamamientos',
      intro: 'Compara los llamamientos de LCR con los de la app. Nada cambia hasta que marques los cambios y pulses Aplicar.',
      step1: '1. Copia la página de LCR',
      how: 'Abre «Llamamientos por organización» en LCR (en inglés), selecciona todo (Ctrl+A) y cópialo (Ctrl+C). Luego pégalo aquí (Ctrl+V).',
      open: 'Abrir LCR',
      paste: 'Pega aquí la página de LCR',
      compare: 'Comparar',
      none: 'No se encontraron llamamientos en el texto. Copia la página «Llamamientos por organización» de LCR en inglés, completa.',
      read: (f, v) => `LCR: ${f} llamamientos con persona, ${v} vacantes.`,
      step2: '2. Llamamientos de LCR que no están en el catálogo',
      step2Help: 'Decide qué hacer con cada uno. «Es…» cambia el nombre en inglés de ese llamamiento al de LCR, para que la próxima vez se reconozca solo.',
      people: (n) => (n === 1 ? '1 persona' : `${n} personas`),
      newIn: 'Agregar al catálogo en',
      isNode: 'Es…',
      ignore: 'Ignorar',
      saveCat: 'Guardar en el catálogo y seguir',
      step3: '3. Cambios',
      noChanges: 'La app ya coincide con LCR. No hay cambios.',
      ok: (n) => `${n} llamamientos ya coinciden.`,
      onlyApp: (n) => `${n} llamamientos de la app no existen en LCR y se dejan como están.`,
      ignored: (n) => `${n} llamamientos de LCR ignorados.`,
      unignore: 'Volver a mostrarlos',
      groups: {
        add: 'Agregar como sirviendo',
        complete: 'Marcar como terminado en el tablero',
        since: 'Poner la fecha «desde»',
        seats: 'Aumentar los lugares del llamamiento',
        release: 'Relevar (LCR ya no los muestra)',
      },
      all: 'Todos',
      noMember: 'no está en Miembros: se guarda solo el nombre',
      pickMember: 'Varios miembros coinciden; elige',
      nameOnly: '(solo el nombre)',
      sustained: 'sostenido',
      seatsTo: (a, b) => `de ${a} a ${b}`,
      sinceTo: (d) => `desde ${d}`,
      apply: (n) => `Aplicar ${n} cambios`,
      applying: (i, n) => `Guardando ${i} de ${n}…`,
      done: (n) => `Listo: ${n} cambios guardados. Quedan en el historial.`,
      partial: (n, e) => `${n} cambios guardados; ${e} no se pudieron guardar.`,
      err: 'No se pudo guardar',
      history: 'Historial de sincronización',
      historyHelp: 'Lo que cada sincronización agregó, cambió o relevó: llamamientos desde esta pantalla y miembros desde el script de importación.',
      noHistory: 'Todavía no hay sincronizaciones.',
      by: 'por',
      sources: { 'lcr-callings': 'Llamamientos (LCR)', 'lcr-members': 'Miembros (LCR)', roster: 'Miembros (lista)' },
      actions: { added: 'Agregado', updated: 'Cambiado', released: 'Relevado', completed: 'Terminado', deactivated: 'Desactivado', missing: 'No está en el reporte', catalog: 'Catálogo' },
      changes: (n) => (n === 1 ? '1 cambio' : `${n} cambios`),
      show: 'Ver',
      hide: 'Ocultar',
      histErr: 'No se pudo cargar el historial.',
    },
    en: {
      title: 'Sync with LCR',
      back: '← Callings',
      intro: 'Compares the callings in LCR with the app. Nothing changes until you check the changes and press Apply.',
      step1: '1. Copy the LCR page',
      how: 'Open "Callings by Organization" in LCR (in English), select everything (Ctrl+A) and copy it (Ctrl+C). Then paste it here (Ctrl+V).',
      open: 'Open LCR',
      paste: 'Paste the LCR page here',
      compare: 'Compare',
      none: 'No callings found in the text. Copy the whole "Callings by Organization" page of LCR, in English.',
      read: (f, v) => `LCR: ${f} callings with a person, ${v} vacant.`,
      step2: '2. LCR callings that are not in the catalog',
      step2Help: 'Decide what to do with each one. "It is…" changes that calling\'s English name to LCR\'s, so it is recognized by itself next time.',
      people: (n) => (n === 1 ? '1 person' : `${n} people`),
      newIn: 'Add to the catalog in',
      isNode: 'It is…',
      ignore: 'Ignore',
      saveCat: 'Save to the catalog and continue',
      step3: '3. Changes',
      noChanges: 'The app already matches LCR. No changes.',
      ok: (n) => `${n} callings already match.`,
      onlyApp: (n) => `${n} app callings do not exist in LCR and are left as they are.`,
      ignored: (n) => `${n} LCR callings ignored.`,
      unignore: 'Show them again',
      groups: {
        add: 'Add as serving',
        complete: 'Mark done on the board',
        since: 'Set the "since" date',
        seats: 'Raise the calling\'s seats',
        release: 'Release (LCR no longer shows them)',
      },
      all: 'All',
      noMember: 'not in Members: only the name is saved',
      pickMember: 'Several members match; pick one',
      nameOnly: '(name only)',
      sustained: 'sustained',
      seatsTo: (a, b) => `from ${a} to ${b}`,
      sinceTo: (d) => `since ${d}`,
      apply: (n) => `Apply ${n} changes`,
      applying: (i, n) => `Saving ${i} of ${n}…`,
      done: (n) => `Done: ${n} changes saved. They are in the history.`,
      partial: (n, e) => `${n} changes saved; ${e} could not be saved.`,
      err: 'Could not save',
      history: 'Sync history',
      historyHelp: 'What each sync added, changed or released: callings from this screen and members from the import script.',
      noHistory: 'No syncs yet.',
      by: 'by',
      sources: { 'lcr-callings': 'Callings (LCR)', 'lcr-members': 'Members (LCR)', roster: 'Members (roster)' },
      actions: { added: 'Added', updated: 'Changed', released: 'Released', completed: 'Done', deactivated: 'Deactivated', missing: 'Not in the report', catalog: 'Catalog' },
      changes: (n) => (n === 1 ? '1 change' : `${n} changes`),
      show: 'Show',
      hide: 'Hide',
      histErr: 'Could not load the history.',
    },
  };

  const LCR_URL = 'https://lcr.churchofjesuschrist.org/mlt/orgs?lang=eng';
  const IGNORE_KEY = 'lcr-ignore';
  // LCR lists the bishop as Priests Quorum President, and the bishopric again as the Aaronic Priesthood presidency.
  const EX_OFFICIO = ['priests quorum president'];

  /* ---------- text helpers ---------- */
  // Lower case, no accents, words joined by '-' (the same slug as Import-LcrReports.ps1).
  const slug = (s) => String(s || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '');
  const words = (s) => slug(s).split('-').filter(Boolean);
  const norm = (s) => words(s).join(' ');

  const MONTHS = { jan: 1, ene: 1, feb: 2, mar: 3, apr: 4, abr: 4, may: 5, jun: 6, jul: 7, aug: 8, ago: 8, sep: 9, set: 9, oct: 10, nov: 11, dec: 12, dic: 12 };
  // "23 Aug 2026" (or "23 ago 2026", or 2026-08-23) to 2026-08-23; null when it is not a date.
  function parseDate(s) {
    const t = String(s || '').trim();
    let m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(t);
    if (m) return t;
    m = /^(\d{1,2})\s+([A-Za-zÀ-ÿ]{3,})\.?\s+(\d{4})$/.exec(t);
    if (!m) return null;
    const mo = MONTHS[slug(m[2]).slice(0, 3)];
    if (!mo) return null;
    return `${m[3]}-${String(mo).padStart(2, '0')}-${String(m[1]).padStart(2, '0')}`;
  }

  /* ---------- 1. parse the pasted LCR page ---------- */
  const NOISE = [/^add calling$/i, /^no callings$/i, /^custom calling$/i, /^print$/i, /^options$/i, /^columns$/i, /^this class is split from/i, /^send feedback$/i, /^attendance rolls$/i];
  const isHeader = (l) => /^calling\s+name\s+sustained/i.test(l);
  const isCount = (l) => /^count:\s*\d+/i.test(l);
  const isVacant = (l) => /^calling vacant$/i.test(l);

  /**
   * Reads LCR's "Callings by Organization" page, copied as text, into rows:
   * { org, group, calling, custom, person (as LCR shows it, "Surnames, Given") or null when vacant, sustained (yyyy-mm-dd) }.
   * Also takes a JSON array of rows with those fields.
   */
  function parse(text) {
    const raw = String(text || '').trim();
    if (raw.startsWith('[')) {
      try {
        return JSON.parse(raw).filter((r) => r && r.calling).map((r) => ({
          org: String(r.org || ''), group: String(r.group || r.org || ''), calling: String(r.calling),
          custom: !!r.custom, person: r.person ? String(r.person) : null, sustained: parseDate(r.sustained),
        }));
      } catch (_) { return []; }
    }
    let lines = raw.split(/\r?\n/).map((l) => l.replace(/\t+/g, ' ').trim()).filter(Boolean);
    // Copying the whole page brings the site's menus too: start after LCR's note above the first organization.
    const start = lines.findIndex((l) => /^when calling a new leader/i.test(l));
    if (start >= 0) lines = lines.slice(start + 1);

    const rows = [];
    let org = '', heads = [], tabsAt = -1;
    for (let i = 0; i < lines.length; i++) {
      const l = lines[i];
      if (isCount(l) || /^add calling$/i.test(l) || /^no callings$/i.test(l)) {
        // An organization whose first group is empty ("Other Callings", "Church Magazines", "No Callings").
        if (tabsAt > 0) org = heads[tabsAt - 1];
        else if (heads.length >= 2) org = heads[0];
        heads = []; tabsAt = -1;
        continue;
      }
      // An organization's page tabs ("Callings", "Members", "Ministering") follow its name.
      if (/^callings$/i.test(l) && /^members$/i.test(lines[i + 1] || '')) { tabsAt = heads.length; i++; if (/^ministering$/i.test(lines[i + 1] || '') && !isHeader(lines[i + 2] || '')) i++; continue; }
      if (NOISE.some((r) => r.test(l))) continue;
      if (!isHeader(l)) { heads.push(l); continue; }

      // The table's header: the heading lines before it name the organization and the group.
      if (tabsAt > 0) org = heads[tabsAt - 1];
      else if (heads.length >= 2) org = heads[0];
      else if (!org && heads.length) org = heads[0];
      const group = heads.length ? heads[heads.length - 1] : org;
      heads = []; tabsAt = -1;

      // Rows until "Count: N": calling, [Custom Calling], then "Calling Vacant" or a person and their sustained date.
      for (i++; i < lines.length && !isCount(lines[i]); i++) {
        const calling = lines[i];
        if (/^add calling$/i.test(calling) || isHeader(calling)) { i--; break; }
        const row = { org, group, calling, custom: false, person: null, sustained: null };
        if (/^custom calling$/i.test(lines[i + 1] || '')) { row.custom = true; i++; }
        const next = lines[i + 1] || '';
        if (isVacant(next)) { i++; }
        else if (next && !isCount(next)) {
          i++;
          // A date can sit on the person's line when the cells were copied side by side.
          const m = /^(.*?)\s+(\d{1,2}\s+[A-Za-zÀ-ÿ]{3,}\.?\s+\d{4})$/.exec(next);
          if (m && parseDate(m[2])) { row.person = m[1].trim(); row.sustained = parseDate(m[2]); }
          else {
            row.person = next;
            const d = parseDate(lines[i + 1]);
            if (d) { row.sustained = d; i++; }
          }
        }
        rows.push(row);
      }
    }
    return rows;
  }

  /* ---------- matching ---------- */
  // "Surnames, Given" to { given, surnames }.
  function splitName(name) {
    const s = String(name || ''), i = s.indexOf(',');
    return i < 0 ? { given: s.trim(), surnames: '' } : { given: s.slice(i + 1).trim(), surnames: s.slice(0, i).trim() };
  }
  const sub = (a, b) => a.length > 0 && a.every((w) => b.includes(w));

  /**
   * The member LCR names, in the order Import-LcrReports.ps1 uses: the full name; then every word LCR shows inside the
   * member's given names and surnames (LCR's calling pages often shorten names); then the preferred name; then the
   * name with the halves swapped. Returns { member } or { candidates } (several, or none).
   */
  function matchMember(person, members) {
    const { given, surnames } = splitName(person);
    const key = slug(given + ' ' + surnames);
    const g = words(given), s = words(surnames);
    const tries = [
      (m) => slug((m.given || '') + ' ' + (m.surname || '')) === key,
      (m) => sub(g, words(m.given)) && sub(s, words(m.surname)),
      (m) => sub(g, words(m.pref).concat(words(m.given))) && sub(s, words(m.surname)),
      (m) => sub(s, words(m.given)) && sub(g, words(m.surname)),
    ];
    for (const ok of tries) {
      const found = members.filter(ok);
      if (found.length === 1) return { member: found[0] };
      if (found.length > 1) return { candidates: found };
    }
    return { candidates: [] };
  }

  /** The catalog node for an LCR calling: by its English or Spanish name; between several, the one in the LCR organization. */
  function matchNode(row, cat) {
    const name = norm(row.calling);
    let found = cat.filter((n) => n.type === 'calling' && (norm(n.nameEn) === name || norm(n.nameEs) === name));
    if (found.length > 1) {
      const top = (n) => { let x = n, k = 0; while (x && x.parent && k++ < 50) x = cat.find((c) => c.code === x.parent); return x; };
      const inOrg = (n) => { const t = top(n); return t && [row.org, row.group].some((o) => o && (norm(t.nameEn) === norm(o) || norm(t.nameEs) === norm(o))); };
      const narrowed = found.filter(inOrg);
      if (narrowed.length) found = narrowed;
      const active = found.filter((n) => n.active);
      if (active.length) found = active;
    }
    return found.length === 1 ? found[0] : null;
  }

  /** The top-level group (or any group) whose name is the LCR group's or organization's: where a new calling goes. */
  function suggestGroup(row, cat) {
    const groups = cat.filter((n) => n.type === 'group' && n.active);
    for (const o of [row.group, row.org]) {
      const g = groups.find((n) => norm(n.nameEn) === norm(o) || norm(n.nameEs) === norm(o));
      if (g) return g.code;
    }
    return groups.some((n) => n.code === 'other') ? 'other' : (groups[0] && groups[0].code) || '';
  }

  /** A catalog calling whose English name ends LCR's longer name ("Ward Temple and Family History Consultant" is
   *  "Family History Consultant"): offered as "It is…" instead of a new calling. */
  function suggestNode(row, cat) {
    const name = ' ' + norm(row.calling);
    const found = cat.filter((n) => n.type === 'calling' && n.active && norm(n.nameEn).length > 3 && name.endsWith(' ' + norm(n.nameEn)));
    return found.length === 1 ? found[0].code : '';
  }

  const keyOf = (row) => norm(row.org) + ' › ' + norm(row.calling);

  /* ---------- 3. the plan ---------- */
  /**
   * Compares the LCR rows with the app. ctx: { callings, cat, members, ignore (Set of keyOf) }.
   * Returns { items, unknown, ok, onlyApp, ignored }: items are the changes; unknown the LCR callings (with people)
   * the catalog does not have, one entry per organization and calling name.
   */
  function plan(rows, ctx) {
    const { callings, cat, members } = ctx;
    const ignore = ctx.ignore || new Set();
    const serving = (c) => c.kind !== 'release' && c.done && !c.released;
    const sameName = (a, b) => slug(a) === slug(b);

    // Drop the same person twice in the same calling (the bishopric is listed again under the Aaronic Priesthood).
    const seen = new Set(), filled = [], vacant = [];
    let ignored = 0;
    for (const r of rows) {
      if (!r.person) { vacant.push(r); continue; }
      const k = norm(r.calling) + '|' + slug(r.person);
      if (seen.has(k)) continue;
      seen.add(k);
      if (ignore.has(keyOf(r)) || EX_OFFICIO.includes(norm(r.calling))) { ignored++; continue; }
      filled.push(r);
    }

    const unknownMap = new Map();
    const lcrByNode = new Map();
    const tracked = new Set();
    for (const r of vacant) { const n = matchNode(r, cat); if (n) tracked.add(n.code); }
    for (const r of filled) {
      const n = matchNode(r, cat);
      if (!n) {
        const k = keyOf(r);
        if (!unknownMap.has(k)) unknownMap.set(k, { key: k, org: r.org, group: r.group, calling: r.calling, custom: r.custom, people: 0, suggest: suggestGroup(r, cat), node: suggestNode(r, cat) });
        unknownMap.get(k).people++;
        continue;
      }
      tracked.add(n.code);
      const who = matchMember(r.person, members);
      const entry = { row: r, node: n, member: who.member || null, candidates: who.candidates || [] };
      if (!lcrByNode.has(n.code)) lcrByNode.set(n.code, []);
      lcrByNode.get(n.code).push(entry);
    }

    const items = [];
    let ok = 0;
    const isPerson = (c, e) => (e.member ? c.memberId === e.member.id : !c.memberId && sameName(c.name, displayName(e.row.person)));
    for (const [code, list] of lcrByNode) {
      const node = list[0].node;
      for (const e of list) {
        const cur = callings.find((c) => c.nodeCode === code && serving(c) && isPerson(c, e));
        if (cur) {
          if (!cur.since && e.row.sustained) items.push({ type: 'since', entry: e, calling: cur });
          else ok++;
          continue;
        }
        const card = callings.find((c) => c.nodeCode === code && c.kind !== 'release' && !c.done && isPerson(c, e));
        items.push(card ? { type: 'complete', entry: e, calling: card } : { type: 'add', entry: e });
      }
      if (list.length > (node.seats || 1)) items.push({ type: 'seats', node, to: list.length });
    }
    for (const c of callings) {
      if (!serving(c) || !c.nodeCode || !tracked.has(c.nodeCode)) continue;
      const list = lcrByNode.get(c.nodeCode) || [];
      if (!list.some((e) => isPerson(c, e))) items.push({ type: 'release', calling: c });
    }
    const onlyApp = callings.filter((c) => serving(c) && (!c.nodeCode || !tracked.has(c.nodeCode))).length;
    items.forEach((it, i) => { it.id = 'i' + i; it.on = true; });
    return { items, unknown: [...unknownMap.values()], ok, onlyApp, ignored, filled: filled.length, vacant: vacant.length };
  }

  // "Sosa, Andres" -> "Andres Sosa".
  function displayName(person) { const { given, surnames } = splitName(person); return (given + ' ' + surnames).trim(); }

  /* ---------- the screen ---------- */
  let state = { text: '', rows: null, plan: null, choices: {}, busy: false, msg: '', hist: null, open: {} };

  function loadIgnore() { try { return new Set(JSON.parse(localStorage.getItem(IGNORE_KEY) || '[]')); } catch (_) { return new Set(); } }
  function saveIgnore(set) { try { localStorage.setItem(IGNORE_KEY, JSON.stringify([...set])); } catch (_) { /* private mode */ } }

  function render(el, ctx) {
    const T = L[ctx.lang] || L.es, esc = ctx.esc;
    const recompute = () => {
      state.plan = state.rows ? plan(state.rows, { callings: ctx.S.callings, cat: ctx.CAT, members: ctx.S.members, ignore: loadIgnore() }) : null;
    };
    if (state.rows && !state.plan) recompute();
    const p = state.plan;
    const nodeLabel = (n) => ctx.nPathText(n.code, true);
    const personLabel = (e) => (e.member ? ctx.mFull(e.member) : displayName(e.row.person));
    const callingPerson = (c) => { const m = ctx.mById(c.memberId); return m ? ctx.mFull(m) : c.name || ''; };

    let html = `<div class="bar"><h2>${esc(T.title)}</h2><a class="small" href="#callings">${esc(T.back)}</a></div>
      <p class="small mut">${esc(T.intro)}</p>
      <section class="lcr-step"><h3>${esc(T.step1)}</h3><p class="small">${esc(T.how)} <a href="${LCR_URL}" target="_blank" rel="noopener">${esc(T.open)} ↗</a></p>
      <textarea id="lcr-text" rows="5" placeholder="${esc(T.paste)}">${esc(state.text)}</textarea>
      <div class="row" style="margin-top:8px"><button class="pri" id="lcr-cmp">${esc(T.compare)}</button>${state.rows ? ` <span class="small mut">${esc(state.rows.length ? T.read(p.filled, p.vacant) : T.none)}</span>` : ''}</div></section>`;

    if (p && state.rows.length) {
      if (p.unknown.length) {
        const groups = ctx.CAT.filter((n) => n.type === 'group' && n.active).sort((a, b) => nodeLabel(a).localeCompare(nodeLabel(b)));
        const nodes = ctx.CAT.filter((n) => n.type === 'calling' && n.active).sort((a, b) => nodeLabel(a).localeCompare(nodeLabel(b)));
        html += `<section class="lcr-step"><h3>${esc(T.step2)}</h3><p class="small mut">${esc(T.step2Help)}</p><div class="lcr-list">`;
        for (const u of p.unknown) {
          const ch = state.choices[u.key] || (state.choices[u.key] = { act: u.node ? 'link' : 'new', group: u.suggest, node: u.node });
          html += `<div class="lcr-row"><div><b>${esc(u.calling)}</b> <span class="small mut">${esc(u.org)}${u.group && u.group !== u.org ? ' › ' + esc(u.group) : ''} · ${esc(T.people(u.people))}</span></div>
            <div class="lcr-ch"><select data-u="${esc(u.key)}" data-f="act">
              <option value="new" ${ch.act === 'new' ? 'selected' : ''}>${esc(T.newIn)}</option>
              <option value="link" ${ch.act === 'link' ? 'selected' : ''}>${esc(T.isNode)}</option>
              <option value="ignore" ${ch.act === 'ignore' ? 'selected' : ''}>${esc(T.ignore)}</option></select>
            ${ch.act === 'new' ? `<select data-u="${esc(u.key)}" data-f="group">${groups.map((g) => `<option value="${esc(g.code)}" ${g.code === ch.group ? 'selected' : ''}>${esc(nodeLabel(g))}</option>`).join('')}</select>` : ''}
            ${ch.act === 'link' ? `<select data-u="${esc(u.key)}" data-f="node"><option value="">—</option>${nodes.map((n) => `<option value="${esc(n.code)}" ${n.code === ch.node ? 'selected' : ''}>${esc(nodeLabel(n))}</option>`).join('')}</select>` : ''}</div></div>`;
        }
        html += `</div><div class="row" style="margin-top:8px"><button class="pri" id="lcr-cat" ${state.busy ? 'disabled' : ''}>${esc(T.saveCat)}</button></div></section>`;
      } else {
        const on = p.items.filter((i) => i.on).length;
        html += `<section class="lcr-step"><h3>${esc(T.step3)}</h3><p class="small mut">${esc(T.ok(p.ok))} ${esc(T.onlyApp(p.onlyApp))}${p.ignored ? ' ' + esc(T.ignored(p.ignored)) + (loadIgnore().size ? ` <a href="#" id="lcr-unig">${esc(T.unignore)}</a>` : '') : ''}</p>`;
        if (!p.items.length) html += `<div class="empty">${esc(T.noChanges)}</div>`;
        for (const type of ['add', 'complete', 'since', 'seats', 'release']) {
          const list = p.items.filter((i) => i.type === type);
          if (!list.length) continue;
          html += `<h4 class="lcr-g"><label><input type="checkbox" data-all="${type}" ${list.every((i) => i.on) ? 'checked' : ''}> ${esc(T.groups[type])} (${list.length})</label></h4><div class="lcr-list">`;
          for (const it of list) {
            let line = '';
            if (type === 'seats') line = `<b>${esc(nodeLabel(it.node))}</b> <span class="small mut">${esc(T.seatsTo(it.node.seats || 1, it.to))}</span>`;
            else if (type === 'release') line = `<b>${esc(callingPerson(it.calling))}</b> · ${esc(ctx.nPathText(it.calling.nodeCode, true))}${it.calling.since ? ` <span class="small mut">${esc(T.sinceTo(ctx.fmtD(it.calling.since)))}</span>` : ''}`;
            else {
              const e = it.entry;
              let who = `<b>${esc(personLabel(e))}</b>`;
              if (!e.member && e.candidates.length) {
                who = `<select data-pick="${esc(it.id)}"><option value="">${esc(displayName(e.row.person))} ${esc(T.nameOnly)}</option>${e.candidates.map((m) => `<option value="${esc(m.id)}">${esc(ctx.mFull(m))}</option>`).join('')}</select> <span class="small mut">${esc(T.pickMember)}</span>`;
              } else if (!e.member) who += ` <span class="tag warn">${esc(T.noMember)}</span>`;
              line = `${who} · ${esc(nodeLabel(e.node))}${e.row.sustained ? ` <span class="small mut">${esc(T.sustained)} ${esc(ctx.fmtD(e.row.sustained))}</span>` : ''}`;
            }
            html += `<label class="lcr-row lcr-it"><input type="checkbox" data-it="${esc(it.id)}" ${it.on ? 'checked' : ''}><span>${line}</span></label>`;
          }
          html += '</div>';
        }
        if (p.items.length) html += `<div class="row" style="margin-top:12px"><button class="pri" id="lcr-apply" ${state.busy || !on ? 'disabled' : ''}>${esc(T.apply(on))}</button></div>`;
        html += '</section>';
      }
    }
    if (state.msg) html += `<p class="small"><b>${esc(state.msg)}</b></p>`;

    // The history.
    html += `<section class="lcr-step"><h3>${esc(T.history)}</h3><p class="small mut">${esc(T.historyHelp)}</p><div id="lcr-hist">${histHtml(T, ctx)}</div></section>`;
    el.innerHTML = html;

    const rerender = () => render(el, ctx);
    el.querySelector('#lcr-text').oninput = (e) => { state.text = e.target.value; };
    el.querySelector('#lcr-cmp').onclick = () => {
      state.text = el.querySelector('#lcr-text').value;
      state.rows = parse(state.text);
      state.choices = {};
      state.msg = '';
      recompute();
      rerender();
    };
    el.querySelectorAll('[data-u]').forEach((s) => (s.onchange = () => { state.choices[s.dataset.u][s.dataset.f] = s.value; rerender(); }));
    const unig = el.querySelector('#lcr-unig');
    if (unig) unig.onclick = (e) => { e.preventDefault(); saveIgnore(new Set()); recompute(); rerender(); };
    el.querySelectorAll('[data-it]').forEach((c) => (c.onchange = () => { const it = p.items.find((x) => x.id === c.dataset.it); if (it) it.on = c.checked; rerender(); }));
    el.querySelectorAll('[data-all]').forEach((c) => (c.onchange = () => { p.items.filter((i) => i.type === c.dataset.all).forEach((i) => (i.on = c.checked)); rerender(); }));
    el.querySelectorAll('[data-pick]').forEach((s) => (s.onchange = () => {
      const it = p.items.find((x) => x.id === s.dataset.pick);
      if (it) it.entry.picked = s.value ? it.entry.candidates.find((m) => m.id === s.value) : null;
    }));
    const catBtn = el.querySelector('#lcr-cat');
    if (catBtn) catBtn.onclick = () => saveCatalog(T, ctx).then(rerender);
    const applyBtn = el.querySelector('#lcr-apply');
    if (applyBtn) applyBtn.onclick = () => apply(T, ctx, rerender).then(rerender);
    el.querySelectorAll('[data-run]').forEach((b) => (b.onclick = () => openRun(b.dataset.run, ctx).then(rerender)));
    if (!state.hist) loadHistory(ctx).then(rerender);
  }

  /* ---------- 2. settle the unknown callings ---------- */
  async function saveCatalog(T, ctx) {
    state.busy = true;
    const ignore = loadIgnore();
    const changes = [];
    try {
      for (const u of state.plan.unknown) {
        const ch = state.choices[u.key];
        if (ch.act === 'ignore') { ignore.add(u.key); continue; }
        if (ch.act === 'link') {
          const n = ctx.CAT.find((x) => x.code === ch.node);
          if (!n) continue;
          const before = n.nameEn;
          await ctx.saveNode({ ...n, nameEn: u.calling.slice(0, 150) });
          changes.push({ entity: 'catalog', action: 'catalog', target: n.code, label: n.nameEs, details: `${before} → ${u.calling}` });
        } else {
          const code = 'n_' + crypto.randomUUID().replace(/-/g, '').slice(0, 16);
          const name = u.calling.slice(0, 150);
          await ctx.saveNode({ code, parent: ch.group || 'other', type: 'calling', nameEs: name, nameEn: name, seats: Math.min(50, Math.max(1, u.people)), active: true });
          changes.push({ entity: 'catalog', action: 'added', target: code, label: name, details: ctx.nPathText(ch.group || 'other', true) });
        }
      }
      saveIgnore(ignore);
      await ctx.reloadCatalog();
      if (changes.length) state.pendingLog = (state.pendingLog || []).concat(changes);
    } catch (e) {
      ctx.toast(T.err);
      await ctx.reloadCatalog();
    }
    state.busy = false;
    state.plan = null;
  }

  /* ---------- 4. apply the checked changes ---------- */
  async function apply(T, ctx, rerender) {
    const todo = state.plan.items.filter((i) => i.on);
    state.busy = true;
    const today = ctx.today();
    const log = state.pendingLog || [];
    let saved = 0, failed = 0;
    const who = (e) => e.picked || e.member;
    const label = (name, code) => `${name} · ${ctx.nPathText(code, true)}`;
    // Seats first, so the new callings fit.
    todo.sort((a, b) => (a.type === 'seats' ? -1 : 0) - (b.type === 'seats' ? -1 : 0));
    for (let i = 0; i < todo.length; i++) {
      const it = todo[i];
      state.msg = T.applying(i + 1, todo.length);
      rerender();
      try {
        if (it.type === 'seats') {
          await ctx.saveNode({ ...it.node, seats: Math.min(50, it.to) });
          log.push({ entity: 'catalog', action: 'updated', target: it.node.code, label: ctx.nPathText(it.node.code, true), details: `seats: ${it.node.seats || 1} → ${Math.min(50, it.to)}` });
        } else if (it.type === 'add') {
          const e = it.entry, m = who(e);
          const c = { id: ctx.uid('callings'), kind: 'call', stage: 'setapart', nodeCode: e.node.code, position: e.node.nameEs,
            memberId: m ? m.id : undefined, name: m ? undefined : displayName(e.row.person),
            done: true, doneAt: today, since: e.row.sustained || today, updated: Date.now() };
          await ctx.save(c);
          log.push({ entity: 'calling', action: 'added', target: c.id, label: label(m ? ctx.mFull(m) : c.name, e.node.code), details: e.row.sustained ? `since ${e.row.sustained}` : '' });
        } else if (it.type === 'complete') {
          const c = it.calling, e = it.entry, stage = c.stage;
          c.stage = 'setapart'; c.done = true; c.doneAt = today; c.since = e.row.sustained || c.since || today; c.updated = Date.now();
          await ctx.save(c);
          log.push({ entity: 'calling', action: 'completed', target: c.id, label: label(ctx.personOf(c), c.nodeCode), details: `stage: ${stage} → done; since ${c.since}` });
        } else if (it.type === 'since') {
          const c = it.calling;
          c.since = it.entry.row.sustained; c.updated = Date.now();
          await ctx.save(c);
          log.push({ entity: 'calling', action: 'updated', target: c.id, label: label(ctx.personOf(c), c.nodeCode), details: `since: → ${c.since}` });
        } else if (it.type === 'release') {
          const c = it.calling;
          c.released = true; c.releasedAt = today; delete c.relPending; c.updated = Date.now();
          await ctx.save(c);
          log.push({ entity: 'calling', action: 'released', target: c.id, label: label(ctx.personOf(c), c.nodeCode), details: `released ${today}` });
        }
        saved++;
      } catch (e) {
        failed++;
      }
    }
    if (log.length) {
      try { await ctx.recordRun({ source: 'lcr-callings', changes: log }); state.pendingLog = []; state.hist = null; }
      catch (_) { /* the changes are saved; only the history entry failed */ }
    }
    state.busy = false;
    state.msg = failed ? T.partial(saved, failed) : T.done(saved);
    state.plan = null;
  }

  /* ---------- history ---------- */
  async function loadHistory(ctx) {
    try { state.hist = await ctx.listRuns(); } catch (_) { state.hist = { error: true }; }
  }
  async function openRun(id, ctx) {
    if (state.open[id]) { delete state.open[id]; return; }
    try { state.open[id] = await ctx.getRun(id); } catch (_) { state.open[id] = { error: true }; }
  }
  function histHtml(T, ctx) {
    const esc = ctx.esc, h = state.hist;
    if (!h) return '…';
    if (h.error) return `<div class="small mut">${esc(T.histErr)}</div>`;
    if (!h.length) return `<div class="small mut">${esc(T.noHistory)}</div>`;
    return h.map((r) => {
      const counts = Object.entries(r.counts || {}).filter(([, n]) => n).map(([a, n]) => `${T.actions[a] || a}: ${n}`).join(' · ');
      const open = state.open[r.id];
      let body = '';
      if (open && open.error) body = `<div class="small mut">${esc(T.histErr)}</div>`;
      else if (open) {
        body = `<table class="lcr-tbl"><tbody>${(open.changes || []).map((c) => `<tr><td><span class="tag alt">${esc(T.actions[c.action] || c.action)}</span></td><td>${esc(c.label)}</td><td class="small mut">${esc(c.details || '')}</td></tr>`).join('')}</tbody></table>`;
      }
      const when = new Date(r.at).toLocaleString(ctx.lang === 'es' ? 'es' : 'en-US', { dateStyle: 'medium', timeStyle: 'short' });
      return `<div class="lcr-run"><div class="lcr-runh"><span><b>${esc(T.sources[r.source] || r.source)}</b> · ${esc(when)}${r.by ? ` · ${esc(T.by)} ${esc(r.by)}` : ''}${r.environment ? ` · ${esc(r.environment)}` : ''}</span><span class="small mut">${esc(counts || T.changes(r.total || 0))}</span><button class="sm ghost" data-run="${esc(r.id)}">${esc(open ? T.hide : T.show)}</button></div>${body}</div>`;
    }).join('');
  }

  window.ysaLcr = { parse, plan, matchMember, matchNode, parseDate, render, reset: () => { state = { text: '', rows: null, plan: null, choices: {}, busy: false, msg: '', hist: null, open: {} }; } };
})();
