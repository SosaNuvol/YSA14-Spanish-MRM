// The Missionary Mentorship Program (view "mentorship", Mentoría). index.html shows it through window.ysaViews:
// { label(lang), render(el, { lang, esc, toast }) }, only to the bishopric and the ward mission leader.
//
// Returned missionaries (mentors) help potential missionaries (PMs) prepare; external managers (EMs) from Llamados a
// Servir are over the mentors' groups. Here the bishopric enrolls people and pairs them (a mentor only has PMs of their
// own gender), sends each person the sign-in invitation to the PMM app (/pmm), and follows every group's goals. The
// mission leader sees the same, read only. Setting goals, checking in and sharing happen in the PMM app.
// The API (/api/mentorship) decides who sees and changes what; hiding things here is not what keeps them private.
(function () {
  const L = {
    es: {
      tab: 'Mentoría',
      title: 'Programa de Mentoría Misional',
      add: '+ Persona',
      openApp: 'Abrir la app PMM',
      readOnly: 'Vista de solo lectura: el obispado inscribe a las personas y forma los grupos.',
      intro: 'Los misioneros retornados (mentores) ayudan a los futuros misioneros a prepararse. Cada mentor solo tiene futuros misioneros de su mismo género. Los managers externos de Llamados a Servir acompañan a los grupos.',
      kinds: { mentor: 'Mentor (misionero retornado)', pm: 'Futuro misionero', manager: 'Manager externo (Llamados a Servir)' },
      kindsShort: { mentor: 'Mentor', pm: 'Futuro misionero', manager: 'Manager externo' },
      counts: (m, p, e) => `${m} ${m === 1 ? 'mentor' : 'mentores'} · ${p} ${p === 1 ? 'futuro misionero' : 'futuros misioneros'} · ${e} ${e === 1 ? 'manager' : 'managers'}`,
      groupOf: 'Grupo de',
      manager: 'Manager',
      noManager: 'Sin manager',
      noPms: 'Todavía no tiene futuros misioneros.',
      noMentor: 'Futuros misioneros sin mentor',
      managers: 'Managers externos',
      groups: (n) => (n === 1 ? '1 grupo' : `${n} grupos`),
      goals: (d, a) => (a + d ? `${d} de ${a + d} metas cumplidas` : 'Sin metas'),
      lastCheck: 'Último avance',
      empty: 'Nadie está inscrito todavía. Empieza con + Persona: primero los managers, luego los mentores y después los futuros misioneros.',
      loadErr: 'No se pudo cargar el programa.',
      dlgNew: 'Inscribir en el programa',
      dlgEdit: 'Persona en el programa',
      kind: 'Participa como',
      member: 'Miembro del barrio',
      notMember: '— No es miembro del barrio —',
      name: 'Nombre',
      nameHelp: 'Para un miembro se usa el nombre del directorio; escríbelo solo si no es miembro.',
      email: 'Correo para entrar a la app',
      emailHelp: 'Con este correo entra a la app PMM. Enviar invitación le manda el enlace para crear su contraseña.',
      phone: 'Teléfono (WhatsApp)',
      gender: 'Hermano o hermana',
      genders: { '': '—', M: 'Hermano', F: 'Hermana' },
      mentor: 'Mentor',
      mentorNone: '— Sin mentor todavía —',
      mentorHelp: 'Solo mentores del mismo género.',
      managerField: 'Manager del grupo',
      managerNone: '— Sin manager todavía —',
      start: 'Empezó el',
      notes: 'Notas del obispado',
      notesHelp: 'Solo el obispado y el líder misional las ven.',
      stage: 'En Futuros misioneros',
      stages: { interested: 'Interesado', preparing: 'Preparándose', papers: 'Papeles en proceso', submitted: 'Papeles enviados', called: 'Llamamiento recibido', endowed: 'Investido', field: 'En el campo' },
      goalsTitle: 'Metas',
      planTitle: 'Plan de ministración individual',
      planOpen: 'Abrir el plan',
      planNone: 'Todavía no se ha llenado. Su mentor lo llena en la app PMM.',
      planAt: 'Actualizado el',
      noGoals: 'Todavía no tiene metas. Su mentor o su manager las ponen en la app PMM.',
      statuses: { active: 'En curso', done: 'Cumplida', dropped: 'Dejada' },
      due: 'para el',
      save: 'Guardar',
      cancel: 'Cancelar',
      close: 'Cerrar',
      edit: 'Editar',
      invite: 'Enviar invitación',
      invited: { sent: 'Invitación enviada.', exists: 'Ya tiene contraseña: puede entrar a la app.', failed: 'No se pudo enviar la invitación.' },
      remove: 'Quitar del programa',
      sure: '¿Seguro? Toca otra vez',
      saved: 'Guardado.',
      removed: 'Quitado del programa.',
      err: 'No se pudo guardar.',
      contact: 'Contacto',
      whatsapp: 'Recordatorio semanal por WhatsApp',
      whatsappHelp: 'Solo con su permiso. Cada semana recibe por WhatsApp sus metas activas.',
      reminder: 'Recordatorio WhatsApp',
      reminderOn: 'activado',
      reminderOff: 'desactivado',
      lastReminder: 'último',
      remindNow: 'Enviar recordatorio ahora',
      results: { sent: 'enviado', 'no-phone': 'sin número válido', 'no-goals': 'sin metas activas', off: 'WhatsApp no está configurado', failed: 'falló' },
    },
    en: {
      tab: 'Mentorship',
      title: 'Missionary Mentorship Program',
      add: '+ Person',
      openApp: 'Open the PMM app',
      readOnly: 'Read-only view: the bishopric enrolls people and forms the groups.',
      intro: 'Returned missionaries (mentors) help potential missionaries prepare. Each mentor only has potential missionaries of their own gender. External managers from Called to Serve (Llamados a Servir) support the groups.',
      kinds: { mentor: 'Mentor (returned missionary)', pm: 'Potential missionary', manager: 'External manager (Called to Serve)' },
      kindsShort: { mentor: 'Mentor', pm: 'Potential missionary', manager: 'External manager' },
      counts: (m, p, e) => `${m} ${m === 1 ? 'mentor' : 'mentors'} · ${p} potential ${p === 1 ? 'missionary' : 'missionaries'} · ${e} ${e === 1 ? 'manager' : 'managers'}`,
      groupOf: 'Group of',
      manager: 'Manager',
      noManager: 'No manager',
      noPms: 'No potential missionaries yet.',
      noMentor: 'Potential missionaries without a mentor',
      managers: 'External managers',
      groups: (n) => (n === 1 ? '1 group' : `${n} groups`),
      goals: (d, a) => (a + d ? `${d} of ${a + d} goals done` : 'No goals'),
      lastCheck: 'Last check-in',
      empty: 'Nobody is enrolled yet. Start with + Person: managers first, then mentors, then potential missionaries.',
      loadErr: 'Could not load the program.',
      dlgNew: 'Enroll in the program',
      dlgEdit: 'Person in the program',
      kind: 'Takes part as',
      member: 'Ward member',
      notMember: '— Not a ward member —',
      name: 'Name',
      nameHelp: "For a member the directory's name is used; type one only for someone who is not a member.",
      email: 'Email to sign in to the app',
      emailHelp: 'They sign in to the PMM app with this email. Send invitation emails them the link to create their password.',
      phone: 'Phone (WhatsApp)',
      gender: 'Brother or sister',
      genders: { '': '—', M: 'Brother', F: 'Sister' },
      mentor: 'Mentor',
      mentorNone: '— No mentor yet —',
      mentorHelp: 'Only mentors of the same gender.',
      managerField: "Group's manager",
      managerNone: '— No manager yet —',
      start: 'Started on',
      notes: "Bishopric's notes",
      notesHelp: 'Only the bishopric and the mission leader see them.',
      stage: 'On Future missionaries',
      stages: { interested: 'Interested', preparing: 'Preparing', papers: 'Papers in progress', submitted: 'Papers submitted', called: 'Call received', endowed: 'Endowed', field: 'In the field' },
      goalsTitle: 'Goals',
      planTitle: 'Individual ministering plan',
      planOpen: 'Open the plan',
      planNone: 'Not filled in yet. Their mentor fills it in the PMM app.',
      planAt: 'Updated on',
      noGoals: 'No goals yet. Their mentor or manager sets them in the PMM app.',
      statuses: { active: 'In progress', done: 'Done', dropped: 'Dropped' },
      due: 'by',
      save: 'Save',
      cancel: 'Cancel',
      close: 'Close',
      edit: 'Edit',
      invite: 'Send invitation',
      invited: { sent: 'Invitation sent.', exists: 'They already have a password and can sign in.', failed: 'Could not send the invitation.' },
      remove: 'Remove from the program',
      sure: 'Sure? Tap again',
      saved: 'Saved.',
      removed: 'Removed from the program.',
      err: 'Could not save.',
      contact: 'Contact',
      whatsapp: 'Weekly WhatsApp reminder',
      whatsappHelp: 'Only with their permission. Each week they get their active goals on WhatsApp.',
      reminder: 'WhatsApp reminder',
      reminderOn: 'on',
      reminderOff: 'off',
      lastReminder: 'last',
      remindNow: 'Send reminder now',
      results: { sent: 'sent', 'no-phone': 'no valid number', 'no-goals': 'no active goals', off: 'WhatsApp is not set up', failed: 'failed' },
    },
  };

  let el = null;
  let ctx = null;
  let api = null;
  let data = null; // {me, people, goals, posts}
  let members = null; // the roster, for enrolling (bishopric)
  let loadErr = false;
  let loadedAt = 0;
  let open = null; // {id} or {edit: {...}}

  const tx = () => L[(ctx && ctx.lang) || 'es'] || L.es;
  const esc = (v) => (ctx ? ctx.esc(v == null ? '' : String(v)) : '');
  const manage = () => !!(data && data.me && data.me.canManage);
  const person = (id) => (data ? data.people.find((p) => p.id === id) : null);
  const goalsOf = (id) => (data ? data.goals.filter((g) => g.personId === id) : []);
  const fmtDay = (d) => {
    if (!d) return '';
    const [y, m, dd] = d.split('-').map(Number);
    return new Date(y, m - 1, dd).toLocaleDateString((ctx && ctx.lang) === 'en' ? 'en' : 'es', { day: 'numeric', month: 'short', year: 'numeric' });
  };
  const uid = () => {
    const g = crypto.randomUUID();
    return 'YSMP:P' + String(Math.abs(parseInt(g.slice(0, 8), 16) | 0) % 1000).padStart(3, '0') + ':' + g;
  };
  const sexBadge = (g) => (g === 'F' ? '<span class="mm-sx f">Hna.</span>' : g === 'M' ? '<span class="mm-sx m">Hno.</span>' : '');
  const errText = (e, fallback) => {
    const v = e && e.validationErrors;
    if (Array.isArray(v) && v.length && v[0].message) return v[0].message;
    if (v && typeof v === 'object') {
      const first = Object.values(v)[0];
      if (Array.isArray(first) && first[0]) return first[0];
    }
    return (e && e.code === 'failed_precondition' && e.message) || fallback;
  };

  function css() {
    if (document.getElementById('mm-css')) return;
    const s = document.createElement('style');
    s.id = 'mm-css';
    s.textContent = `
.mm-intro{color:var(--mut);margin:-6px 0 12px;max-width:70ch}
.mm-sum{font-weight:700;color:var(--blue2);margin-bottom:14px}
.mm-groups{display:grid;grid-template-columns:repeat(auto-fill,minmax(300px,1fr));gap:14px;margin-bottom:18px}
.mm-group{border:1px solid var(--line);border-radius:12px;background:var(--col);padding:12px 14px}
.mm-group h3{margin:0 0 2px;font-size:17px}
.mm-group .mut{color:var(--mut);font-size:13px}
.mm-row{display:flex;gap:8px;align-items:center;width:100%;text-align:left;background:var(--card);border:1px solid var(--line);border-radius:10px;padding:8px 10px;margin-top:8px;cursor:pointer;font:inherit;color:inherit}
.mm-row:hover{border-color:var(--blue2)}
.mm-row .who{flex:1;min-width:0}
.mm-row .who small{display:block;color:var(--mut);font-size:12px}
.mm-head{display:flex;gap:8px;align-items:flex-start;justify-content:space-between}
.mm-head button{flex:none}
.mm-sx{display:inline-block;font-size:11px;font-weight:800;border-radius:6px;padding:1px 5px;margin-right:4px;vertical-align:1px}
.mm-sx.m{background:#dbe7ff;color:#16264A}.mm-sx.f{background:#ffdcec;color:#7a1747}
.mm-stage{font-size:11px;font-weight:700;border-radius:999px;padding:2px 8px;background:var(--bg);border:1px solid var(--line);white-space:nowrap}
.mm-bar{height:6px;border-radius:3px;background:var(--line);overflow:hidden;margin-top:4px}
.mm-bar span{display:block;height:100%;background:var(--ok)}
.mm-goal{border-top:1px solid var(--line);padding:8px 0}
.mm-goal b{display:block}
.mm-goal .st{font-size:12px;font-weight:700}
.mm-goal .st.done{color:var(--ok)}.mm-goal .st.dropped{color:var(--mut)}
.mm-goal .ck{font-size:13px;color:var(--mut);margin-top:3px}
.mm-help{font-size:12px;color:var(--mut);font-weight:400;margin-top:2px}
.mm-acts{display:flex;gap:8px;flex-wrap:wrap;margin-top:16px}
.mm-acts .sp{flex:1}
`;
    document.head.appendChild(s);
  }

  async function load() {
    try {
      data = await api.get();
      loadErr = false;
      if (manage() && !members) members = (await api.members()).sort((a, b) => fullName(a).localeCompare(fullName(b)));
    } catch (_) {
      loadErr = true;
      if (!data) data = { me: { role: 'none' }, people: [], goals: [], posts: [] };
    }
    loadedAt = Date.now();
    draw();
    if (open) drawDialog();
  }

  const fullName = (m) => ((m.pref || m.given || '') + ' ' + (m.surname || '')).trim();
  const memberSex = (m) => {
    const g = String((m && m.gender) || '').trim().toLowerCase();
    if (!g) return '';
    if (/^(f|w|mujer|herman?a|hna|sis)/.test(g)) return 'F';
    if (/^(m|h|b)/.test(g)) return 'M';
    return '';
  };

  function progress(p) {
    const gs = goalsOf(p.id);
    const done = gs.filter((g) => g.status === 'done').length;
    const active = gs.filter((g) => g.status === 'active').length;
    let last = '';
    for (const g of gs) for (const c of g.checkIns || []) if (c.date > last) last = c.date;
    return { done, active, last };
  }

  function row(p) {
    const k = tx();
    const pr = progress(p);
    const pct = pr.done + pr.active ? Math.round((100 * pr.done) / (pr.done + pr.active)) : 0;
    return `<button class="mm-row" data-mm="open" data-id="${esc(p.id)}"><span class="who">${sexBadge(p.gender)}<b>${esc(p.name)}</b>
<small>${esc(k.goals(pr.done, pr.active))}${pr.last ? ` · ${esc(k.lastCheck)}: ${esc(fmtDay(pr.last))}` : ''}</small>
${pr.done + pr.active ? `<div class="mm-bar"><span style="width:${pct}%"></span></div>` : ''}</span>
${p.stage ? `<span class="mm-stage">${esc(k.stages[p.stage] || p.stage)}</span>` : ''}</button>`;
  }

  function draw() {
    if (!el || !el.isConnected) return;
    const k = tx();
    const bar = `<div class="bar"><h2>${esc(k.title)}</h2>${manage() ? `<button class="pri" data-mm="new">${esc(k.add)}</button>` : ''}<a class="abtn" href="/pmm" target="_blank" rel="noopener">${esc(k.openApp)}</a></div>`;
    if (!data) {
      el.innerHTML = bar;
      return;
    }
    if (loadErr && !data.people.length) {
      el.innerHTML = `${bar}<div class="empty">${esc(k.loadErr)}</div>`;
      return;
    }
    const people = data.people;
    const mentors = people.filter((p) => p.kind === 'mentor');
    const pms = people.filter((p) => p.kind === 'pm');
    const managers = people.filter((p) => p.kind === 'manager');
    const head = `${bar}<p class="mm-intro">${esc(k.intro)}${manage() ? '' : ' ' + esc(k.readOnly)}</p>`;
    if (!people.length) {
      el.innerHTML = `${head}<div class="empty">${esc(k.empty)}</div>`;
      return;
    }
    const groupCard = (m) => {
      const mgr = m.managerId ? person(m.managerId) : null;
      const mine = pms.filter((p) => p.mentorId === m.id);
      return `<div class="mm-group"><div class="mm-head"><div><h3>${sexBadge(m.gender)}${esc(k.groupOf)} ${esc(m.name)}</h3>
<div class="mut">${esc(k.manager)}: ${mgr ? esc(mgr.name) : esc(k.noManager)}</div></div><button class="sm" data-mm="open" data-id="${esc(m.id)}">${esc(k.kindsShort.mentor)}</button></div>
${mine.length ? mine.map(row).join('') : `<div class="mut" style="margin-top:8px">${esc(k.noPms)}</div>`}</div>`;
    };
    const loose = pms.filter((p) => !p.mentorId || !person(p.mentorId));
    el.innerHTML = `${head}<div class="mm-sum">${esc(k.counts(mentors.length, pms.length, managers.length))}</div>
<div class="mm-groups">${mentors.map(groupCard).join('')}
${loose.length ? `<div class="mm-group"><h3>${esc(k.noMentor)}</h3>${loose.map(row).join('')}</div>` : ''}
${managers.length ? `<div class="mm-group"><h3>${esc(k.managers)}</h3>${managers
      .map((e) => `<button class="mm-row" data-mm="open" data-id="${esc(e.id)}"><span class="who"><b>${esc(e.name)}</b><small>${esc(k.groups(mentors.filter((m) => m.managerId === e.id).length))}${e.email ? ' · ' + esc(e.email) : ''}</small></span></button>`)
      .join('')}</div>` : ''}</div>`;
  }

  // ------------------------------------------------------------------------------------------------ the dialog

  function overlay() {
    let ov = document.getElementById('mm-ov');
    if (!ov) {
      ov = document.createElement('div');
      ov.id = 'mm-ov';
      ov.className = 'ov';
      ov.innerHTML = '<div class="dlg" id="mm-dlg" role="dialog" aria-modal="true"></div>';
      document.body.appendChild(ov);
      ov.addEventListener('click', (e) => {
        if (e.target === ov) close();
        else onDialogClick(e);
      });
      ov.addEventListener('change', onDialogChange);
      document.addEventListener('keydown', (e) => {
        if (e.key === 'Escape' && ov.classList.contains('show')) close();
      });
    }
    return ov;
  }

  function close() {
    open = null;
    const ov = document.getElementById('mm-ov');
    if (ov) ov.classList.remove('show');
  }

  function drawDialog() {
    const ov = overlay();
    const dlg = document.getElementById('mm-dlg');
    if (open && open.edit) dlg.innerHTML = formHtml(open.edit);
    else {
      const p = open && person(open.id);
      if (!p) return close();
      dlg.innerHTML = viewHtml(p);
    }
    ov.classList.add('show');
  }

  function goalsHtml(p) {
    const k = tx();
    if (p.kind === 'manager') return '';
    const gs = goalsOf(p.id);
    return `<h4 style="margin:16px 0 4px">${esc(k.goalsTitle)}</h4>${
      gs.length
        ? gs
            .map((g) => {
              const c = (g.checkIns || [])[0];
              return `<div class="mm-goal"><b>${esc(g.title)}</b><span class="st ${esc(g.status)}">${esc(k.statuses[g.status] || g.status)}</span>${
                g.targetDate ? ` <span class="mm-help" style="display:inline">· ${esc(k.due)} ${esc(fmtDay(g.targetDate))}</span>` : ''
              }${c ? `<div class="ck">${esc(fmtDay(c.date))} · ${esc(c.author || '')}: ${esc(c.note)}</div>` : ''}</div>`;
            })
            .join('')
        : `<div class="mm-help">${esc(k.noGoals)}</div>`
    }`;
  }

  // A PM's ministering plan (the API sends planUpdated only to who may see it).
  function planHtml(p) {
    const k = tx();
    if (p.kind !== 'pm' || p.planUpdated == null || !window.ysaMinisteringPlan) return '';
    const at = p.planUpdated
      ? `${esc(k.planAt)} ${esc(new Date(p.planUpdated).toLocaleDateString((ctx && ctx.lang) === 'en' ? 'en' : 'es', { day: 'numeric', month: 'short', year: 'numeric' }))}`
      : esc(k.planNone);
    return `<h4 style="margin:16px 0 4px">${esc(k.planTitle)}</h4><div class="mm-head"><div class="mm-help" style="font-size:14px">${at}</div><button class="sm" data-mm="plan">${esc(k.planOpen)}</button></div>`;
  }

  // "sent", "no-phone", "no-goals", "off" or "failed: ..." in words.
  function resultText(r) {
    const k = tx();
    if (!r) return '';
    if (r.startsWith('failed')) return k.results.failed + r.slice('failed'.length);
    return k.results[r] || r;
  }

  function reminderHtml(p) {
    const k = tx();
    if (p.kind === 'manager' || p.whatsApp == null) return '';
    const last = p.lastReminderAt
      ? ` · ${esc(k.lastReminder)}: ${esc(new Date(p.lastReminderAt).toLocaleDateString((ctx && ctx.lang) === 'en' ? 'en' : 'es', { day: 'numeric', month: 'short' }))} (${esc(resultText(p.lastReminderResult))})`
      : '';
    return `<div>${esc(k.reminder)}: <b>${esc(p.whatsApp ? k.reminderOn : k.reminderOff)}</b>${last}</div>`;
  }

  function viewHtml(p) {
    const k = tx();
    const mentor = p.mentorId ? person(p.mentorId) : null;
    const mgr = p.managerId ? person(p.managerId) : null;
    const phone = String(p.phone || '').replace(/[^\d]/g, '');
    return `<h3>${sexBadge(p.gender)}${esc(p.name)}</h3>
<div class="mut">${esc(k.kinds[p.kind] || p.kind)}${p.startDate ? ` · ${esc(k.start)} ${esc(fmtDay(p.startDate))}` : ''}</div>
<div style="margin-top:10px;display:grid;gap:4px">
${mentor ? `<div>${esc(k.mentor)}: <b>${esc(mentor.name)}</b></div>` : ''}
${mgr ? `<div>${esc(k.managerField)}: <b>${esc(mgr.name)}</b></div>` : ''}
${p.stage ? `<div>${esc(k.stage)}: <span class="mm-stage">${esc(k.stages[p.stage] || p.stage)}</span></div>` : ''}
${p.email || phone ? `<div>${esc(k.contact)}: ${p.email ? esc(p.email) : ''}${phone ? ` <a class="wa" href="https://wa.me/${esc(phone)}" target="_blank" rel="noopener">WhatsApp</a>` : ''}</div>` : ''}
${reminderHtml(p)}
${p.notes ? `<div class="mm-help" style="font-size:14px;white-space:pre-wrap">${esc(p.notes)}</div>` : ''}
</div>
${planHtml(p)}
${goalsHtml(p)}
<div class="mm-acts">${manage() ? `<button class="sm" data-mm="edit">${esc(k.edit)}</button>${p.email ? `<button class="sm" data-mm="invite">${esc(k.invite)}</button>` : ''}${p.whatsApp && data.remindersOn ? `<button class="sm" data-mm="remind">${esc(k.remindNow)}</button>` : ''}` : ''}<span class="sp"></span><button data-mm="close">${esc(k.close)}</button></div>`;
  }

  function formHtml(d) {
    const k = tx();
    const isNew = !person(d.id);
    const sel = (v, cur) => (v === (cur || '') ? ' selected' : '');
    const mentors = data.people.filter((p) => p.kind === 'mentor' && (!d.gender || p.gender === d.gender));
    const managers = data.people.filter((p) => p.kind === 'manager');
    return `<h3>${esc(isNew ? k.dlgNew : k.dlgEdit)}</h3>
<label class="f">${esc(k.kind)}<select id="mm-kind"${isNew ? '' : ' disabled'}>${['manager', 'mentor', 'pm'].map((v) => `<option value="${v}"${sel(v, d.kind)}>${esc(k.kinds[v])}</option>`).join('')}</select></label>
<div class="f2">
<label class="f">${esc(k.member)}<select id="mm-member"><option value="">${esc(k.notMember)}</option>${(members || []).map((m) => `<option value="${esc(m.id)}"${sel(m.id, d.memberId)}>${esc(fullName(m))}</option>`).join('')}</select></label>
<label class="f">${esc(k.name)}<input id="mm-name" value="${esc(d.name || '')}" maxlength="200"><div class="mm-help">${esc(k.nameHelp)}</div></label>
</div>
<div class="f2">
<label class="f">${esc(k.email)}<input id="mm-email" type="email" value="${esc(d.email || '')}" maxlength="254"><div class="mm-help">${esc(k.emailHelp)}</div></label>
<label class="f">${esc(k.phone)}<input id="mm-phone" type="tel" value="${esc(d.phone || '')}" maxlength="40"></label>
</div>
<div class="f2">
<label class="f">${esc(k.gender)}<select id="mm-gender">${['', 'M', 'F'].map((v) => `<option value="${v}"${sel(v, d.gender)}>${esc(k.genders[v])}</option>`).join('')}</select></label>
${d.kind === 'pm' ? `<label class="f">${esc(k.mentor)}<select id="mm-mentor"><option value="">${esc(k.mentorNone)}</option>${mentors.map((m) => `<option value="${esc(m.id)}"${sel(m.id, d.mentorId)}>${esc(m.name)}</option>`).join('')}</select><div class="mm-help">${esc(k.mentorHelp)}</div></label>` : ''}
${d.kind === 'mentor' ? `<label class="f">${esc(k.managerField)}<select id="mm-manager"><option value="">${esc(k.managerNone)}</option>${managers.map((m) => `<option value="${esc(m.id)}"${sel(m.id, d.managerId)}>${esc(m.name)}</option>`).join('')}</select></label>` : ''}
<label class="f">${esc(k.start)}<input id="mm-start" type="date" value="${esc(d.startDate || '')}"></label>
</div>
${d.kind !== 'manager' ? `<label class="f" style="flex-direction:row;align-items:flex-start;gap:8px"><input id="mm-wa" type="checkbox"${d.whatsApp ? ' checked' : ''} style="width:auto;margin-top:3px"><span>${esc(k.whatsapp)}<div class="mm-help">${esc(k.whatsappHelp)}</div></span></label>` : ''}
<label class="f">${esc(k.notes)}<textarea id="mm-notes" rows="3" maxlength="2000">${esc(d.notes || '')}</textarea><div class="mm-help">${esc(k.notesHelp)}</div></label>
<div class="mm-acts">${isNew ? '' : `<button class="sm danger" data-mm="remove">${esc(k.remove)}</button>`}<span class="sp"></span><button data-mm="cancel">${esc(k.cancel)}</button><button class="pri" data-mm="save">${esc(k.save)}</button></div>`;
  }

  function readForm() {
    if (!open || !open.edit) return;
    const v = (id) => {
      const x = document.getElementById(id);
      return x ? x.value.trim() : undefined;
    };
    const d = open.edit;
    if (document.getElementById('mm-kind') && !document.getElementById('mm-kind').disabled) d.kind = v('mm-kind');
    d.memberId = v('mm-member') || null;
    d.name = v('mm-name') || null;
    d.email = v('mm-email') || null;
    d.phone = v('mm-phone') || null;
    d.gender = v('mm-gender') || null;
    if (d.kind === 'pm' && v('mm-mentor') !== undefined) d.mentorId = v('mm-mentor') || null;
    if (d.kind === 'mentor' && v('mm-manager') !== undefined) d.managerId = v('mm-manager') || null;
    d.startDate = v('mm-start') || null;
    d.notes = (document.getElementById('mm-notes') || {}).value || null;
    const wa = document.getElementById('mm-wa');
    if (wa) d.whatsApp = wa.checked;
  }

  function startEdit(p) {
    open = {
      edit: p
        ? { ...p, name: p.memberId ? '' : p.name }
        : { id: uid(), kind: 'pm', startDate: new Date().toISOString().slice(0, 10) },
    };
    if (p && p.memberId) {
      // Show the typed name only when it differs from the roster's.
      const m = (members || []).find((x) => x.id === p.memberId);
      if (m && fullName(m) !== p.name) open.edit.name = p.name;
    }
    drawDialog();
  }

  async function save() {
    const k = tx();
    readForm();
    const d = open.edit;
    const doc = {
      id: d.id, kind: d.kind, memberId: d.memberId, name: d.name, email: d.email || '', phone: d.phone, gender: d.gender,
      mentorId: d.kind === 'pm' ? d.mentorId : null, managerId: d.kind === 'mentor' ? d.managerId : null,
      startDate: d.startDate, notes: d.notes, whatsApp: d.kind === 'manager' ? false : !!d.whatsApp,
    };
    try {
      await api.savePerson(doc);
      ctx.toast(k.saved);
      open = { id: d.id };
      await load();
    } catch (e) {
      ctx.toast(errText(e, k.err));
    }
  }

  async function remove(button) {
    const k = tx();
    if (!button.dataset.sure) {
      button.dataset.sure = '1';
      button.textContent = k.sure;
      return;
    }
    try {
      await api.removePerson(open.edit.id);
      close();
      ctx.toast(k.removed);
      await load();
    } catch (e) {
      ctx.toast(errText(e, k.err));
    }
  }

  async function invite(p) {
    const k = tx();
    try {
      const r = await api.invite(p.id);
      ctx.toast(k.invited[r] || k.invited.failed);
    } catch (e) {
      ctx.toast(errText(e, k.invited.failed));
    }
  }

  async function remind(p) {
    const k = tx();
    try {
      const r = await api.remind(p.id);
      ctx.toast(`${k.reminder}: ${resultText(r)}`);
      await load();
    } catch (e) {
      ctx.toast(errText(e, k.err));
    }
  }

  function onDialogClick(ev) {
    const b = ev.target.closest('[data-mm]');
    if (!b) return;
    const a = b.dataset.mm;
    const p = open && open.id ? person(open.id) : null;
    if (a === 'close') return close();
    if (a === 'cancel') {
      if (open && open.edit && person(open.edit.id)) {
        open = { id: open.edit.id };
        return drawDialog();
      }
      return close();
    }
    if (a === 'edit' && p) return startEdit(p);
    if (a === 'invite' && p) return invite(p);
    if (a === 'remind' && p) return remind(p);
    if (a === 'plan' && p)
      return window.ysaMinisteringPlan.open({ personId: p.id, name: p.name, lang: ctx && ctx.lang, toast: ctx.toast, onSaved: load });
    if (a === 'save') return save();
    if (a === 'remove') return remove(b);
  }

  function onDialogChange(ev) {
    if (!open || !open.edit) return;
    const id = ev.target.id;
    if (id === 'mm-member') {
      // A member brings their email, phone and gender from the roster.
      readForm();
      const m = (members || []).find((x) => x.id === open.edit.memberId);
      if (m) {
        if (!open.edit.email && m.email) open.edit.email = m.email;
        if (!open.edit.phone && m.phone) open.edit.phone = m.phone;
        if (!open.edit.gender && memberSex(m)) open.edit.gender = memberSex(m);
        open.edit.name = '';
      }
      return drawDialog();
    }
    // The kind decides which pairing field shows; the gender which mentors may be picked.
    if (id === 'mm-kind' || id === 'mm-gender') {
      readForm();
      return drawDialog();
    }
  }

  function onPageClick(ev) {
    const b = ev.target.closest('[data-mm]');
    if (!b) return;
    if (b.dataset.mm === 'new') return startEdit(null);
    if (b.dataset.mm === 'open') {
      open = { id: b.dataset.id };
      return drawDialog();
    }
  }

  window.ysaViews = window.ysaViews || {};
  window.ysaViews.mentorship = {
    label: (lang) => (L[lang] || L.es).tab,
    async render(target, c) {
      css();
      const first = el !== target || data === null;
      el = target;
      ctx = c;
      el.onclick = onPageClick;
      if (first && !api) api = await window.claude.use('mentorship');
      if (!api) {
        el.innerHTML = `<div class="empty">${esc(tx().loadErr)}</div>`;
        return;
      }
      draw();
      // The page redraws every view on each data poll (about every 20 seconds); reload at most every 30.
      if (first || Date.now() - loadedAt > 30000) load();
    },
  };
})();
