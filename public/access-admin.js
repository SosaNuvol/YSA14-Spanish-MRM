// The bishopric's access list (view "access") and the page for people who are not on it (view "noaccess").
// index.html shows these through window.ysaViews: { label(lang), render(el, { lang, esc, toast }) }.
// Only SuperAdmins get the "access" tab; in the page they are the bishopric. The API checks the role on every call
// (GET/PUT /api/app-users, DELETE /api/app-users/{email}), so hiding the tab is not what protects the list.
(function () {
  const L = {
    es: {
      tab: 'Accesos',
      title: 'Accesos a la aplicación',
      help: 'Solo el obispado ve esta página. Aquí decides quién puede entrar a la aplicación y qué puede ver. Los cambios se aplican en menos de un minuto.',
      add: 'Dar acceso a alguien',
      email: 'Correo electrónico',
      name: 'Nombre',
      role: 'Rol',
      grant: 'Dar acceso',
      search: 'Buscar por nombre o correo',
      filter: 'Tipo de acceso',
      all: 'Todos',
      noneRole: 'Sin acceso',
      showing: 'Mostrando {n} de {total}',
      clear: 'Limpiar filtros',
      noMatch: 'Nadie coincide con la búsqueda.',
      withAccess: 'Con acceso',
      without: 'Sin acceso',
      withoutHelp: 'Personas que entraron con su correo pero no están en la lista, o a quienes se les quitó el acceso.',
      remove: 'Quitar acceso',
      sure: '¿Quitar el acceso?',
      yes: 'Sí, quitar',
      no: 'Cancelar',
      you: 'tú',
      last: 'Última entrada',
      never: 'Nunca ha entrado',
      saved: 'Guardado',
      removed: 'Acceso quitado',
      err: 'No se pudo guardar',
      loadErr: 'No se pudo cargar la lista.',
      badEmail: 'Escribe un correo válido.',
      empty: 'Nadie por ahora.',
      roles: {
        SuperAdmin: ['Obispado', 've y edita todo, y administra los accesos'],
        Admin: ['Administrador', 've y edita todo (secretarios)'],
        Leader: ['Líder', 've y edita todo, menos Llamamientos'],
        Member: ['Miembro', 'solo el directorio del barrio'],
      },
      notes: 'Notas del obispo',
      host: 'Recibe citas',
      hosts: { '': 'No recibe citas', counselor1: 'Primer consejero', counselor2: 'Segundo consejero' },
      hostHelp: 'Recibe citas: el primer y el segundo consejero. Los secretarios pueden asignarles citas, y cada consejero ve solo las suyas en la pestaña Citas.',
      mentorship: 'Líder misional (ve Mentoría)',
      mentorshipHelp: 'Líder misional (ve Mentoría): ve la pestaña Mentoría (el programa de mentoría misional) sin poder cambiarla. El obispado la ve siempre.',
      notesHelp: 'Notas del obispo: lee y escribe las notas privadas sobre los miembros y sus citas. Solo quien ya tiene este acceso puede darlo o quitarlo, y solo a alguien del obispado.',
      invite: 'Enviar invitación',
      inviteAll: 'Invitar a todos',
      sending: 'Enviando…',
      sendingAll: 'Enviando las invitaciones. Puede tardar un minuto; no cierres la página.',
      inviteHelp: 'Para entrar, cada persona necesita una cuenta en el servidor de identidad (identity.nuvol9.com). Al darle acceso a alguien se le envía un correo para crear su contraseña. "Enviar invitación" lo manda otra vez; "Invitar a todos" se lo manda a todos los que tienen acceso.',
      invited: { sent: 'Invitación enviada por correo', exists: 'Ya tiene cuenta: puede entrar con su contraseña', failed: 'No se pudo enviar la invitación' },
      invitedAll: 'Invitaciones: {sent} enviadas, {exists} ya tenían cuenta, {failed} con error',
      noTitle: 'Todavía no tienes acceso',
      noBody: 'Entraste como {email}, pero ese correo no está en la lista de la aplicación. Pide a un miembro del obispado que te dé acceso. Ya le aparece tu solicitud; cuando te lo den, vuelve a cargar esta página.',
    },
    en: {
      tab: 'Access',
      title: 'Who can use the app',
      help: 'Only the bishopric sees this page. Here you decide who can get into the app and what they can see. Changes apply in under a minute.',
      add: 'Give someone access',
      email: 'Email',
      name: 'Name',
      role: 'Role',
      grant: 'Give access',
      search: 'Search by name or email',
      filter: 'Access type',
      all: 'Everyone',
      noneRole: 'No access',
      showing: 'Showing {n} of {total}',
      clear: 'Clear filters',
      noMatch: 'Nobody matches the search.',
      withAccess: 'Have access',
      without: 'No access',
      withoutHelp: 'People who signed in with their email but are not on the list, or whose access was removed.',
      remove: 'Remove access',
      sure: 'Remove their access?',
      yes: 'Yes, remove',
      no: 'Cancel',
      you: 'you',
      last: 'Last sign-in',
      never: 'Never signed in',
      saved: 'Saved',
      removed: 'Access removed',
      err: 'Could not save',
      loadErr: 'Could not load the list.',
      badEmail: 'Enter a valid email.',
      empty: 'Nobody right now.',
      roles: {
        SuperAdmin: ['Bishopric', 'sees and edits everything, and manages access'],
        Admin: ['Admin', 'sees and edits everything (clerks)'],
        Leader: ['Leader', 'sees and edits everything except Callings'],
        Member: ['Member', 'the ward directory only'],
      },
      notes: "Bishop's notes",
      host: 'Takes appointments',
      hosts: { '': 'No appointments', counselor1: 'First counselor', counselor2: 'Second counselor' },
      hostHelp: 'Takes appointments: the first and second counselors. The clerks can give them appointments, and each counselor sees only their own in the Citas tab.',
      mentorship: 'Mission leader (sees Mentorship)',
      mentorshipHelp: 'Mission leader (sees Mentorship): sees the Mentoría tab (the missionary mentorship program) without changing it. The bishopric always sees it.',
      notesHelp: "Bishop's notes: reads and writes the private notes about members and their appointments. Only someone who already has this access can give it or take it away, and only to someone in the bishopric.",
      invite: 'Send invitation',
      inviteAll: 'Invite everyone',
      sending: 'Sending…',
      sendingAll: 'Sending the invitations. It can take a minute; keep this page open.',
      inviteHelp: 'To sign in, each person needs an account on the identity server (identity.nuvol9.com). Giving someone access emails them a link to create their password. "Send invitation" sends it again; "Invite everyone" sends it to everyone who has access.',
      invited: { sent: 'Invitation emailed', exists: 'Already has an account: they can sign in with their password', failed: 'Could not send the invitation' },
      invitedAll: 'Invitations: {sent} sent, {exists} already had an account, {failed} failed',
      noTitle: "You don't have access yet",
      noBody: 'You signed in as {email}, but that email is not on the app\'s list. Ask a member of the bishopric to give you access. They can already see your request; once they approve it, reload this page.',
    },
  };
  // Roles live in YSA.AppUsers.Role; what each may do is in the API (Business/Security/CurrentUser.cs) and the page.
  const ROLES = ['SuperAdmin', 'Admin', 'Leader', 'Member'];
  const ORDER = { SuperAdmin: 0, Admin: 1, Leader: 2, Member: 3 };
  // Who may receive appointments as a counselor (the API's Roles.AppointmentHostRoles and AppointmentHosts).
  const HOST_ROLES = ['SuperAdmin', 'Admin', 'Leader'];
  const HOSTS = ['', 'counselor1', 'counselor2'];

  let rows = null; // null: not loaded yet
  let loadErr = false;
  let query = '';
  // The access-type filter: '' everyone, a role (people with access and that role), 'none' (people without access),
  // 'host' (counselors who take appointments), 'notes' (who reads the bishop's notes).
  let filter = '';
  const FILTERS = ['', ...ROLES, 'none', 'host', 'notes'];
  let confirming = null; // email whose "remove" is waiting for a yes
  let me = '';
  let meNotes = false; // the signed-in person reads the bishop's notes, so they may give that access
  let el = null;
  let ctx = null;
  let loadedAt = 0;
  const form = { email: '', name: '', role: 'Member' }; // what is typed in "give someone access", kept across redraws

  const tx = () => L[ctx.lang] || L.es;
  const fmt = (ms) =>
    ms ? new Date(ms).toLocaleString(ctx.lang === 'es' ? 'es' : 'en-US', { day: 'numeric', month: 'short', year: 'numeric', hour: 'numeric', minute: '2-digit' }) : '';

  async function api() {
    return window.claude.use('access');
  }

  async function load() {
    try {
      const a = await api();
      if (!a) throw new Error('forbidden');
      rows = await a.list();
      loadErr = false;
      loadedAt = Date.now();
    } catch (_) {
      rows = rows || [];
      loadErr = true;
    }
    draw();
  }

  async function save(doc) {
    try {
      const saved = await (await api()).save(doc);
      ctx.toast(saved && saved.invitation ? tx().saved + ' · ' + tx().invited[saved.invitation] : tx().saved);
    } catch (e) {
      const v = e && e.validationErrors;
      ctx.toast(v && v.length && v[0].message ? v[0].message : tx().err);
    }
    await load();
  }

  async function remove(email) {
    confirming = null;
    try {
      await (await api()).remove(email);
      ctx.toast(tx().removed);
    } catch (_) {
      ctx.toast(tx().err);
    }
    await load();
  }

  // Sending takes a few seconds per person (an email each), so the button says so and can't be pressed twice.
  let sending = false;
  function busy(button, on) {
    sending = on;
    if (!button) return;
    button.disabled = on;
    if (on) {
      button.dataset.label = button.textContent;
      button.textContent = tx().sending;
    } else if (button.dataset.label) {
      button.textContent = button.dataset.label;
    }
  }

  async function invite(email, button) {
    if (sending) return;
    busy(button, true);
    try {
      const r = await (await api()).invite(email);
      ctx.toast(tx().invited[r] || tx().invited.failed);
    } catch (e) {
      const v = e && e.validationErrors;
      ctx.toast(v && v.length && v[0].message ? v[0].message : tx().invited.failed);
    } finally {
      busy(button, false);
    }
  }

  async function inviteAll(button) {
    if (sending) return;
    busy(button, true);
    ctx.toast(tx().sendingAll);
    try {
      const r = (await (await api()).inviteAll()) || {};
      ctx.toast(tx().invitedAll.replace('{sent}', r.sent || 0).replace('{exists}', r.exists || 0).replace('{failed}', r.failed || 0));
    } catch (e) {
      const v = e && e.validationErrors;
      ctx.toast(v && v.length && v[0].message ? v[0].message : tx().invited.failed);
    } finally {
      busy(button, false);
    }
  }

  function roleSelect(r, attrs) {
    const t = tx();
    return `<select ${attrs}>${ROLES.map((k) => `<option value="${k}"${k === r ? ' selected' : ''}>${ctx.esc(t.roles[k][0])}</option>`).join('')}</select>`;
  }

  function person(u) {
    const t = tx();
    const esc = ctx.esc;
    const self = u.email === me;
    const name = u.displayName || u.email;
    const seen = u.lastSignIn ? `${esc(t.last)}: ${esc(fmt(u.lastSignIn))}` : esc(t.never);
    // The bishop's notes: a tag for whoever has it; a switch on bishopric rows for someone who has it (not on their own).
    const notes =
      u.active && u.role === 'SuperAdmin' && meNotes && !self
        ? `<label class="small"><input type="checkbox" data-acc-notes="${esc(u.email)}"${u.notes ? ' checked' : ''}> ${esc(t.notes)}</label>`
        : u.notes
          ? `<span class="tag">${esc(t.notes)}</span>`
          : '';
    // Counselor who receives appointments: a choice on every active row whose role may receive them.
    const host =
      u.active && HOST_ROLES.includes(u.role)
        ? `<select data-acc-host="${esc(u.email)}" aria-label="${esc(t.host)}">${HOSTS.map((k) => `<option value="${k}"${k === (u.host || '') ? ' selected' : ''}>${esc(t.hosts[k])}</option>`).join('')}</select>`
        : '';
    // The ward mission leader: sees the Mentoría tab read only (the bishopric sees it anyway).
    const mentorship =
      u.active && u.role !== 'SuperAdmin'
        ? `<label class="small"><input type="checkbox" data-acc-mentorship="${esc(u.email)}"${u.mentorship ? ' checked' : ''}> ${esc(t.mentorship)}</label>`
        : '';
    let actions;
    if (!u.active) {
      actions = `${roleSelect(u.role || 'Member', `data-acc-role-new="${esc(u.email)}" aria-label="${esc(t.role)}"`)}
        <button class="pri sm" data-acc-grant="${esc(u.email)}">${esc(t.grant)}</button>`;
    } else if (self) {
      actions = `<span class="tag alt">${esc(t.roles[u.role] ? t.roles[u.role][0] : u.role)} · ${esc(t.you)}</span>`;
    } else if (confirming === u.email) {
      actions = `<b class="small">${esc(t.sure)}</b>
        <button class="sm danger" data-acc-yes="${esc(u.email)}">${esc(t.yes)}</button>
        <button class="sm" data-acc-no>${esc(t.no)}</button>`;
    } else {
      actions = `${roleSelect(u.role, `data-acc-role="${esc(u.email)}" aria-label="${esc(t.role)}"`)}
        <button class="sm" data-acc-invite="${esc(u.email)}">${esc(t.invite)}</button>
        <button class="sm danger" data-acc-remove="${esc(u.email)}">${esc(t.remove)}</button>`;
    }
    return `<div class="card acc-row">
      <div class="acc-who"><b>${esc(name)}</b>${u.displayName ? `<span class="mut small">${esc(u.email)}</span>` : ''}<span class="mut small">${seen}</span></div>
      <div class="acc-acts">${host}${notes}${mentorship}${actions}</div>
    </div>`;
  }

  // Lower case and without accents, so "jose" finds "José".
  const fold = (v) => String(v || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();

  function matchesFilter(u) {
    if (!filter) return true;
    if (filter === 'none') return !u.active;
    if (!u.active) return false;
    if (filter === 'host') return !!u.host && HOST_ROLES.includes(u.role);
    if (filter === 'notes') return !!u.notes;
    return u.role === filter;
  }

  function filterLabel(k) {
    const t = tx();
    if (!k) return t.all;
    if (k === 'none') return t.noneRole;
    if (k === 'host') return t.host;
    if (k === 'notes') return t.notes;
    return t.roles[k][0];
  }

  function draw() {
    if (!el || !ctx) return;
    const t = tx();
    const esc = ctx.esc;
    const words = fold(query).split(/\s+/).filter(Boolean);
    const all = rows || [];
    // Every word typed must appear in the name or the email, in any order: "maria gomez" finds "María José Gómez".
    const list = all.filter((u) => matchesFilter(u) && words.every((w) => fold(u.email + ' ' + (u.displayName || '')).includes(w)));
    const filtering = words.length > 0 || !!filter;
    const active = list.filter((u) => u.active).sort((a, b) => ORDER[a.role] - ORDER[b.role] || (a.displayName || a.email).localeCompare(b.displayName || b.email));
    const inactive = list.filter((u) => !u.active).sort((a, b) => (b.lastSignIn || 0) - (a.lastSignIn || 0));
    const focus = document.activeElement && document.activeElement.id;

    let html = `<style>
      .acc-row{display:flex;gap:12px;align-items:center;justify-content:space-between;flex-wrap:wrap;margin-bottom:8px}
      .acc-who{display:flex;flex-direction:column;min-width:200px;flex:1}
      .acc-who span{overflow-wrap:anywhere}
      .acc-acts{display:flex;gap:6px;align-items:center;flex-wrap:wrap}
      .acc-acts select{width:auto;max-width:100%}
      .acc-add{display:grid;grid-template-columns:repeat(auto-fit,minmax(180px,1fr));gap:10px;align-items:end;margin:10px 0 6px}
      .acc-role-help{margin:4px 0 0;padding-left:18px}
      .acc-filters{display:flex;gap:10px;align-items:center;flex-wrap:wrap;margin:8px 0 4px}
      .acc-filters input[type=search]{flex:1;min-width:200px;max-width:360px}
      .acc-filters select{width:auto;max-width:100%}
    </style>
    <div class="bar"><h2>${esc(t.title)}</h2></div>
    <p class="mut">${esc(t.help)}</p>
    <ul class="small mut acc-role-help">${ROLES.map((k) => `<li><b>${esc(t.roles[k][0])}</b>: ${esc(t.roles[k][1])}</li>`).join('')}<li>${esc(t.hostHelp)}</li><li>${esc(t.notesHelp)}</li><li>${esc(t.mentorshipHelp)}</li></ul>
    <form class="sheet" id="acc-form" style="margin:16px 0" autocomplete="off">
      <b>${esc(t.add)}</b>
      <div class="acc-add">
        <label class="f">${esc(t.email)}<input type="email" id="acc-email" required maxlength="254" inputmode="email" value="${esc(form.email)}"></label>
        <label class="f">${esc(t.name)}<input type="text" id="acc-name" maxlength="150" value="${esc(form.name)}"></label>
        <label class="f">${esc(t.role)}${roleSelect(form.role, 'id="acc-role"')}</label>
        <button class="pri" type="submit">${esc(t.grant)}</button>
      </div>
    </form>`;

    if (rows === null) {
      html += `<div class="empty">…</div>`;
    } else {
      if (loadErr) html += `<div class="empty">${esc(t.loadErr)}</div>`;
      html += `<div class="acc-filters" role="search">
          <input type="search" id="acc-q" placeholder="${esc(t.search)}" aria-label="${esc(t.search)}" value="${esc(query)}">
          <select id="acc-filter" aria-label="${esc(t.filter)}">${FILTERS.map((k) => `<option value="${k}"${k === filter ? ' selected' : ''}>${esc(k ? filterLabel(k) : t.filter + ': ' + t.all)}</option>`).join('')}</select>
          ${filtering ? `<span class="small mut">${esc(t.showing.replace('{n}', list.length).replace('{total}', all.length))}</span> <button class="sm" data-acc-clear>${esc(t.clear)}</button>` : ''}
        </div>`;
      if (filtering && !list.length) {
        html += `<div class="empty">${esc(t.noMatch)}</div>`;
      } else {
        // While filtering, a section with nobody in it is left out instead of showing as empty.
        if (!filtering || inactive.length)
          html += `<h3 class="org">${esc(t.without)} <span class="mut small">(${inactive.length})</span></h3>
          <p class="small mut">${esc(t.withoutHelp)}</p>
          ${inactive.length ? inactive.map(person).join('') : `<div class="empty">${esc(t.empty)}</div>`}`;
        if (!filtering || active.length)
          html += `<h3 class="org">${esc(t.withAccess)} <span class="mut small">(${active.length})</span></h3>
          <p class="small mut">${esc(t.inviteHelp)} <button class="sm" data-acc-invite-all>${esc(t.inviteAll)}</button></p>
          ${active.length ? active.map(person).join('') : `<div class="empty">${esc(t.empty)}</div>`}`;
      }
    }
    el.innerHTML = html;
    if (focus === 'acc-q') {
      const s = document.getElementById('acc-q');
      s.focus();
      s.setSelectionRange(s.value.length, s.value.length);
    } else if (focus === 'acc-filter') {
      const f = document.getElementById('acc-filter');
      if (f) f.focus();
    }
  }

  // One set of listeners for the page; they only act on this view's elements.
  document.addEventListener('click', (e) => {
    const b = e.target.closest && e.target.closest('[data-acc-grant],[data-acc-remove],[data-acc-yes],[data-acc-no],[data-acc-invite],[data-acc-invite-all],[data-acc-clear]');
    if (!b || !el || !el.contains(b)) return;
    e.preventDefault();
    if (b.dataset.accClear !== undefined) {
      query = '';
      filter = '';
      draw();
    } else if (b.dataset.accInvite !== undefined) {
      invite(b.dataset.accInvite, b);
    } else if (b.dataset.accInviteAll !== undefined) {
      inviteAll(b);
    } else if (b.dataset.accGrant !== undefined) {
      const email = b.dataset.accGrant;
      const u = (rows || []).find((x) => x.email === email) || {};
      const sel = el.querySelector(`[data-acc-role-new="${CSS.escape(email)}"]`);
      save({ email, displayName: u.displayName || null, role: sel ? sel.value : 'Member', active: true });
    } else if (b.dataset.accRemove !== undefined) {
      confirming = b.dataset.accRemove;
      draw();
    } else if (b.dataset.accYes !== undefined) {
      remove(b.dataset.accYes);
    } else {
      confirming = null;
      draw();
    }
  });
  document.addEventListener('change', (e) => {
    const s = e.target;
    if (el && el.contains(s) && s.dataset.accNotes !== undefined) {
      const n = (rows || []).find((x) => x.email === s.dataset.accNotes);
      if (n) save({ email: n.email, displayName: n.displayName || null, role: n.role, active: true, notes: s.checked });
      return;
    }
    if (el && el.contains(s) && s.dataset.accMentorship !== undefined) {
      const m = (rows || []).find((x) => x.email === s.dataset.accMentorship);
      if (m) save({ email: m.email, displayName: m.displayName || null, role: m.role, active: true, mentorship: s.checked });
      return;
    }
    if (el && el.contains(s) && s.dataset.accHost !== undefined) {
      const h = (rows || []).find((x) => x.email === s.dataset.accHost);
      if (h) save({ email: h.email, displayName: h.displayName || null, role: h.role, active: true, host: s.value });
      return;
    }
    if (!el || !el.contains(s) || s.dataset.accRole === undefined) return;
    const u = (rows || []).find((x) => x.email === s.dataset.accRole);
    if (u) save({ email: u.email, displayName: u.displayName || null, role: s.value, active: true });
  });
  document.addEventListener('input', (e) => {
    if (!el || !el.contains(e.target)) return;
    const id = e.target.id;
    if (id === 'acc-email') form.email = e.target.value;
    else if (id === 'acc-name') form.name = e.target.value;
    else if (id === 'acc-role') form.role = e.target.value;
    else if (id === 'acc-q') {
      query = e.target.value;
      draw();
    } else if (id === 'acc-filter') {
      filter = e.target.value;
      draw();
    }
  });
  document.addEventListener('submit', (e) => {
    if (e.target.id !== 'acc-form') return;
    e.preventDefault();
    const email = document.getElementById('acc-email').value.trim().toLowerCase();
    if (!/^[^@\s]+@[^@\s]+$/.test(email)) {
      ctx.toast(tx().badEmail);
      return;
    }
    const name = document.getElementById('acc-name').value.trim();
    const existing = (rows || []).find((x) => x.email === email);
    const role = document.getElementById('acc-role').value;
    form.email = '';
    form.name = '';
    form.role = 'Member';
    save({ email, displayName: name || (existing && existing.displayName) || null, role, active: true });
  });

  window.ysaViews = window.ysaViews || {};
  window.ysaViews.access = {
    label: (lang) => (L[lang] || L.es).tab,
    async render(target, c) {
      // The page redraws every view on each data poll. Do not redraw under someone who is typing or choosing a role here.
      const busy = el === target && el.contains(document.activeElement) && /^(INPUT|SELECT)$/.test(document.activeElement.tagName);
      const first = el !== target || rows === null;
      el = target;
      ctx = c;
      if (!busy || first) draw();
      if (first || Date.now() - loadedAt > 30000) {
        try {
          const u = await window.claude.use('user');
          me = (u && u.email) || '';
          meNotes = !!(u && u.notes);
        } catch (_) {
          me = '';
          meNotes = false;
        }
        load();
      }
    },
  };
  window.ysaViews.noaccess = {
    label: (lang) => (lang === 'en' ? 'Welcome' : 'Bienvenido'),
    async render(target, c) {
      const t = L[c.lang] || L.es;
      let email = '';
      try {
        const u = await window.claude.use('user');
        email = (u && u.email) || '';
      } catch (_) {}
      target.innerHTML = `<div class="sheet" style="max-width:640px;margin:20px auto">
        <h3>${c.esc(t.noTitle)}</h3>
        <p>${c.esc(t.noBody).replace('{email}', '<b>' + c.esc(email) + '</b>')}</p>
      </div>`;
    },
  };

  // The header: who is signed in, their role, and "Salir" (/auth/logout: signs out this browser only; other devices
  // stay signed in. Before NOAH sign-in it goes on to Cloudflare Access's sign-out). index.html calls render(lang) on every redraw.
  const ROLE_LABEL = {
    es: { SuperAdmin: 'Obispado', Admin: 'Administrador', Leader: 'Líder', Member: 'Miembro', None: 'Sin acceso' },
    en: { SuperAdmin: 'Bishopric', Admin: 'Admin', Leader: 'Leader', Member: 'Member', None: 'No access' },
  };
  let who = null;
  window.claude
    .use('user')
    .then((u) => {
      who = u ? { email: u.email || '', role: u.apiRole || '' } : null;
      if (window.ysaHeader.lang) window.ysaHeader.render(window.ysaHeader.lang);
    })
    .catch(() => {});
  window.ysaHeader = {
    lang: null,
    render(lang) {
      this.lang = lang;
      const top = document.querySelector('header .top');
      if (!top) return;
      let box = document.getElementById('who');
      if (!box) {
        const style = document.createElement('style');
        style.textContent =
          '#who{display:flex;align-items:center;gap:10px;color:#fff;font-size:14px;line-height:1.2;text-align:end}' +
          '#who .who-mail{display:block;font-weight:700;overflow-wrap:anywhere;max-width:260px}' +
          '#who .who-role{display:block;color:var(--gold);font-weight:600;font-size:13px}' +
          '#who a{color:#fff;border:1px solid rgba(255,255,255,.5);border-radius:8px;padding:6px 12px;text-decoration:none;font-weight:600;white-space:nowrap}' +
          '#who a:hover{background:rgba(255,255,255,.12)}' +
          '@media(max-width:600px){#who{order:3;width:100%;justify-content:space-between;text-align:start}}';
        document.head.appendChild(style);
        box = document.createElement('div');
        box.id = 'who';
        const langGroup = top.querySelector('.lang');
        top.insertBefore(box, langGroup);
      }
      if (!who) {
        box.innerHTML = '';
        return;
      }
      const es = lang !== 'en';
      const labels = es ? ROLE_LABEL.es : ROLE_LABEL.en;
      const e = (v) => String(v || '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
      box.innerHTML =
        `<div><span class="who-mail" title="${e(es ? 'Conectado como' : 'Signed in as')}">${e(who.email)}</span>` +
        `<span class="who-role">${e(labels[who.role] || who.role)}</span></div>` +
        `<a href="/auth/logout" title="${e(es ? 'Cerrar sesión' : 'Sign out')}">${e(es ? 'Salir' : 'Sign out')}</a>`;
    },
  };
})();
