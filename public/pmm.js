// The PMM app (/pmm): the Missionary Mentorship Program's own installable app for mentors (returned missionaries),
// potential missionaries (PMs) and the external managers (EMs) from Llamados a Servir. The bishopric and the mission
// leader can open it too and see every group.
//
// It talks to the same API as the bishopric tool, only through /api/mentorship, which gives each person only their
// part: a PM their own goals and their group's posts; a mentor their PMs; a manager their groups. Nothing here decides
// what someone may see. It never calls /api/me, so people who only use this app (the external managers) do not show up
// as access requests in the bishopric's Accesos tab.
//
// Sharing: WhatsApp has no way for a site to post into a group by itself. "Compartir por WhatsApp" opens the phone's
// share sheet with the text (and the picture), and the person picks their group; on a computer it opens wa.me.
(function () {
  const L = {
    es: {
      sub: 'Programa de Mentoría Misional',
      tabs: { goals: 'Metas', shared: 'Compartido', group: 'Mi grupo', papers: 'Papeles' },
      out: 'Salir',
      back: '← Volver a la app del obispado',
      hello: (n) => `Hola, <b>${n}</b>.`,
      roleLine: {
        pm: 'Aquí ves tus metas y lo que comparten tu mentor y tu manager.',
        mentor: 'Aquí pones metas con tus futuros misioneros, registras su avance y compartes con tu grupo.',
        manager: 'Aquí acompañas a los grupos que te tocan: metas de mentores y futuros misioneros, y lo que se comparte.',
        bishopric: 'Ves todos los grupos del programa.',
        leader: 'Ves todos los grupos del programa (solo lectura).',
      },
      none: 'Todavía no estás en el Programa de Mentoría Misional con este correo. Si deberías estar, habla con el obispado.',
      loadErr: 'No se pudo cargar. Revisa tu conexión e inténtalo de nuevo.',
      retry: 'Reintentar',
      kinds: { mentor: 'Mentor', pm: 'Futuro misionero', manager: 'Manager (Llamados a Servir)' },
      me: 'Tú',
      myGoals: 'Mis metas',
      groupOf: 'Grupo de',
      addGoal: '+ Meta',
      plan: 'Plan de ministración',
      planNew: 'Plan de ministración (sin llenar)',
      noGoals: 'Sin metas todavía.',
      cats: { scripture: 'Escrituras', pmg: 'Predicad Mi Evangelio', prayer: 'Oración', temple: 'Templo', church: 'Iglesia y llamamientos', health: 'Salud y ejercicio', papers: 'Papeles misionales', service: 'Servicio', other: 'Otra' },
      statuses: { active: 'En curso', done: 'Cumplida', dropped: 'Dejada' },
      due: 'Para el',
      setBy: 'Puesta por',
      checkIn: 'Registrar avance',
      edit: 'Editar',
      more: (n) => `Ver ${n} más`,
      goalNew: 'Nueva meta',
      goalEdit: 'Editar meta',
      title: 'Meta',
      titleHint: 'Ej.: Leer el Libro de Mormón 15 minutos al día',
      cat: 'Tipo',
      details: 'Detalles',
      target: 'Para cuándo',
      status: 'Estado',
      ckTitle: 'Registrar avance',
      ckDate: 'Fecha',
      ckNote: '¿Cómo te fue?',
      ckDone: 'La meta está cumplida',
      ckReopen: 'Volver a abrir la meta',
      save: 'Guardar',
      cancel: 'Cancelar',
      del: 'Eliminar',
      sure: '¿Seguro? Toca otra vez',
      saved: 'Guardado.',
      deleted: 'Eliminado.',
      err: 'No se pudo guardar.',
      share: '+ Compartir',
      shareTitle: 'Compartir con el grupo',
      group: 'Grupo',
      postKinds: { thought: 'Pensamiento', scripture: 'Escritura', video: 'Video', picture: 'Imagen' },
      postTitle: 'Título (opcional)',
      ref: 'Referencia',
      refHint: 'Ej.: Alma 26:22',
      body: 'Mensaje',
      link: 'Enlace (video u otro)',
      linkHint: 'https://…',
      pic: 'Imagen',
      picAdd: 'Subir imagen',
      picChange: 'Cambiar imagen',
      picRemove: 'Quitar imagen',
      uploading: 'Subiendo la imagen…',
      picErr: 'No se pudo subir la imagen (JPEG, PNG, WebP o GIF, hasta 5 MB).',
      noPosts: 'Todavía no se ha compartido nada.',
      wa: 'Compartir por WhatsApp',
      allGroups: 'Todos',
      waHelp: 'WhatsApp no deja que una app publique sola en un grupo: Compartir abre WhatsApp y tú eliges el grupo.',
      people: 'Tu grupo',
      noPeople: 'Todavía no tienes grupo asignado.',
      call: 'WhatsApp',
      mail: 'Correo',
      readOnly: 'Solo lectura',
      from: 'Compartido en la app PMM del Barrio YSA 14',
      remTitle: 'Recordatorio semanal por WhatsApp',
      remHelp: 'Cada semana te llega por WhatsApp un mensaje con tus metas activas. Puedes desactivarlo cuando quieras.',
      remPhone: 'Tu número de WhatsApp',
      remOn: 'Activar recordatorio',
      remOff: 'Desactivar',
      remIsOn: 'Activado.',
      remLast: 'Último',
      remResults: { sent: 'enviado', 'no-phone': 'sin número válido', 'no-goals': 'no tenías metas activas', off: 'no disponible', failed: 'no se pudo enviar' },
      remSavedOn: 'Recordatorio activado.',
      remSavedOff: 'Recordatorio desactivado.',
    },
    en: {
      sub: 'Missionary Mentorship Program',
      tabs: { goals: 'Goals', shared: 'Shared', group: 'My group', papers: 'Papers' },
      out: 'Sign out',
      back: '← Back to the bishopric app',
      hello: (n) => `Hi, <b>${n}</b>.`,
      roleLine: {
        pm: 'Here you see your goals and what your mentor and manager share.',
        mentor: 'Here you set goals with your potential missionaries, record their progress and share with your group.',
        manager: 'Here you support your groups: the goals of mentors and potential missionaries, and what is shared.',
        bishopric: 'You see every group in the program.',
        leader: 'You see every group in the program (read only).',
      },
      none: 'You are not in the Missionary Mentorship Program with this email yet. If you should be, talk to the bishopric.',
      loadErr: 'Could not load. Check your connection and try again.',
      retry: 'Try again',
      kinds: { mentor: 'Mentor', pm: 'Potential missionary', manager: 'Manager (Called to Serve)' },
      me: 'You',
      myGoals: 'My goals',
      groupOf: 'Group of',
      addGoal: '+ Goal',
      plan: 'Ministering plan',
      planNew: 'Ministering plan (not filled in)',
      noGoals: 'No goals yet.',
      cats: { scripture: 'Scriptures', pmg: 'Preach My Gospel', prayer: 'Prayer', temple: 'Temple', church: 'Church and callings', health: 'Health and exercise', papers: 'Mission papers', service: 'Service', other: 'Other' },
      statuses: { active: 'In progress', done: 'Done', dropped: 'Dropped' },
      due: 'By',
      setBy: 'Set by',
      checkIn: 'Record progress',
      edit: 'Edit',
      more: (n) => `See ${n} more`,
      goalNew: 'New goal',
      goalEdit: 'Edit goal',
      title: 'Goal',
      titleHint: 'E.g. Read the Book of Mormon 15 minutes a day',
      cat: 'Kind',
      details: 'Details',
      target: 'By when',
      status: 'Status',
      ckTitle: 'Record progress',
      ckDate: 'Date',
      ckNote: 'How did it go?',
      ckDone: 'The goal is done',
      ckReopen: 'Reopen the goal',
      save: 'Save',
      cancel: 'Cancel',
      del: 'Delete',
      sure: 'Sure? Tap again',
      saved: 'Saved.',
      deleted: 'Deleted.',
      err: 'Could not save.',
      share: '+ Share',
      shareTitle: 'Share with the group',
      group: 'Group',
      postKinds: { thought: 'Thought', scripture: 'Scripture', video: 'Video', picture: 'Picture' },
      postTitle: 'Title (optional)',
      ref: 'Reference',
      refHint: 'E.g. Alma 26:22',
      body: 'Message',
      link: 'Link (video or other)',
      linkHint: 'https://…',
      pic: 'Picture',
      picAdd: 'Upload picture',
      picChange: 'Change picture',
      picRemove: 'Remove picture',
      uploading: 'Uploading the picture…',
      picErr: 'Could not upload the picture (JPEG, PNG, WebP or GIF, up to 5 MB).',
      noPosts: 'Nothing has been shared yet.',
      wa: 'Share on WhatsApp',
      allGroups: 'All',
      waHelp: 'WhatsApp does not let an app post in a group by itself: Share opens WhatsApp and you pick the group.',
      people: 'Your group',
      noPeople: 'You have no group yet.',
      call: 'WhatsApp',
      mail: 'Email',
      readOnly: 'Read only',
      from: 'Shared in the YSA 14th Ward PMM app',
      remTitle: 'Weekly WhatsApp reminder',
      remHelp: 'Each week you get a WhatsApp message with your active goals. You can turn it off any time.',
      remPhone: 'Your WhatsApp number',
      remOn: 'Turn reminder on',
      remOff: 'Turn off',
      remIsOn: 'On.',
      remLast: 'Last',
      remResults: { sent: 'sent', 'no-phone': 'no valid number', 'no-goals': 'you had no active goals', off: 'not available', failed: 'could not be sent' },
      remSavedOn: 'Reminder turned on.',
      remSavedOff: 'Reminder turned off.',
    },
  };
  const ICON = { thought: '💭', scripture: '📖', video: '🎬', picture: '🖼️' };
  const CATS = ['scripture', 'pmg', 'prayer', 'temple', 'church', 'health', 'papers', 'service', 'other'];

  const $ = (id) => document.getElementById(id);
  let lang = 'es';
  try {
    lang = localStorage.getItem('pmm-lang') === 'en' ? 'en' : 'es';
  } catch (_) {}
  let tab = 'goals';
  // A doctor or dentist of the mission papers who is not in the program: the app is only the Papeles tab.
  let providerOnly = false;
  const papersRoot = document.createElement('div');
  let data = null;
  let loadErr = false;
  let groupFilter = '';
  let dialog = null; // {type: 'goal'|'checkin'|'post', ...}
  const expanded = new Set();
  const files = new Map(); // photo id -> File, for the share sheet (it opens only straight from a tap)

  const k = () => L[lang];
  const esc = (v) => String(v == null ? '' : v).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
  const today = () => {
    const d = new Date();
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  };
  const fmtDay = (d) => {
    if (!d) return '';
    const [y, m, dd] = d.split('-').map(Number);
    return new Date(y, m - 1, dd).toLocaleDateString(lang, { day: 'numeric', month: 'short', year: 'numeric' });
  };
  const fmtWhen = (ms) => new Date(ms).toLocaleDateString(lang, { weekday: 'short', day: 'numeric', month: 'short' });
  const uid = (prefix) => {
    const g = crypto.randomUUID();
    return prefix + ':P' + String(Math.abs(parseInt(g.slice(0, 8), 16) | 0) % 1000).padStart(3, '0') + ':' + g;
  };
  // Links in text become clickable (https only); everything else stays text.
  const linkify = (text) =>
    esc(text).replace(/https:\/\/[^\s<]+[^\s<.,;:!?)]/g, (u) => `<a href="${u}" target="_blank" rel="noopener">${u}</a>`);
  const sx = (g) => (g === 'F' ? '<span class="sx f">Hna.</span>' : g === 'M' ? '<span class="sx m">Hno.</span>' : '');

  function toast(msg) {
    const t = $('toast');
    t.textContent = msg;
    t.classList.add('show');
    clearTimeout(toast.h);
    toast.h = setTimeout(() => t.classList.remove('show'), 3200);
  }

  // ----------------------------------------------------------------------------------------------------- the API

  const login = () => {
    location.href = '/auth/login?returnTo=' + encodeURIComponent('/pmm');
  };

  async function call(method, url, body, type) {
    const headers = { Accept: 'application/json', 'X-Requested-With': 'ysa14' };
    if (body !== undefined && body !== null) headers['Content-Type'] = type || 'application/json';
    const r = await fetch(url, { method, headers, body: type ? body : body == null ? undefined : JSON.stringify(body), credentials: 'same-origin' });
    if (r.status === 401) {
      login();
      throw { message: 'signin' };
    }
    let env = null;
    try {
      env = await r.json();
    } catch (_) {}
    if (!r.ok) {
      const v = env && env.validationErrors;
      let msg = null;
      if (Array.isArray(v) && v.length) msg = v[0].message;
      else if (v && typeof v === 'object') msg = (Object.values(v)[0] || [])[0];
      throw { status: r.status, message: msg || (env && env.message) || null };
    }
    return env ? env.payload : null;
  }

  async function load() {
    try {
      data = await call('GET', '/api/mentorship');
      loadErr = false;
      // Not in the program: maybe a doctor or dentist of the mission papers (approved, or waiting for the bishopric).
      if (data && data.me && data.me.role === 'none' && window.ysaMissionPapers) {
        const papers = await call('GET', '/api/mission-papers').catch(() => null);
        providerOnly = !!(papers && (papers.me.role === 'provider' || (papers.providers || []).length));
        if (providerOnly) tab = 'papers';
      }
    } catch (e) {
      if (e && e.message === 'signin') return;
      loadErr = true;
    }
    render();
    prefetchPictures();
  }

  // ------------------------------------------------------------------------------------------- who sees what

  const me = () => (data && data.me) || { role: 'none' };
  const person = (id) => (data ? data.people.find((p) => p.id === id) : null);
  const all = () => ['bishopric', 'leader'].includes(me().role);

  // People whose goals this person may set (the API decides; this only shows the buttons).
  function editsGoalsOf(p) {
    const r = me().role;
    if (!p || p.kind === 'manager') return false;
    if (r === 'bishopric') return true;
    if (r === 'mentor') return p.kind === 'pm' && p.mentorId === me().personId;
    if (r === 'manager') {
      if (p.kind === 'mentor') return p.managerId === me().personId;
      const m = person(p.mentorId);
      return !!m && m.managerId === me().personId;
    }
    return false;
  }

  // The groups (mentor ids) this person may share with.
  function postGroups() {
    const r = me().role;
    const mentors = data.people.filter((p) => p.kind === 'mentor');
    if (r === 'bishopric') return mentors;
    if (r === 'mentor') return mentors.filter((m) => m.id === me().personId);
    if (r === 'manager') return mentors.filter((m) => m.managerId === me().personId);
    return [];
  }

  // ------------------------------------------------------------------------------------------------- the page

  function render() {
    const t = k();
    document.documentElement.lang = lang;
    $('sub').textContent = t.sub;
    document.querySelectorAll('.lang button').forEach((b) => b.setAttribute('aria-pressed', String(b.dataset.lang === lang)));
    const role = me().role;
    // The way back to the bishopric tool, for everyone in the ward who uses this app. Not for the external managers,
    // the doctors and dentists, or someone not in the program: they don't use /app, and opening it would only file an
    // access request in the bishopric's Accesos tab. The bishopric and the mission leader land on their Mentoría tab.
    const back = $('back');
    back.hidden = !data || providerOnly || role === 'none' || role === 'manager';
    back.textContent = t.back;
    back.href = all() ? '/app#mentorship' : '/app';
    $('nav').innerHTML =
      data && (role !== 'none' || providerOnly)
        ? Object.keys(t.tabs).filter((v) => !providerOnly || v === 'papers').map((v) => `<button data-a="tab" data-v="${v}" class="${v === tab ? 'on' : ''}">${esc(t.tabs[v])}</button>`).join('')
        : '';
    const main = $('main');
    if (!data) {
      main.innerHTML = loadErr ? `<div class="empty">${esc(t.loadErr)}<br><br><button data-a="retry">${esc(t.retry)}</button></div>` : '<div class="empty">…</div>';
      return;
    }
    const outLink = `<p class="small" style="text-align:center;margin-top:30px"><a href="/auth/logout" style="color:var(--mut)">${esc(t.out)}</a></p>`;
    if (tab === 'papers' && window.ysaMissionPapers && (role !== 'none' || providerOnly)) {
      main.innerHTML = '';
      main.appendChild(papersRoot);
      main.insertAdjacentHTML('beforeend', outLink);
      window.ysaMissionPapers.mount(papersRoot, { lang, toast });
      return;
    }
    if (role === 'none') {
      main.innerHTML = `<div class="empty">${esc(t.none)}</div>${outLink}`;
      return;
    }
    const hello = `<div class="hello">${t.hello(esc(me().name || ''))} ${esc(t.roleLine[role] || '')}</div>`;
    main.innerHTML = (tab === 'goals' ? hello + goalsView() : tab === 'shared' ? sharedView() : groupView()) + outLink;
  }

  function goalCard(g) {
    const t = k();
    const owner = person(g.personId);
    const canCheck = me().role !== 'leader';
    const cks = g.checkIns || [];
    const show = expanded.has(g.id) ? cks : cks.slice(0, 2);
    return `<div class="goal ${esc(g.status)}"><div class="t"><b>${esc(g.title)}</b><span class="st ${esc(g.status)}">${esc(t.statuses[g.status] || g.status)}</span></div>
<div class="meta">${esc(t.cats[g.category] || g.category)}${g.targetDate ? ` · ${esc(t.due)} ${esc(fmtDay(g.targetDate))}` : ''}${g.setBy ? ` · ${esc(t.setBy)} ${esc(g.setBy)}` : ''}</div>
${g.details ? `<div style="margin-top:4px;white-space:pre-wrap">${linkify(g.details)}</div>` : ''}
${show.map((c) => `<div class="ck"><span class="mut">${esc(fmtDay(c.date))} · ${esc(c.author || '')}</span><br>${linkify(c.note)}</div>`).join('')}
<div class="acts">${canCheck ? `<button class="sm" data-a="checkin" data-id="${esc(g.id)}">${esc(t.checkIn)}</button>` : ''}${
      g.canEdit && editsGoalsOf(owner) ? `<button class="sm" data-a="editGoal" data-id="${esc(g.id)}">${esc(t.edit)}</button>` : ''
    }${cks.length > 2 && !expanded.has(g.id) ? `<button class="sm" data-a="more" data-id="${esc(g.id)}">${esc(t.more(cks.length - 2))}</button>` : ''}</div></div>`;
  }

  function ownerSection(p, heading) {
    const t = k();
    const gs = data.goals.filter((g) => g.personId === p.id);
    // A PM's ministering plan: the API sends planUpdated only to who may see it (their mentor, manager, the bishopric, the mission leader).
    const plan = p.kind === 'pm' && p.planUpdated != null && window.ysaMinisteringPlan
      ? `<button class="sm" data-a="plan" data-person="${esc(p.id)}">${esc(p.planUpdated ? t.plan : t.planNew)}</button> `
      : '';
    return `<div class="who"><h3>${sx(p.gender)}${esc(heading || p.name)}</h3><span class="tag">${esc(t.kinds[p.kind])}</span><span style="flex:1"></span>${plan}${
      editsGoalsOf(p) ? `<button class="sm pri" data-a="newGoal" data-person="${esc(p.id)}">${esc(t.addGoal)}</button>` : ''
    }</div>${gs.length ? gs.map(goalCard).join('') : `<div class="mut small">${esc(t.noGoals)}</div>`}`;
  }

  function goalsView() {
    const t = k();
    const people = data.people;
    const myId = me().personId;
    const meP = person(myId);
    let html = '';
    if (meP && meP.kind !== 'manager') html += ownerSection(meP, t.myGoals);
    // Then each group: the mentor (unless it is me) and their PMs.
    const mentors = people.filter((p) => p.kind === 'mentor');
    for (const m of mentors) {
      const pms = people.filter((p) => p.kind === 'pm' && p.mentorId === m.id && p.id !== myId);
      const showMentor = m.id !== myId && (all() || me().role === 'manager');
      if (!pms.length && !showMentor) continue;
      if (all() || me().role === 'manager') html += `<h2 style="margin-top:24px">${esc(t.groupOf)} ${esc(m.name)}</h2>`;
      if (showMentor) html += ownerSection(m);
      for (const p of pms) html += ownerSection(p);
    }
    if (all()) {
      const loose = people.filter((p) => p.kind === 'pm' && !person(p.mentorId));
      for (const p of loose) html += ownerSection(p);
    }
    return html || `<div class="empty">${esc(t.noGoals)}</div>`;
  }

  function postCard(p) {
    const t = k();
    const groups = new Set(data.posts.map((x) => x.groupId));
    const g = person(p.groupId);
    return `<div class="post"><div class="h"><b>${esc(p.author || '')}</b><span>${esc(fmtWhen(p.created))}</span>${
      groups.size > 1 && g ? `<span class="tag">${esc(t.groupOf)} ${esc(g.name)}</span>` : ''
    }</div>
<h4>${ICON[p.kind] || ''} ${esc(p.title || t.postKinds[p.kind] || '')}</h4>
${p.scriptureRef ? `<div class="ref">${esc(p.scriptureRef)}</div>` : ''}
${p.body ? `<div class="body">${linkify(p.body)}</div>` : ''}
${p.linkUrl ? `<div style="margin-top:6px"><a href="${esc(p.linkUrl)}" target="_blank" rel="noopener">${esc(p.linkUrl)}</a></div>` : ''}
${p.photoId ? `<img alt="" loading="lazy" src="/api/mentorship/photos/${encodeURIComponent(p.photoId)}">` : ''}
<div class="acts"><button class="sm wa" data-a="wa" data-id="${esc(p.id)}">${esc(t.wa)}</button>${
      p.canEdit ? `<button class="sm" data-a="editPost" data-id="${esc(p.id)}">${esc(t.edit)}</button>` : ''
    }</div></div>`;
  }

  function sharedView() {
    const t = k();
    const canPost = me().canPost && postGroups().length > 0;
    const groups = [...new Set(data.posts.map((p) => p.groupId))].map(person).filter(Boolean);
    const posts = data.posts.filter((p) => !groupFilter || p.groupId === groupFilter);
    return `<div class="bar"><h2>${esc(t.tabs.shared)}</h2><span class="sp"></span>${canPost ? `<button class="pri" data-a="newPost">${esc(t.share)}</button>` : ''}</div>
<p class="small mut" style="margin-top:-4px">${esc(t.waHelp)}</p>
${groups.length > 1 ? `<div class="bar">${[{ id: '', name: t.allGroups }, ...groups]
      .map((g) => `<button class="sm${g.id === groupFilter ? ' pri' : ''}" data-a="filter" data-v="${esc(g.id)}">${esc(g.id ? g.name : g.name)}</button>`)
      .join('')}</div>` : ''}
${posts.length ? posts.map(postCard).join('') : `<div class="empty">${esc(t.noPosts)}</div>`}`;
  }

  // The person's own weekly WhatsApp reminder (PMs and mentors, once WhatsApp is set up on the server).
  function reminderCard() {
    const t = k();
    const mine = person(me().personId);
    if (!data.remindersOn || !mine || mine.kind === 'manager' || mine.whatsApp == null) return '';
    const r = mine.lastReminderResult || '';
    const result = r.startsWith('failed') ? t.remResults.failed : t.remResults[r] || r;
    const last = mine.lastReminderAt ? ` ${esc(t.remLast)}: ${esc(fmtWhen(mine.lastReminderAt))} (${esc(result)}).` : '';
    return `<div class="person" style="display:block"><b>${esc(t.remTitle)}</b><div class="small" style="color:var(--mut);margin:4px 0 8px">${esc(t.remHelp)}</div>
<label class="f">${esc(t.remPhone)}<input id="rem-phone" type="tel" maxlength="40" autocomplete="tel" value="${esc(mine.phone || '')}"></label>
<div style="display:flex;gap:8px;align-items:center;flex-wrap:wrap">${mine.whatsApp ? `<span class="small"><b>${esc(t.remIsOn)}</b>${last}</span><span style="flex:1"></span><button data-a="remind" data-v="off">${esc(t.remOff)}</button>` : `<button class="pri" data-a="remind" data-v="on">${esc(t.remOn)}</button>`}</div></div>`;
  }

  async function saveReminder(on) {
    const t = k();
    const phone = ($('rem-phone') || {}).value;
    try {
      await call('PUT', '/api/mentorship/me/reminders', { on, phone: phone == null ? null : phone.trim() || null });
      toast(on ? t.remSavedOn : t.remSavedOff);
      await load();
    } catch (e) {
      if (e && e.message === 'signin') return;
      toast((e && e.message) || t.err);
    }
  }

  function groupView() {
    const t = k();
    const others = data.people.filter((p) => p.id !== me().personId);
    const card = (p) => {
      const phone = String(p.phone || '').replace(/[^\d]/g, '');
      return `<div class="person"><div class="n">${sx(p.gender)}<b>${esc(p.name)}</b><small>${esc(t.kinds[p.kind])}${p.email ? ' · ' + esc(p.email) : ''}</small></div>${
        phone ? `<a class="wa" href="https://wa.me/${esc(phone)}" target="_blank" rel="noopener">${esc(t.call)}</a>` : ''
      }${p.email ? ` <a href="mailto:${esc(p.email)}" class="small">${esc(t.mail)}</a>` : ''}</div>`;
    };
    return `${reminderCard()}<div class="bar"><h2>${esc(t.people)}</h2></div>${others.length ? others.map(card).join('') : `<div class="empty">${esc(t.noPeople)}</div>`}`;
  }

  // ----------------------------------------------------------------------------------------------- the dialogs

  function openDialog(d) {
    dialog = d;
    drawDialog();
  }

  function closeDialog() {
    dialog = null;
    $('ov').classList.remove('show');
  }

  function drawDialog() {
    if (!dialog) return closeDialog();
    const t = k();
    const d = dialog;
    let html = '';
    if (d.type === 'goal') {
      html = `<h3>${esc(d.isNew ? t.goalNew : t.goalEdit)}</h3><div class="mut small" style="margin:-6px 0 10px">${esc((person(d.personId) || {}).name || '')}</div>
<label class="f">${esc(t.title)}<input id="g-title" maxlength="200" value="${esc(d.title || '')}" placeholder="${esc(t.titleHint)}"></label>
<div class="f2"><label class="f">${esc(t.cat)}<select id="g-cat">${CATS.map((c) => `<option value="${c}"${c === (d.category || 'other') ? ' selected' : ''}>${esc(t.cats[c])}</option>`).join('')}</select></label>
<label class="f">${esc(t.target)}<input id="g-target" type="date" value="${esc(d.targetDate || '')}"></label></div>
<label class="f">${esc(t.details)}<textarea id="g-details" rows="3" maxlength="2000">${esc(d.details || '')}</textarea></label>
${d.isNew ? '' : `<label class="f">${esc(t.status)}<select id="g-status">${['active', 'done', 'dropped'].map((s) => `<option value="${s}"${s === d.status ? ' selected' : ''}>${esc(t.statuses[s])}</option>`).join('')}</select></label>`}
<div class="dacts">${d.isNew ? '' : `<button class="danger sm" data-a="delGoal">${esc(t.del)}</button>`}<span class="sp"></span><button data-a="close">${esc(t.cancel)}</button><button class="pri" data-a="saveGoal">${esc(t.save)}</button></div>`;
    } else if (d.type === 'checkin') {
      const g = data.goals.find((x) => x.id === d.goalId);
      html = `<h3>${esc(t.ckTitle)}</h3><div style="margin:-6px 0 10px"><b>${esc(g ? g.title : '')}</b></div>
<label class="f">${esc(t.ckNote)}<textarea id="c-note" rows="4" maxlength="1000"></textarea></label>
<label class="f">${esc(t.ckDate)}<input id="c-date" type="date" value="${today()}" max="${today()}"></label>
${g && g.status === 'done' ? `<label class="chk"><input type="checkbox" id="c-reopen"> ${esc(t.ckReopen)}</label>` : `<label class="chk"><input type="checkbox" id="c-done"> ${esc(t.ckDone)}</label>`}
<div class="dacts"><span class="sp"></span><button data-a="close">${esc(t.cancel)}</button><button class="pri" data-a="saveCheckin">${esc(t.save)}</button></div>`;
    } else if (d.type === 'post') {
      const groups = postGroups();
      html = `<h3>${esc(t.shareTitle)}</h3>
${d.isNew && groups.length > 1 ? `<label class="f">${esc(t.group)}<select id="p-group">${groups.map((g) => `<option value="${esc(g.id)}"${g.id === d.groupId ? ' selected' : ''}>${esc(t.groupOf)} ${esc(g.name)}</option>`).join('')}</select></label>` : ''}
<label class="f">${esc(t.cat)}<select id="p-kind">${Object.keys(t.postKinds).map((v) => `<option value="${v}"${v === d.kind ? ' selected' : ''}>${ICON[v]} ${esc(t.postKinds[v])}</option>`).join('')}</select></label>
<label class="f">${esc(t.postTitle)}<input id="p-title" maxlength="200" value="${esc(d.title || '')}"></label>
${d.kind === 'scripture' ? `<label class="f">${esc(t.ref)}<input id="p-ref" maxlength="100" value="${esc(d.scriptureRef || '')}" placeholder="${esc(t.refHint)}"></label>` : ''}
<label class="f">${esc(t.body)}<textarea id="p-body" rows="5" maxlength="4000">${esc(d.body || '')}</textarea></label>
${d.kind === 'video' || d.linkUrl ? `<label class="f">${esc(t.link)}<input id="p-link" type="url" maxlength="500" value="${esc(d.linkUrl || '')}" placeholder="${esc(t.linkHint)}"></label>` : ''}
<label class="f">${esc(t.pic)}</label>
${d.photoId ? `<img class="pic" alt="" src="${esc(d.photoPreview || '/api/mentorship/photos/' + encodeURIComponent(d.photoId))}"><button class="sm" data-a="picRemove" style="margin-top:6px">${esc(t.picRemove)}</button>` : ''}
<label class="f" style="margin-top:6px"><input id="p-file" type="file" accept="image/*"></label><div id="p-upl" class="help"></div>
<div class="dacts">${d.isNew ? '' : `<button class="danger sm" data-a="delPost">${esc(t.del)}</button>`}<span class="sp"></span><button data-a="close">${esc(t.cancel)}</button><button class="pri" data-a="savePost">${esc(t.save)}</button></div>`;
    }
    $('dlg').innerHTML = html;
    $('ov').classList.add('show');
  }

  const val = (id) => {
    const x = $(id);
    return x ? x.value.trim() : undefined;
  };

  function readPost() {
    const d = dialog;
    if (!d || d.type !== 'post') return;
    if (val('p-group') !== undefined) d.groupId = val('p-group');
    d.kind = val('p-kind') || d.kind;
    d.title = val('p-title');
    if (val('p-ref') !== undefined) d.scriptureRef = val('p-ref');
    d.body = $('p-body') ? $('p-body').value : d.body;
    if (val('p-link') !== undefined) d.linkUrl = val('p-link');
  }

  async function saveGoal() {
    const t = k();
    const d = dialog;
    const doc = {
      personId: d.personId,
      title: val('g-title'),
      category: val('g-cat'),
      details: $('g-details').value,
      targetDate: val('g-target') || null,
      status: val('g-status') || d.status || 'active',
    };
    try {
      await call('PUT', '/api/mentorship/goals/' + encodeURIComponent(d.id), doc);
      closeDialog();
      toast(t.saved);
      await load();
    } catch (e) {
      toast((e && e.message) || t.err);
    }
  }

  async function saveCheckin() {
    const t = k();
    const d = dialog;
    const done = $('c-done') && $('c-done').checked;
    const reopen = $('c-reopen') && $('c-reopen').checked;
    const doc = { id: uid('YSMK'), note: $('c-note').value, date: val('c-date') || today(), status: done ? 'done' : reopen ? 'active' : null };
    try {
      await call('POST', '/api/mentorship/goals/' + encodeURIComponent(d.goalId) + '/checkins', doc);
      closeDialog();
      toast(t.saved);
      await load();
    } catch (e) {
      toast((e && e.message) || t.err);
    }
  }

  async function savePost() {
    const t = k();
    readPost();
    const d = dialog;
    const doc = {
      groupId: d.groupId,
      kind: d.kind,
      title: d.title || null,
      body: d.body || null,
      scriptureRef: d.kind === 'scripture' ? d.scriptureRef || null : null,
      linkUrl: d.linkUrl || null,
      photoId: d.photoId || null,
    };
    try {
      await call('PUT', '/api/mentorship/posts/' + encodeURIComponent(d.id), doc);
      closeDialog();
      toast(t.saved);
      tab = 'shared';
      await load();
    } catch (e) {
      toast((e && e.message) || t.err);
    }
  }

  async function remove(button, url) {
    const t = k();
    if (!button.dataset.sure) {
      button.dataset.sure = '1';
      button.textContent = t.sure;
      return;
    }
    try {
      await call('DELETE', url);
      closeDialog();
      toast(t.deleted);
      await load();
    } catch (e) {
      toast((e && e.message) || t.err);
    }
  }

  // Pictures are made smaller (1600 px, JPEG) before they go up; a GIF stays as it is.
  async function shrink(file) {
    if (file.type === 'image/gif') return file;
    const url = URL.createObjectURL(file);
    try {
      const img = await new Promise((res, rej) => {
        const i = new Image();
        i.onload = () => res(i);
        i.onerror = rej;
        i.src = url;
      });
      const scale = Math.min(1, 1600 / Math.max(img.naturalWidth, img.naturalHeight));
      const c = document.createElement('canvas');
      c.width = Math.round(img.naturalWidth * scale);
      c.height = Math.round(img.naturalHeight * scale);
      const g = c.getContext('2d');
      g.fillStyle = '#fff';
      g.fillRect(0, 0, c.width, c.height);
      g.drawImage(img, 0, 0, c.width, c.height);
      return await new Promise((res) => c.toBlob((b) => res(b || file), 'image/jpeg', 0.86));
    } catch (_) {
      return file;
    } finally {
      URL.revokeObjectURL(url);
    }
  }

  async function upload(file) {
    const t = k();
    readPost();
    if ($('p-upl')) $('p-upl').textContent = t.uploading;
    try {
      const blob = await shrink(file);
      const r = await call('POST', '/api/mentorship/photos', blob, blob.type || 'image/jpeg');
      if (dialog && dialog.type === 'post') {
        dialog.photoId = r.id;
        dialog.photoPreview = URL.createObjectURL(blob);
        if (dialog.kind === 'thought') dialog.kind = 'picture';
        drawDialog();
      }
    } catch (_) {
      if ($('p-upl')) $('p-upl').textContent = '';
      toast(t.picErr);
    }
  }

  // ---------------------------------------------------------------------------------------------- WhatsApp

  // The message: in the ward's language (Spanish), with WhatsApp's *bold*.
  function shareText(p) {
    const lines = [`${ICON[p.kind] || ''} *${p.title || L.es.postKinds[p.kind] || ''}*`.trim()];
    if (p.scriptureRef) lines.push(`_${p.scriptureRef}_`);
    if (p.body) lines.push('', p.body);
    if (p.linkUrl) lines.push('', p.linkUrl);
    lines.push('', `— ${p.author || ''}`.trim());
    return lines.join('\n');
  }

  // The share sheet opens only straight from a tap, with the file already in hand: fetch the pictures beforehand.
  function prefetchPictures() {
    if (!navigator.canShare || !data) return;
    for (const p of data.posts.slice(0, 30)) {
      if (!p.photoId || files.has(p.photoId)) continue;
      files.set(p.photoId, null);
      fetch('/api/mentorship/photos/' + encodeURIComponent(p.photoId), { credentials: 'same-origin' })
        .then((r) => (r.ok ? r.blob() : null))
        .then((b) => {
          if (!b) return;
          const ext = (b.type.split('/')[1] || 'jpg').replace('jpeg', 'jpg');
          const f = new File([b], 'pmm.' + ext, { type: b.type });
          if (navigator.canShare({ files: [f] })) files.set(p.photoId, f);
        })
        .catch(() => {});
    }
  }

  async function share(p) {
    const text = shareText(p);
    const f = p.photoId ? files.get(p.photoId) : null;
    if (navigator.share) {
      try {
        if (f && navigator.canShare({ files: [f] })) await navigator.share({ files: [f], text });
        else await navigator.share({ text });
        return;
      } catch (err) {
        if (err && err.name === 'AbortError') return;
      }
    }
    window.open('https://wa.me/?text=' + encodeURIComponent(text), '_blank', 'noopener');
  }

  // ------------------------------------------------------------------------------------------------- events

  document.addEventListener('click', (ev) => {
    const lb = ev.target.closest('.lang button');
    if (lb) {
      lang = lb.dataset.lang === 'en' ? 'en' : 'es';
      try {
        localStorage.setItem('pmm-lang', lang);
      } catch (_) {}
      render();
      if (dialog) drawDialog();
      return;
    }
    if (ev.target === $('ov')) return closeDialog();
    const b = ev.target.closest('[data-a]');
    if (!b) return;
    const a = b.dataset.a;
    const id = b.dataset.id;
    if (a === 'tab') {
      tab = b.dataset.v;
      return render();
    }
    if (a === 'retry') return load();
    if (a === 'remind') return saveReminder(b.dataset.v === 'on');
    if (a === 'more') {
      expanded.add(id);
      return render();
    }
    if (a === 'filter') {
      groupFilter = b.dataset.v;
      return render();
    }
    if (a === 'plan') {
      const p = person(b.dataset.person);
      return window.ysaMinisteringPlan.open({ personId: b.dataset.person, name: p ? p.name : '', lang, toast, onSaved: load });
    }
    if (a === 'newGoal') return openDialog({ type: 'goal', isNew: true, id: uid('YSMG'), personId: b.dataset.person, category: 'scripture', status: 'active' });
    if (a === 'editGoal') {
      const g = data.goals.find((x) => x.id === id);
      if (g) openDialog({ type: 'goal', isNew: false, ...g });
      return;
    }
    if (a === 'checkin') return openDialog({ type: 'checkin', goalId: id });
    if (a === 'newPost') {
      const groups = postGroups();
      return openDialog({ type: 'post', isNew: true, id: uid('YSMS'), groupId: groupFilter && groups.some((g) => g.id === groupFilter) ? groupFilter : (groups[0] || {}).id, kind: 'thought' });
    }
    if (a === 'editPost') {
      const p = data.posts.find((x) => x.id === id);
      if (p) openDialog({ type: 'post', isNew: false, ...p });
      return;
    }
    if (a === 'wa') {
      const p = data.posts.find((x) => x.id === id);
      if (p) share(p);
      return;
    }
    if (a === 'close') return closeDialog();
    if (a === 'saveGoal') return saveGoal();
    if (a === 'saveCheckin') return saveCheckin();
    if (a === 'savePost') return savePost();
    if (a === 'picRemove' && dialog) {
      readPost();
      dialog.photoId = null;
      dialog.photoPreview = null;
      return drawDialog();
    }
    if (a === 'delGoal' && dialog) return remove(b, '/api/mentorship/goals/' + encodeURIComponent(dialog.id));
    if (a === 'delPost' && dialog) return remove(b, '/api/mentorship/posts/' + encodeURIComponent(dialog.id));
  });

  document.addEventListener('change', (ev) => {
    if (!dialog || dialog.type !== 'post') return;
    if (ev.target.id === 'p-file' && ev.target.files && ev.target.files[0]) return upload(ev.target.files[0]);
    if (ev.target.id === 'p-kind') {
      readPost();
      return drawDialog();
    }
  });

  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' && dialog) closeDialog();
  });

  // Fresh data when the app comes back to the front (phones keep installed apps open for days).
  document.addEventListener('visibilitychange', () => {
    if (document.visibilityState === 'visible' && data && !dialog) load();
  });

  render();
  load();
})();
