// The roster sync history (view "syncs"): what each load of the roster (Import-Roster.ps1, Import-LcrReports.ps1)
// changed in the member list. index.html shows it through window.ysaViews: { label(lang), render(el, { lang, esc, toast }) }.
// Admins only (the tab is not added for members). The API checks the role on every call (GET /api/roster-syncs and
// /api/roster-syncs/{id}): the old and new values can be phones, emails, birth dates and addresses.
(function () {
  const L = {
    es: {
      tab: 'Sincronizaciones',
      title: 'Sincronizaciones de la lista de miembros',
      help: 'Cada vez que se carga la lista de miembros (por ejemplo, los informes de LCR), aquí queda lo que cambió: quién se agregó, qué datos se actualizaron o completaron, y quién no venía en el informe. Una sincronización nunca borra ni desactiva a nadie.',
      none: 'Todavía no hay sincronizaciones. La próxima vez que se cargue la lista, aparecerá aquí.',
      loadErr: 'No se pudo cargar el historial.',
      back: '← Todas las sincronizaciones',
      rows: 'filas en el informe',
      added: 'Nuevos',
      updated: 'Actualizados',
      filled: 'Datos completados',
      missing: 'No están en el informe',
      unchanged: 'sin cambios',
      addedHelp: 'Miembros que no estaban en la lista y se agregaron.',
      updatedHelp: 'Datos que vienen del informe y cambiaron (nombres, apellidos, sexo, edad).',
      filledHelp: 'Datos que estaban vacíos y se llenaron con los del informe. Lo que el obispado ya había escrito nunca se cambia.',
      missingHelp: 'Miembros activos que no venían en el informe. Siguen activos; si se mudaron, desactívalos en Miembros.',
      nothing: 'Nada',
      search: 'Buscar por nombre',
      inactive: 'desactivado',
      by: 'por',
      files: 'Archivos',
      source: { LCR: 'Informes de LCR', ROSTER: 'Lista de miembros' },
      fields: {
        GivenNames: 'Nombres', Surnames: 'Apellidos', Gender: 'Sexo', Age: 'Edad', Phone: 'Teléfono', Email: 'Correo',
        PreferredName: 'Nombre preferido', BirthDate: 'Fecha de nacimiento', Address: 'Dirección',
      },
      empty: '(vacío)',
    },
    en: {
      tab: 'Syncs',
      title: 'Member list syncs',
      help: 'Each time the member list is loaded (for example the LCR reports), what changed stays here: who was added, which details were updated or filled in, and who was not in the report. A sync never deletes or deactivates anyone.',
      none: 'No syncs yet. The next time the list is loaded, it will show up here.',
      loadErr: 'Could not load the history.',
      back: '← All syncs',
      rows: 'rows in the report',
      added: 'Added',
      updated: 'Updated',
      filled: 'Filled in',
      missing: 'Not in the report',
      unchanged: 'unchanged',
      addedHelp: 'Members who were not on the list and were added.',
      updatedHelp: 'Details that come from the report and changed (names, surnames, gender, age).',
      filledHelp: 'Details that were empty and were filled from the report. What the bishopric entered is never changed.',
      missingHelp: 'Active members who were not in the report. They are still active; deactivate them in Members if they moved away.',
      nothing: 'None',
      search: 'Search by name',
      inactive: 'deactivated',
      by: 'by',
      files: 'Files',
      source: { LCR: 'LCR reports', ROSTER: 'Member list' },
      fields: {
        GivenNames: 'Given names', Surnames: 'Surnames', Gender: 'Gender', Age: 'Age', Phone: 'Phone', Email: 'Email',
        PreferredName: 'Preferred name', BirthDate: 'Birth date', Address: 'Address',
      },
      empty: '(empty)',
    },
  };
  const KINDS = ['added', 'updated', 'filled', 'missing'];

  let el = null;
  let ctx = null;
  let list = null;          // the syncs, newest first; null until loaded
  let loadedAt = 0;
  let failed = false;
  let open = null;          // the sync being shown, with its changes
  let openId = '';
  let q = '';

  const t = () => L[ctx.lang] || L.es;
  const esc = (s) => ctx.esc(s == null ? '' : String(s));
  const when = (ms) => new Date(ms).toLocaleString(ctx.lang === 'en' ? 'en-US' : 'es', {
    weekday: 'short', day: 'numeric', month: 'short', year: 'numeric', hour: 'numeric', minute: '2-digit',
  });
  const norm = (s) => String(s || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();

  async function api() {
    return window.claude.use('syncs');
  }

  async function load() {
    try {
      const a = await api();
      list = a ? await a.list() : [];
      failed = false;
    } catch (_) {
      failed = true;
    }
    loadedAt = Date.now();
    draw();
  }

  async function show(id) {
    openId = id;
    open = null;
    q = '';
    draw();
    try {
      const a = await api();
      open = a ? await a.get(id) : null;
    } catch (_) {
      ctx.toast(t().loadErr);
      openId = '';
    }
    draw();
  }

  function counts(s) {
    const x = t();
    const chip = (n, label, cls) => `<span class="tag${n ? ' ' + cls : ''}">${n} ${esc(label)}</span>`;
    return `${chip(s.inserted, x.added, 'host')} ${chip(s.updated, x.updated, 'alt')} ${chip(s.filled, x.filled, 'alt')} ${chip(s.notInFile, x.missing, 'warn')} <span class="mut small">${s.unchanged} ${esc(x.unchanged)}</span>`;
  }

  function head(s) {
    const x = t();
    return `<b>${esc(when(s.date))}</b> · ${esc(x.source[s.source] || s.source)} <span class="mut small">· ${s.rows} ${esc(x.rows)}${s.runBy ? ' · ' + esc(x.by) + ' ' + esc(s.runBy) : ''}</span>`;
  }

  function drawList() {
    const x = t();
    let h = `<div class="bar"><h2>${esc(x.title)}</h2></div><p class="mut small">${esc(x.help)}</p>`;
    if (failed && !list) return h + `<p>${esc(x.loadErr)}</p>`;
    if (!list) return h + '<p class="mut">…</p>';
    if (!list.length) return h + `<p class="mut">${esc(x.none)}</p>`;
    h += list.map((s) => `<div class="card sync-card" data-sync-open="${esc(s.id)}" tabindex="0" role="button" style="cursor:pointer">
        <div class="who">${head(s)}</div>
        <div class="meta">${counts(s)}</div>
        ${s.files ? `<div class="note mut small">${esc(x.files)}: ${esc(s.files)}</div>` : ''}
      </div>`).join('');
    return h;
  }

  function value(c, v) {
    return v == null || v === '' ? `<span class="mut">${esc(t().empty)}</span>` : esc(v);
  }

  function drawOne() {
    const x = t();
    let h = `<div class="bar"><button class="ghost" data-sync-back>${esc(x.back)}</button></div>`;
    if (!open) return h + '<p class="mut">…</p>';
    h += `<div class="bar"><h2>${head(open)}</h2><input type="search" id="sync-q" placeholder="${esc(x.search)}" value="${esc(q)}"></div>`;
    h += `<div class="meta">${counts(open)}</div>`;
    if (open.files) h += `<p class="mut small">${esc(x.files)}: ${esc(open.files)}</p>`;
    const nq = norm(q);
    const changes = (open.changes || []).filter((c) => !nq || norm(c.name).includes(nq));
    for (const kind of KINDS) {
      const rows = changes.filter((c) => c.kind === kind);
      // One line per member; updated and filled list each field.
      const byMember = new Map();
      for (const c of rows) {
        if (!byMember.has(c.memberId)) byMember.set(c.memberId, { name: c.name, active: c.active, fields: [] });
        if (c.field) byMember.get(c.memberId).fields.push(c);
      }
      h += `<div class="sec"><h3>${esc(x[kind])} <span class="mut small">${byMember.size}</span></h3><p class="mut small">${esc(x[kind + 'Help'])}</p>`;
      if (!byMember.size) {
        h += `<p class="mut small">${esc(x.nothing)}</p></div>`;
        continue;
      }
      h += '<ul>' + [...byMember.values()].map((m) => {
        const name = `<b>${esc(m.name)}</b>${m.active ? '' : ` <span class="tag">${esc(x.inactive)}</span>`}`;
        if (!m.fields.length) return `<li>${name}</li>`;
        const f = m.fields.map((c) => {
          const label = esc(x.fields[c.field] || c.field);
          return kind === 'updated'
            ? `${label}: ${value(c, c.from)} → ${value(c, c.to)}`
            : `${label}: ${value(c, c.to)}`;
        }).join('<br>');
        return `<li>${name}<div class="small">${f}</div></li>`;
      }).join('') + '</ul></div>';
    }
    return h;
  }

  function draw() {
    if (!el) return;
    el.innerHTML = openId ? drawOne() : drawList();
    const s = el.querySelector('#sync-q');
    if (s) {
      s.addEventListener('input', () => {
        q = s.value;
        const pos = s.selectionStart;
        draw();
        const n = el.querySelector('#sync-q');
        n.focus();
        n.setSelectionRange(pos, pos);
      });
    }
  }

  // One set of listeners for the page; they only act on this view's elements (their own data-sync-* attributes, so
  // index.html's data-act handlers never see them).
  document.addEventListener('click', (e) => {
    const b = e.target.closest && e.target.closest('[data-sync-open],[data-sync-back]');
    if (!b || !el || !el.contains(b)) return;
    e.preventDefault();
    if (b.dataset.syncOpen) show(b.dataset.syncOpen);
    else {
      openId = '';
      open = null;
      draw();
    }
  });
  document.addEventListener('keydown', (e) => {
    const b = e.target.closest && e.target.closest('[data-sync-open]');
    if (!b || !el || !el.contains(b) || (e.key !== 'Enter' && e.key !== ' ')) return;
    e.preventDefault();
    show(b.dataset.syncOpen);
  });

  window.ysaViews = window.ysaViews || {};
  window.ysaViews.syncs = {
    label: (lang) => (L[lang] || L.es).tab,
    async render(target, c) {
      ctx = c;
      el = target;
      // The page redraws every view on each data poll: do not redraw under someone typing in the search box.
      const busy = el.contains(document.activeElement) && document.activeElement.id === 'sync-q';
      if (!busy) draw();
      if (list === null || Date.now() - loadedAt > 60000) load();
    },
  };
})();
