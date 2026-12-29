// Mission papers (Papeles misionales) of the mentorship program: each future missionary's paperwork, the doctor and
// dentist they pick for their physical and dental exams, reviews of them, and the exam forms.
//
// One file for both pages:
//   - the PMM app (pmm.js) shows it as its Papeles tab with window.ysaMissionPapers.mount(el, { lang, toast }), and,
//     for an approved doctor or dentist (who is not in the program), as the whole app;
//   - the bishopric tool (index.html) shows it as the Papeles tab through window.ysaViews.papers, for the bishopric,
//     the clerks and the mission leader.
//
// Who sees what is the API's (/api/mission-papers): a PM their own papers and the approved providers; a mentor or
// manager their PMs' papers, and that a form arrived, never the form; a provider only the PMs who picked them and
// their own uploads; the bishopric and the clerks everything. Only the bishopric approves providers. Hiding things here
// is not what keeps them private.
(function () {
  const STEPS = ['portal', 'physical', 'dental', 'immunizations', 'photo', 'passport', 'bishop', 'stake', 'submitted', 'call'];
  const L = {
    es: {
      tab: 'Papeles',
      title: 'Papeles misionales',
      loadErr: 'No se pudieron cargar los papeles.',
      retry: 'Reintentar',
      none: 'No tienes papeles misionales con este correo.',
      waiting: 'Gracias por inscribirte. El obispado está revisando tu solicitud; cuando te aprueben recibirás un correo para entrar.',
      declined: 'El obispado no aprobó la solicitud.',
      intro: {
        pm: 'Lleva aquí tus papeles misionales. Elige tu médico y tu dentista para los exámenes; ellos suben el formulario lleno a tu perfil y los secretarios lo recogen.',
        mentor: 'Los papeles de tus futuros misioneros. Los formularios médicos solo los abren ellos, el obispado y los secretarios.',
        manager: 'Los papeles de los futuros misioneros de tus grupos. Los formularios médicos solo los abren ellos, el obispado y los secretarios.',
        leader: 'Los papeles de todos los futuros misioneros (solo lectura). Los formularios médicos solo los abren el obispado y los secretarios.',
        bishopric: 'Los papeles de cada futuro misionero, los médicos y dentistas (tú los apruebas) y los formularios.',
        clerk: 'Los papeles de cada futuro misionero y sus formularios médicos para recoger.',
        provider: 'Aquí ves a los futuros misioneros que te eligieron. Descarga el formulario en blanco, llénalo después del examen y súbelo a su perfil. También puedes subir tu factura; solo la ven el obispado y los secretarios.',
      },
      sections: { people: 'Futuros misioneros', providers: 'Médicos y dentistas', blanks: 'Formularios en blanco' },
      steps: {
        portal: 'Cuenta y recomendación en el portal misional',
        physical: 'Examen físico (médico)',
        dental: 'Examen dental (dentista)',
        immunizations: 'Vacunas al día',
        photo: 'Foto misional',
        passport: 'Pasaporte o identificación',
        bishop: 'Entrevista con el obispo',
        stake: 'Entrevista con el presidente de estaca',
        submitted: 'Recomendación enviada',
        call: 'Llamamiento recibido',
      },
      progress: (d, n) => `${d} de ${n} pasos`,
      mentor: 'Mentor',
      doctor: 'Médico',
      dentist: 'Dentista',
      kinds: { doctor: 'Médico', dentist: 'Dentista' },
      formKinds: { physical: 'Examen físico', dental: 'Examen dental', invoice: 'Factura' },
      pick: 'Elegir',
      change: 'Cambiar',
      noPick: 'Sin elegir',
      pickTitle: (k) => (k === 'doctor' ? 'Elige tu médico' : 'Elige tu dentista'),
      pickNone: 'Todavía no hay proveedores aprobados de este tipo. Pregunta al obispado.',
      choose: 'Elegir este consultorio',
      chooseNone: 'Quitar mi elección',
      forms: 'Formularios',
      noForms: 'Ningún formulario todavía.',
      received: 'Recibido',
      retrieved: 'Recogido',
      notRetrieved: 'Por recoger',
      by: 'por',
      open: 'Descargar',
      del: 'Quitar',
      sure: '¿Seguro? Toca otra vez',
      upload: (k) => `Subir ${k === 'invoice' ? 'factura' : k === 'dental' ? 'examen dental' : 'examen físico'}`,
      invoiceHelp: 'Las facturas solo las ven el obispado, los secretarios y quien la subió; el futuro misionero no.',
      uploadHelp: 'PDF, o una foto (JPEG o PNG) del formulario, hasta 10 MB.',
      uploading: 'Subiendo…',
      uploaded: 'Formulario subido.',
      uploadErr: 'No se pudo subir (PDF, JPEG o PNG, hasta 10 MB).',
      blankHelp: 'Los médicos y dentistas descargan aquí el formulario para llenar.',
      noBlanks: 'El obispado todavía no ha subido los formularios en blanco.',
      addBlank: (k) => `+ ${k === 'dental' ? 'Formulario dental' : 'Formulario físico'} en blanco`,
      edit: 'Editar',
      save: 'Guardar',
      cancel: 'Cancelar',
      saved: 'Guardado.',
      err: 'No se pudo guardar.',
      note: 'Nota',
      date: 'Fecha',
      stepsTitle: 'Pasos',
      stepsEdit: 'Editar pasos',
      updated: 'Actualizado por',
      reviews: (n) => (n === 1 ? '1 opinión' : `${n} opiniones`),
      noReviews: 'Sin opiniones todavía',
      review: 'Dar mi opinión',
      reviewEdit: 'Cambiar mi opinión',
      reviewTitle: '¿Cómo te fue?',
      reviewHelp: 'Ayuda a los siguientes futuros misioneros a elegir. Otros la ven sin tu nombre.',
      stars: 'Estrellas',
      comment: 'Comentario',
      reviewDel: 'Borrar mi opinión',
      hidden: 'Oculta',
      hide: 'Ocultar',
      show: 'Mostrar',
      speaks: 'Idiomas',
      pending: 'Por aprobar',
      approved: 'Aprobado',
      declinedTag: 'No aprobado',
      statuses: { pending: 'Por aprobar', approved: 'Aprobado', declined: 'No aprobado' },
      approve: 'Aprobar e invitar',
      decline: 'No aprobar',
      invite: 'Reenviar invitación',
      remove: 'Quitar',
      decisionNote: 'Nota (opcional)',
      invites: { sent: 'Aprobado. Se envió la invitación por correo.', exists: 'Aprobado. Ya tenía cuenta: ya puede entrar.', disabled: 'Aprobado. Las invitaciones no están configuradas en el servidor.', failed: 'Aprobado, pero no se pudo enviar la invitación.', declined: 'Marcado como no aprobado.' },
      pendingBar: (n) => (n === 1 ? '1 médico o dentista espera tu aprobación.' : `${n} médicos o dentistas esperan tu aprobación.`),
      addProvider: '+ Médico o dentista',
      providerTitle: 'Médico o dentista',
      myProfile: 'Mi perfil',
      kind: 'Tipo',
      name: 'Nombre',
      credentials: 'Título (MD, DO, DDS…)',
      license: 'Número de licencia',
      licenseState: 'Estado de la licencia',
      email: 'Correo (para entrar)',
      phone: 'Teléfono',
      languages: 'Idiomas',
      about: 'Acerca de',
      practices: 'Consultorios',
      practice: 'Consultorio',
      practiceName: 'Nombre del consultorio',
      street: 'Dirección',
      city: 'Ciudad',
      state: 'Estado',
      zip: 'Código postal',
      addPractice: '+ Otro consultorio',
      removePractice: 'Quitar consultorio',
      signedUp: 'Inscrito',
      viaPublic: 'por la página pública',
      viaStaff: 'por el obispado o los secretarios',
      decidedBy: 'Decidió',
      patients: 'Futuros misioneros que te eligieron',
      noPatients: 'Todavía nadie te ha elegido.',
      noPeople: 'Todavía no hay futuros misioneros en el programa.',
      signupLink: 'Página de inscripción para médicos y dentistas',
      copied: 'Enlace copiado.',
    },
    en: {
      tab: 'Papers',
      title: 'Mission papers',
      loadErr: 'Could not load the papers.',
      retry: 'Try again',
      none: 'You have no mission papers with this email.',
      waiting: 'Thank you for signing up. The bishopric is reviewing it; once you are approved you will get an email to sign in.',
      declined: 'The bishopric did not approve the sign-up.',
      intro: {
        pm: 'Keep track of your mission papers here. Pick your doctor and dentist for the exams; they upload the completed form to your profile and the clerks collect it.',
        mentor: "Your potential missionaries' papers. Only they, the bishopric and the clerks open the medical forms.",
        manager: "The papers of your groups' potential missionaries. Only they, the bishopric and the clerks open the medical forms.",
        leader: "Every potential missionary's papers (read only). Only the bishopric and the clerks open the medical forms.",
        bishopric: "Each potential missionary's papers, the doctors and dentists (you approve them) and the forms.",
        clerk: "Each potential missionary's papers and their medical forms to collect.",
        provider: 'Here you see the potential missionaries who picked you. Download the blank form, fill it in after the exam and upload it to their profile. You can also upload your invoice; only the bishopric and the clerks see it.',
      },
      sections: { people: 'Potential missionaries', providers: 'Doctors and dentists', blanks: 'Blank forms' },
      steps: {
        portal: 'Account and recommendation in the missionary portal',
        physical: 'Physical exam (doctor)',
        dental: 'Dental exam (dentist)',
        immunizations: 'Immunizations up to date',
        photo: 'Missionary photo',
        passport: 'Passport or ID',
        bishop: 'Interview with the bishop',
        stake: 'Interview with the stake president',
        submitted: 'Recommendation submitted',
        call: 'Call received',
      },
      progress: (d, n) => `${d} of ${n} steps`,
      mentor: 'Mentor',
      doctor: 'Doctor',
      dentist: 'Dentist',
      kinds: { doctor: 'Doctor', dentist: 'Dentist' },
      formKinds: { physical: 'Physical exam', dental: 'Dental exam', invoice: 'Invoice' },
      pick: 'Pick',
      change: 'Change',
      noPick: 'Not picked',
      pickTitle: (k) => (k === 'doctor' ? 'Pick your doctor' : 'Pick your dentist'),
      pickNone: 'There are no approved providers of this kind yet. Ask the bishopric.',
      choose: 'Pick this office',
      chooseNone: 'Clear my pick',
      forms: 'Forms',
      noForms: 'No forms yet.',
      received: 'Received',
      retrieved: 'Collected',
      notRetrieved: 'To collect',
      by: 'by',
      open: 'Download',
      del: 'Remove',
      sure: 'Sure? Tap again',
      upload: (k) => `Upload ${k === 'invoice' ? 'invoice' : k === 'dental' ? 'dental exam' : 'physical exam'}`,
      invoiceHelp: 'Only the bishopric, the clerks and whoever uploaded it see an invoice; the potential missionary does not.',
      uploadHelp: 'A PDF, or a photo (JPEG or PNG) of the form, up to 10 MB.',
      uploading: 'Uploading…',
      uploaded: 'Form uploaded.',
      uploadErr: 'Could not upload (PDF, JPEG or PNG, up to 10 MB).',
      blankHelp: 'Doctors and dentists download the form to fill in here.',
      noBlanks: 'The bishopric has not uploaded the blank forms yet.',
      addBlank: (k) => `+ Blank ${k === 'dental' ? 'dental' : 'physical'} form`,
      edit: 'Edit',
      save: 'Save',
      cancel: 'Cancel',
      saved: 'Saved.',
      err: 'Could not save.',
      note: 'Note',
      date: 'Date',
      stepsTitle: 'Steps',
      stepsEdit: 'Edit steps',
      updated: 'Updated by',
      reviews: (n) => (n === 1 ? '1 review' : `${n} reviews`),
      noReviews: 'No reviews yet',
      review: 'Write a review',
      reviewEdit: 'Change my review',
      reviewTitle: 'How did it go?',
      reviewHelp: 'Help the next potential missionaries choose. Others see it without your name.',
      stars: 'Stars',
      comment: 'Comment',
      reviewDel: 'Delete my review',
      hidden: 'Hidden',
      hide: 'Hide',
      show: 'Show',
      speaks: 'Languages',
      pending: 'To approve',
      approved: 'Approved',
      declinedTag: 'Not approved',
      statuses: { pending: 'To approve', approved: 'Approved', declined: 'Not approved' },
      approve: 'Approve and invite',
      decline: 'Do not approve',
      invite: 'Send the invitation again',
      remove: 'Remove',
      decisionNote: 'Note (optional)',
      invites: { sent: 'Approved. The invitation was emailed.', exists: 'Approved. They already had an account and can sign in now.', disabled: 'Approved. Invitations are not set up on the server.', failed: 'Approved, but the invitation could not be sent.', declined: 'Marked as not approved.' },
      pendingBar: (n) => (n === 1 ? '1 doctor or dentist is waiting for your approval.' : `${n} doctors or dentists are waiting for your approval.`),
      addProvider: '+ Doctor or dentist',
      providerTitle: 'Doctor or dentist',
      myProfile: 'My profile',
      kind: 'Kind',
      name: 'Name',
      credentials: 'Credentials (MD, DO, DDS…)',
      license: 'License number',
      licenseState: 'License state',
      email: 'Email (to sign in)',
      phone: 'Phone',
      languages: 'Languages',
      about: 'About',
      practices: 'Offices',
      practice: 'Office',
      practiceName: 'Office name',
      street: 'Address',
      city: 'City',
      state: 'State',
      zip: 'ZIP code',
      addPractice: '+ Another office',
      removePractice: 'Remove office',
      signedUp: 'Signed up',
      viaPublic: 'on the public page',
      viaStaff: 'by the bishopric or the clerks',
      decidedBy: 'Decided by',
      patients: 'Potential missionaries who picked you',
      noPatients: 'Nobody has picked you yet.',
      noPeople: 'There are no potential missionaries in the program yet.',
      signupLink: 'Sign-up page for doctors and dentists',
      copied: 'Link copied.',
    },
  };

  // ------------------------------------------------------------------------------------------------- state

  let el = null;
  let ctx = { lang: 'es', toast: () => {} };
  let data = null;
  let loadErr = false;
  let loadedAt = 0;
  let section = 'people';
  let dialog = null;
  const openCards = new Set();
  let confirmAt = null;

  const tx = () => L[ctx.lang] || L.es;
  const esc = (v) => String(v == null ? '' : v).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
  const $ = (id) => document.getElementById(id);
  const today = () => {
    const d = new Date();
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  };
  const fmtDay = (d) => {
    if (!d) return '';
    const [y, m, dd] = d.split('-').map(Number);
    return new Date(y, m - 1, dd).toLocaleDateString(ctx.lang, { day: 'numeric', month: 'short', year: 'numeric' });
  };
  const fmtMs = (ms) => (ms ? new Date(ms).toLocaleDateString(ctx.lang, { day: 'numeric', month: 'short', year: 'numeric' }) : '');
  const uid = (prefix) => {
    const g = crypto.randomUUID();
    return prefix + ':P' + String(Math.abs(parseInt(g.slice(0, 8), 16) | 0) % 1000).padStart(3, '0') + ':' + g;
  };
  const stars = (n) => (n ? '★★★★★'.slice(0, Math.round(n)) + '☆☆☆☆☆'.slice(0, 5 - Math.round(n)) : '');
  const kb = (n) => (n > 1048576 ? (n / 1048576).toFixed(1) + ' MB' : Math.max(1, Math.round(n / 1024)) + ' KB');
  const me = () => (data && data.me) || { role: 'none' };
  const provider = (id) => (data ? data.providers.find((p) => p.id === id) : null);
  const practiceOf = (p, id) => (p ? p.practices.find((x) => x.id === id) || p.practices[0] : null);
  const address = (x) => (x ? [x.street, x.city, [x.state, x.zip].filter(Boolean).join(' ')].filter(Boolean).join(', ') : '');

  function css() {
    if ($('mp-css')) return;
    const s = document.createElement('style');
    s.id = 'mp-css';
    s.textContent = `
.mp{max-width:900px}
.mp-intro{color:var(--mut);margin:0 0 14px;max-width:70ch}
.mp-tabs{display:flex;gap:6px;flex-wrap:wrap;margin-bottom:14px}
.mp-tabs button.on{background:var(--acc);border-color:var(--acc);color:var(--acc-ink,#16264A)}
.mp-card{border:1px solid var(--line);border-radius:12px;background:var(--card);padding:12px 14px;margin-bottom:10px}
.mp-card h3{margin:0;font-size:17px}
.mp-head{display:flex;gap:8px;align-items:center;flex-wrap:wrap}
.mp-head .sp{flex:1}
.mp-mut{color:var(--mut);font-size:13px}
.mp-tag{font-size:12px;font-weight:700;border-radius:999px;padding:2px 9px;background:var(--col);border:1px solid var(--line)}
.mp-tag.pending{background:#fff3cd;color:#7a5a00;border-color:#f0d27a}
.mp-tag.declined{color:#c0392b}
.mp-tag.ok{color:var(--ok,#2d7a4b)}
.mp-bar{height:6px;border-radius:6px;background:var(--col);overflow:hidden;margin:8px 0 4px}
.mp-bar i{display:block;height:100%;background:var(--acc)}
.mp-steps{list-style:none;padding:0;margin:8px 0 0}
.mp-steps li{display:flex;gap:8px;align-items:baseline;padding:4px 0;border-top:1px dashed var(--line)}
.mp-steps li:first-child{border-top:0}
.mp-steps .ck{width:20px;text-align:center;font-weight:800}
.mp-steps .ck.y{color:var(--ok,#2d7a4b)}
.mp-steps .n{flex:1}
.mp-pick{display:grid;grid-template-columns:repeat(auto-fit,minmax(240px,1fr));gap:8px;margin-top:10px}
.mp-pick>div{border:1px solid var(--line);border-radius:10px;padding:8px 10px;background:var(--col)}
.mp-form{display:flex;gap:8px;align-items:center;flex-wrap:wrap;padding:6px 0;border-top:1px dashed var(--line);font-size:14px}
.mp-form .n{flex:1;min-width:160px}
.mp-acts{display:flex;gap:6px;flex-wrap:wrap;margin-top:8px}
.mp-acts button,.mp-acts a.btn{min-height:32px;padding:4px 10px;font-size:14px}
.mp a.btn{display:inline-flex;align-items:center;border:1px solid var(--line);border-radius:8px;background:var(--card);color:inherit;text-decoration:none;font-weight:600}
.mp-stars{color:#C9A23A;letter-spacing:1px}
.mp-review{border-left:3px solid var(--acc);padding:2px 0 2px 8px;margin-top:6px;font-size:14px}
.mp-review.hid{opacity:.55}
.mp-alert{background:#fff3cd;color:#5c4400;border:1px solid #f0d27a;border-radius:10px;padding:10px 12px;margin-bottom:12px;font-weight:700}
.mp-empty{color:var(--mut);padding:18px 4px;text-align:center}
.mp-ov{position:fixed;inset:0;background:rgba(10,14,20,.55);display:none;align-items:flex-start;justify-content:center;padding:4vh 12px;overflow:auto;z-index:40}
.mp-ov.show{display:flex}
.mp-dlg{background:var(--bg);color:var(--ink);border-radius:14px;padding:20px;width:min(620px,100%);box-shadow:0 20px 60px rgba(0,0,0,.3)}
.mp-dlg h3{margin:0 0 12px}
.mp-dlg label.f{display:block;font-size:13px;font-weight:700;color:var(--mut);margin-bottom:10px}
.mp-dlg label.f input,.mp-dlg label.f select,.mp-dlg label.f textarea{display:block;width:100%;margin-top:3px;font-weight:400;color:var(--ink)}
.mp-dlg .f2{display:grid;grid-template-columns:repeat(auto-fit,minmax(170px,1fr));gap:0 10px}
.mp-dlg fieldset{border:1px solid var(--line);border-radius:10px;padding:8px 10px 2px;margin:0 0 10px}
.mp-dlg legend{font-weight:700;font-size:13px;padding:0 4px}
.mp-dlg .dacts{display:flex;gap:8px;flex-wrap:wrap;margin-top:14px}
.mp-dlg .dacts .sp{flex:1}
.mp-dlg .opt{border:1px solid var(--line);border-radius:10px;padding:10px 12px;margin-bottom:10px;background:var(--card)}
.mp-dlg .stepline{display:grid;grid-template-columns:1fr 150px;gap:4px 10px;align-items:center;padding:6px 0;border-top:1px dashed var(--line)}
.mp-dlg .stepline .nt{grid-column:1/-1}
.mp-dlg .starsel{display:flex;gap:4px}
.mp-dlg .starsel button{font-size:22px;min-width:44px;color:#C9A23A}
.mp-dlg .starsel button.on{background:#C9A23A;color:#16264A}
`;
    document.head.appendChild(s);
  }

  // ----------------------------------------------------------------------------------------------- the API

  async function call(method, url, body, type) {
    const headers = { Accept: 'application/json', 'X-Requested-With': 'ysa14' };
    if (body !== undefined && body !== null) headers['Content-Type'] = type || 'application/json';
    const r = await fetch(url, { method, headers, body: type ? body : body == null ? undefined : JSON.stringify(body), credentials: 'same-origin' });
    if (r.status === 401) {
      location.href = '/auth/login?returnTo=' + encodeURIComponent(location.pathname + location.hash);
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
      data = await call('GET', '/api/mission-papers');
      loadErr = false;
      loadedAt = Date.now();
    } catch (e) {
      if (e && e.message === 'signin') return;
      loadErr = true;
    }
    if (ctx.onRole && data) ctx.onRole(me().role, data);
    draw();
  }

  const fail = (e) => {
    if (e && e.message === 'signin') return;
    ctx.toast((e && e.message) || tx().err);
  };

  // ------------------------------------------------------------------------------------------------- drawing

  function draw() {
    if (!el) return;
    const t = tx();
    if (!data) {
      el.innerHTML = loadErr ? `<div class="mp-empty">${esc(t.loadErr)}<br><br><button data-mp="retry">${esc(t.retry)}</button></div>` : '<div class="mp-empty">…</div>';
      return;
    }
    const role = me().role;
    let html = `<div class="mp">`;
    if (role === 'none') {
      const own = data.providers[0];
      html += `<div class="mp-empty">${esc(own ? (own.status === 'declined' ? t.declined : t.waiting) : t.none)}</div>`;
      if (own && own.status === 'declined' && own.decisionNote) html += `<p class="mp-mut" style="text-align:center">${esc(own.decisionNote)}</p>`;
      el.innerHTML = html + '</div>';
      return;
    }
    if (ctx.heading) html += `<h2 style="margin:0 0 6px">${esc(t.title)}</h2>`;
    html += `<p class="mp-intro">${esc(t.intro[role] || '')}</p>`;
    if (role === 'provider') html += providerHome();
    else if (role === 'pm') html += pmHome();
    else {
      const sections = me().staff ? ['people', 'providers', 'blanks'] : ['people', 'providers'];
      const pend = data.providers.filter((p) => p.status === 'pending').length;
      if (me().approves && pend) html += `<div class="mp-alert">${esc(t.pendingBar(pend))} <button data-mp="section" data-v="providers">${esc(t.sections.providers)}</button></div>`;
      html += `<div class="mp-tabs">${sections.map((s) => `<button data-mp="section" data-v="${s}" class="${s === section ? 'on' : ''}">${esc(t.sections[s])}</button>`).join('')}</div>`;
      if (section === 'providers') html += providersList();
      else if (section === 'blanks' && me().staff) html += blanksSection(true);
      else html += data.people.length ? data.people.map((p) => personCard(p, openCards.has(p.id))).join('') : `<div class="mp-empty">${esc(t.noPeople)}</div>`;
    }
    el.innerHTML = html + '</div>';
  }

  function doneCount(p) {
    return STEPS.filter((s) => p.steps[s] && p.steps[s].on).length;
  }

  function stepsList(p) {
    const t = tx();
    return `<ul class="mp-steps">${STEPS.map((s) => {
      const st = p.steps[s] || {};
      return `<li><span class="ck ${st.on ? 'y' : ''}">${st.on ? '✓' : '○'}</span><span class="n">${esc(t.steps[s])}${st.note ? `<br><span class="mp-mut">${esc(st.note)}</span>` : ''}</span><span class="mp-mut">${esc(fmtDay(st.on))}</span></li>`;
    }).join('')}</ul>`;
  }

  function pickBox(p, kind) {
    const t = tx();
    const pid = kind === 'doctor' ? p.doctorId : p.dentistId;
    const xid = kind === 'doctor' ? p.doctorPracticeId : p.dentistPracticeId;
    const prov = provider(pid);
    const pr = practiceOf(prov, xid);
    const mineReview = prov && prov.reviews.find((r) => r.mine);
    const canReview = me().role === 'pm' && prov;
    return `<div><b>${esc(t.kinds[kind])}</b><br>${
      prov
        ? `${esc(prov.name)}${prov.credentials ? ', ' + esc(prov.credentials) : ''}${prov.rating ? ` <span class="mp-stars">${stars(prov.rating)}</span>` : ''}<br><span class="mp-mut">${esc(pr ? [pr.name, address(pr), pr.phone || prov.phone].filter(Boolean).join(' · ') : '')}</span>`
        : `<span class="mp-mut">${esc(t.noPick)}</span>`
    }<div class="mp-acts">${p.canEdit ? `<button data-mp="pick" data-kind="${kind}" data-id="${esc(p.id)}">${esc(prov ? t.change : t.pick)}</button>` : ''}${
      canReview ? `<button data-mp="review" data-id="${esc(prov.id)}">${esc(mineReview ? t.reviewEdit : t.review)}</button>` : ''
    }</div></div>`;
  }

  function formsList(p) {
    const t = tx();
    const up = (p.canUpload || [])
      .map((k) => `<label class="btn" style="cursor:pointer;display:inline-flex;align-items:center;min-height:32px;padding:4px 10px;border:1px solid var(--line);border-radius:8px;font-weight:600;font-size:14px">${esc(t.upload(k))}<input type="file" accept="application/pdf,image/jpeg,image/png" data-mp-up="${esc(p.id)}" data-kind="${k}" hidden></label>`)
      .join(' ');
    const rows = p.forms.map((f) => {
      const status = f.retrieved ? `<span class="mp-tag ok">${esc(t.retrieved)} ${esc(fmtMs(f.retrieved))}${f.retrievedBy ? ' · ' + esc(f.retrievedBy) : ''}</span>` : me().staff ? `<span class="mp-tag pending">${esc(t.notRetrieved)}</span>` : '';
      return `<div class="mp-form"><span class="n"><b>${esc(t.formKinds[f.kind] || f.kind)}</b> · ${esc(t.received)} ${esc(fmtMs(f.uploaded))}${f.uploadedBy ? ` ${esc(t.by)} ${esc(f.uploadedBy)}` : ''}${f.fileName ? `<br><span class="mp-mut">${esc(f.fileName)} · ${esc(kb(f.sizeBytes))}</span>` : ''}</span>${status}${
        f.canOpen ? `<a class="btn" style="padding:4px 10px;min-height:32px" href="/api/mission-papers/forms/${encodeURIComponent(f.id)}" data-mp="open">${esc(t.open)}</a>` : ''
      }${f.canDelete ? `<button data-mp="delForm" data-id="${esc(f.id)}">${esc(confirmAt === f.id ? t.sure : t.del)}</button>` : ''}</div>`;
    });
    return `<div style="margin-top:10px"><b>${esc(t.forms)}</b>${rows.length ? rows.join('') : `<div class="mp-mut">${esc(t.noForms)}</div>`}${
      up ? `<div class="mp-acts">${up}</div><div class="mp-mut">${esc(t.uploadHelp)}${(p.canUpload || []).includes('invoice') ? ' ' + esc(t.invoiceHelp) : ''}</div>` : ''
    }</div>`;
  }

  function personCard(p, open) {
    const t = tx();
    const d = doneCount(p);
    const pct = Math.round((d / STEPS.length) * 100);
    const head = `<div class="mp-head"><h3>${esc(p.name)}</h3>${p.mentorName ? `<span class="mp-mut">${esc(t.mentor)}: ${esc(p.mentorName)}</span>` : ''}<span class="sp"></span><span class="mp-mut">${esc(t.progress(d, STEPS.length))}</span>${
      p.forms.some((f) => !f.retrieved) && me().staff ? `<span class="mp-tag pending">${esc(t.notRetrieved)}</span>` : ''
    }${me().role === 'pm' ? '' : `<button data-mp="toggle" data-id="${esc(p.id)}" aria-expanded="${open}">${open ? '▲' : '▼'}</button>`}</div><div class="mp-bar"><i style="width:${pct}%"></i></div>`;
    if (!open) return `<div class="mp-card">${head}</div>`;
    return `<div class="mp-card">${head}${p.email ? `<div class="mp-mut">${esc(p.email)}</div>` : ''}
<div class="mp-pick">${pickBox(p, 'doctor')}${pickBox(p, 'dentist')}</div>
<div style="margin-top:10px"><div class="mp-head"><b>${esc(t.stepsTitle)}</b><span class="sp"></span>${p.canEdit ? `<button data-mp="steps" data-id="${esc(p.id)}">${esc(t.stepsEdit)}</button>` : ''}</div>${stepsList(p)}${
      p.updatedBy ? `<div class="mp-mut" style="margin-top:4px">${esc(t.updated)} ${esc(p.updatedBy)} · ${esc(fmtMs(p.updated))}</div>` : ''
    }</div>${formsList(p)}</div>`;
  }

  function pmHome() {
    const p = data.people[0];
    if (!p) return `<div class="mp-empty">${esc(tx().none)}</div>`;
    return personCard(p, true) + blanksSection(false);
  }

  function blanksSection(manage) {
    const t = tx();
    const rows = data.blanks.map(
      (f) => `<div class="mp-form"><span class="n"><b>${esc(t.formKinds[f.kind] || f.kind)}</b>${f.fileName ? ` · ${esc(f.fileName)}` : ''} <span class="mp-mut">${esc(fmtMs(f.uploaded))}</span></span>${
        f.canOpen ? `<a class="btn" style="padding:4px 10px;min-height:32px" href="/api/mission-papers/forms/${encodeURIComponent(f.id)}">${esc(t.open)}</a>` : ''
      }${f.canDelete ? `<button data-mp="delForm" data-id="${esc(f.id)}">${esc(confirmAt === f.id ? t.sure : t.del)}</button>` : ''}</div>`,
    );
    const add = manage
      ? `<div class="mp-acts">${['physical', 'dental']
          .map((k) => `<label class="btn" style="cursor:pointer;min-height:32px;padding:4px 10px">${esc(t.addBlank(k))}<input type="file" accept="application/pdf,image/jpeg,image/png" data-mp-blank="${k}" hidden></label>`)
          .join(' ')}</div><p class="mp-mut">${esc(t.uploadHelp)}</p>`
      : '';
    return `<div class="mp-card"><h3>${esc(t.sections.blanks)}</h3><div class="mp-mut">${esc(t.blankHelp)}</div>${rows.length ? rows.join('') : `<div class="mp-mut" style="margin-top:6px">${esc(t.noBlanks)}</div>`}${add}</div>`;
  }

  function providerCard(p) {
    const t = tx();
    const staff = me().staff;
    const tag = p.status ? `<span class="mp-tag ${p.status === 'pending' ? 'pending' : p.status === 'declined' ? 'declined' : 'ok'}">${esc(t.statuses[p.status])}</span>` : '';
    const reviews = p.reviews.slice(0, 5).map(
      (r) => `<div class="mp-review${r.hidden ? ' hid' : ''}"><span class="mp-stars">${stars(r.rating)}</span> <span class="mp-mut">${esc(fmtMs(r.created))}${r.author ? ' · ' + esc(r.author) : ''}${r.hidden ? ' · ' + esc(t.hidden) : ''}</span>${
        r.comment ? `<br>${esc(r.comment)}` : ''
      }${me().approves ? ` <button data-mp="hideReview" data-id="${esc(r.id)}" data-v="${r.hidden ? 'false' : 'true'}" style="min-height:26px;padding:1px 8px;font-size:12px">${esc(r.hidden ? t.show : t.hide)}</button>` : ''}</div>`,
    );
    return `<div class="mp-card"><div class="mp-head"><h3>${esc(p.name)}${p.credentials ? `, ${esc(p.credentials)}` : ''}</h3><span class="mp-tag">${esc(t.kinds[p.kind])}</span>${tag}<span class="sp"></span>${
      p.rating ? `<span class="mp-stars">${stars(p.rating)}</span> <span class="mp-mut">${esc(t.reviews(p.reviewCount))}</span>` : `<span class="mp-mut">${esc(t.noReviews)}</span>`
    }</div>
${p.languages ? `<div class="mp-mut">${esc(t.speaks)}: ${esc(p.languages)}</div>` : ''}
${p.about ? `<div style="white-space:pre-wrap;margin-top:4px">${esc(p.about)}</div>` : ''}
${p.practices.map((x) => `<div style="margin-top:6px">📍 ${x.name ? `<b>${esc(x.name)}</b> · ` : ''}${esc(address(x))}${x.phone ? ` · ${esc(x.phone)}` : ''}</div>`).join('')}
${p.email && staff ? `<div class="mp-mut" style="margin-top:6px">${esc(p.email)}${p.phone ? ' · ' + esc(p.phone) : ''}${p.licenseNumber ? ` · ${esc(t.license)}: ${esc(p.licenseNumber)}${p.licenseState ? ' (' + esc(p.licenseState) + ')' : ''}` : ''}</div>` : ''}
${staff && p.created ? `<div class="mp-mut">${esc(t.signedUp)} ${esc(fmtMs(p.created))} ${esc(p.source === 'public' ? t.viaPublic : t.viaStaff)}${p.decidedBy ? ` · ${esc(t.decidedBy)}: ${esc(p.decidedBy)} ${esc(fmtMs(p.decided))}` : ''}${p.decisionNote ? ` · ${esc(p.decisionNote)}` : ''}</div>` : ''}
${reviews.join('')}
<div class="mp-acts">${p.canEdit ? `<button data-mp="editProvider" data-id="${esc(p.id)}">${esc(t.edit)}</button>` : ''}${
      me().approves && p.status !== 'approved' ? `<button class="pri" data-mp="decide" data-id="${esc(p.id)}" data-v="approve">${esc(t.approve)}</button>` : ''
    }${me().approves && p.status !== 'declined' ? `<button data-mp="decide" data-id="${esc(p.id)}" data-v="decline">${esc(t.decline)}</button>` : ''}${
      me().approves && p.status === 'approved' ? `<button data-mp="invite" data-id="${esc(p.id)}">${esc(t.invite)}</button>` : ''
    }${me().approves ? `<button class="danger" data-mp="removeProvider" data-id="${esc(p.id)}">${esc(confirmAt === p.id ? t.sure : t.remove)}</button>` : ''}</div></div>`;
  }

  function providersList() {
    const t = tx();
    const order = { pending: 0, approved: 1, declined: 2 };
    const list = [...data.providers].sort((a, b) => (order[a.status] ?? 1) - (order[b.status] ?? 1) || a.name.localeCompare(b.name));
    const link = `${location.origin}/proveedor`;
    return `${me().staff ? `<div class="mp-acts" style="margin:0 0 12px"><button class="pri" data-mp="newProvider">${esc(t.addProvider)}</button><button data-mp="copyLink" data-v="${esc(link)}">🔗 ${esc(t.signupLink)}</button></div>` : ''}${
      list.length ? list.map(providerCard).join('') : `<div class="mp-empty">${esc(t.pickNone)}</div>`
    }`;
  }

  function providerHome() {
    const t = tx();
    const mine = data.providers[0];
    return `${blanksSection(false)}<h3 style="margin:18px 0 8px">${esc(t.patients)}</h3>${
      data.people.length ? data.people.map((p) => `<div class="mp-card"><div class="mp-head"><h3>${esc(p.name)}</h3>${p.email ? `<span class="mp-mut">${esc(p.email)}</span>` : ''}</div>${formsList(p)}</div>`).join('') : `<div class="mp-empty">${esc(t.noPatients)}</div>`
    }${mine ? `<h3 style="margin:18px 0 8px">${esc(t.myProfile)}</h3>${providerCard(mine)}` : ''}`;
  }

  // ------------------------------------------------------------------------------------------------- dialogs

  function overlay() {
    let ov = $('mp-ov');
    if (!ov) {
      ov = document.createElement('div');
      ov.id = 'mp-ov';
      ov.className = 'mp-ov';
      ov.innerHTML = '<div class="mp-dlg" id="mp-dlg" role="dialog" aria-modal="true"></div>';
      document.body.appendChild(ov);
      ov.addEventListener('click', onDialogClick);
      ov.addEventListener('keydown', (e) => {
        if (e.key === 'Escape') closeDialog();
      });
    }
    return ov;
  }

  function closeDialog() {
    dialog = null;
    const ov = $('mp-ov');
    if (ov) ov.classList.remove('show');
  }

  function drawDialog() {
    const t = tx();
    const d = dialog;
    if (!d) return closeDialog();
    let html = '';
    if (d.type === 'pick') {
      const p = data.people.find((x) => x.id === d.personId);
      const list = data.providers.filter((x) => x.kind === d.kind && (!x.status || x.status === 'approved'));
      const cur = d.kind === 'doctor' ? p.doctorId : p.dentistId;
      const curX = d.kind === 'doctor' ? p.doctorPracticeId : p.dentistPracticeId;
      html = `<h3>${esc(t.pickTitle(d.kind))}</h3>${
        list.length
          ? list
              .map(
                (x) => `<div class="opt"><div class="mp-head"><b>${esc(x.name)}${x.credentials ? ', ' + esc(x.credentials) : ''}</b><span class="sp"></span>${
                  x.rating ? `<span class="mp-stars">${stars(x.rating)}</span> <span class="mp-mut">${esc(t.reviews(x.reviewCount))}</span>` : `<span class="mp-mut">${esc(t.noReviews)}</span>`
                }</div>${x.languages ? `<div class="mp-mut">${esc(t.speaks)}: ${esc(x.languages)}</div>` : ''}${x.about ? `<div class="mp-mut" style="white-space:pre-wrap">${esc(x.about)}</div>` : ''}
${x.reviews.slice(0, 3).map((r) => `<div class="mp-review"><span class="mp-stars">${stars(r.rating)}</span>${r.comment ? ' ' + esc(r.comment) : ''}</div>`).join('')}
${x.practices
  .map(
    (pr) => `<div class="mp-form"><span class="n">📍 ${pr.name ? `<b>${esc(pr.name)}</b> · ` : ''}${esc(address(pr))}${pr.phone || x.phone ? ` · ${esc(pr.phone || x.phone)}` : ''}</span><button class="${cur === x.id && curX === pr.id ? 'pri' : ''}" data-mpd="choose" data-id="${esc(x.id)}" data-x="${esc(pr.id)}">${esc(cur === x.id && curX === pr.id ? '✓' : t.choose)}</button></div>`,
  )
  .join('')}</div>`,
              )
              .join('')
          : `<p class="mp-mut">${esc(t.pickNone)}</p>`
      }<div class="dacts">${cur ? `<button data-mpd="choose" data-id="" data-x="">${esc(t.chooseNone)}</button>` : ''}<span class="sp"></span><button data-mpd="close">${esc(t.cancel)}</button></div>`;
    } else if (d.type === 'steps') {
      const p = data.people.find((x) => x.id === d.personId);
      html = `<h3>${esc(t.stepsTitle)} · ${esc(p.name)}</h3>${STEPS.map((s) => {
        const st = p.steps[s] || {};
        return `<div class="stepline"><label style="display:flex;gap:8px;align-items:center;font-weight:600"><input type="checkbox" data-step-ck="${s}" ${st.on ? 'checked' : ''} style="width:auto"> ${esc(t.steps[s])}</label><input type="date" id="mp-on-${s}" value="${esc(st.on || '')}" max="${today()}" aria-label="${esc(t.date)}"><input class="nt" id="mp-nt-${s}" maxlength="300" placeholder="${esc(t.note)}" value="${esc(st.note || '')}"></div>`;
      }).join('')}<div class="dacts"><span class="sp"></span><button data-mpd="close">${esc(t.cancel)}</button><button class="pri" data-mpd="saveSteps">${esc(t.save)}</button></div>`;
    } else if (d.type === 'review') {
      const x = provider(d.providerId);
      const mine = x.reviews.find((r) => r.mine) || {};
      if (d.rating == null) d.rating = mine.rating || 0;
      html = `<h3>${esc(t.reviewTitle)}</h3><div style="margin:-6px 0 10px"><b>${esc(x.name)}</b></div><p class="mp-mut">${esc(t.reviewHelp)}</p>
<label class="f">${esc(t.stars)}</label><div class="starsel">${[1, 2, 3, 4, 5].map((n) => `<button data-mpd="star" data-v="${n}" class="${n <= d.rating ? 'on' : ''}" aria-label="${n}">★</button>`).join('')}</div>
<label class="f" style="margin-top:10px">${esc(t.comment)}<textarea id="mp-rv" rows="4" maxlength="1000">${esc(d.comment != null ? d.comment : mine.comment || '')}</textarea></label>
<div class="dacts">${mine.id ? `<button class="danger" data-mpd="delReview">${esc(t.reviewDel)}</button>` : ''}<span class="sp"></span><button data-mpd="close">${esc(t.cancel)}</button><button class="pri" data-mpd="saveReview" ${d.rating ? '' : 'disabled'}>${esc(t.save)}</button></div>`;
    } else if (d.type === 'provider') {
      const v = d.doc;
      const staff = me().staff;
      const fld = (k, label, attrs = '') => `<label class="f">${esc(label)}<input id="mp-p-${k}" value="${esc(v[k] || '')}" ${attrs}></label>`;
      html = `<h3>${esc(t.providerTitle)}</h3>
${staff ? `<label class="f">${esc(t.kind)}<select id="mp-p-kind">${['doctor', 'dentist'].map((k) => `<option value="${k}"${v.kind === k ? ' selected' : ''}>${esc(t.kinds[k])}</option>`).join('')}</select></label>` : ''}
<div class="f2">${fld('name', t.name, 'maxlength="200"')}${fld('credentials', t.credentials, 'maxlength="50"')}</div>
<div class="f2">${fld('licenseNumber', t.license, 'maxlength="50"')}${fld('licenseState', t.licenseState, 'maxlength="30"')}</div>
<div class="f2">${staff ? fld('email', t.email, 'type="email" maxlength="254"') : ''}${fld('phone', t.phone, 'type="tel" maxlength="40"')}</div>
${fld('languages', t.languages, 'maxlength="100" placeholder="Español, English"')}
<label class="f">${esc(t.about)}<textarea id="mp-p-about" rows="2" maxlength="1000">${esc(v.about || '')}</textarea></label>
${v.practices
  .map(
    (x, i) => `<fieldset><legend>${esc(t.practice)} ${i + 1}</legend>
<label class="f">${esc(t.practiceName)}<input id="mp-x-${i}-name" maxlength="200" value="${esc(x.name || '')}"></label>
<label class="f">${esc(t.street)}<input id="mp-x-${i}-street" maxlength="200" value="${esc(x.street || '')}"></label>
<div class="f2"><label class="f">${esc(t.city)}<input id="mp-x-${i}-city" maxlength="100" value="${esc(x.city || '')}"></label><label class="f">${esc(t.state)}<input id="mp-x-${i}-state" maxlength="30" value="${esc(x.state || '')}"></label><label class="f">${esc(t.zip)}<input id="mp-x-${i}-zip" maxlength="20" value="${esc(x.zip || '')}"></label></div>
<label class="f">${esc(t.phone)}<input id="mp-x-${i}-phone" type="tel" maxlength="40" value="${esc(x.phone || '')}"></label>
${v.practices.length > 1 ? `<button data-mpd="dropPractice" data-v="${i}" style="margin-bottom:8px">${esc(t.removePractice)}</button>` : ''}</fieldset>`,
  )
  .join('')}
${v.practices.length < 6 ? `<button data-mpd="addPractice">${esc(t.addPractice)}</button>` : ''}
<div class="dacts"><span class="sp"></span><button data-mpd="close">${esc(t.cancel)}</button><button class="pri" data-mpd="saveProvider">${esc(t.save)}</button></div>`;
    } else if (d.type === 'decide') {
      const x = provider(d.providerId);
      html = `<h3>${esc(d.approve ? t.approve : t.decline)}</h3><div style="margin:-6px 0 10px"><b>${esc(x.name)}</b></div>
<label class="f">${esc(t.decisionNote)}<textarea id="mp-dn" rows="3" maxlength="500">${esc(x.decisionNote || '')}</textarea></label>
<div class="dacts"><span class="sp"></span><button data-mpd="close">${esc(t.cancel)}</button><button class="pri" data-mpd="saveDecision">${esc(d.approve ? t.approve : t.decline)}</button></div>`;
    }
    const ov = overlay();
    $('mp-dlg').innerHTML = html;
    ov.classList.add('show');
  }

  // Keep what was typed in the provider dialog before it redraws (adding or removing a practice).
  function readProviderForm() {
    const v = dialog.doc;
    const val = (id) => ($(id) ? $(id).value.trim() : undefined);
    for (const k of ['kind', 'name', 'credentials', 'licenseNumber', 'licenseState', 'email', 'phone', 'languages', 'about']) {
      const x = val('mp-p-' + k);
      if (x !== undefined) v[k] = x;
    }
    v.practices = v.practices.map((x, i) => {
      const r = { ...x };
      for (const k of ['name', 'street', 'city', 'state', 'zip', 'phone']) {
        const y = val(`mp-x-${i}-${k}`);
        if (y !== undefined) r[k] = y;
      }
      return r;
    });
  }

  async function savePaper(personId, body, msg) {
    try {
      const saved = await call('PUT', '/api/mission-papers/people/' + encodeURIComponent(personId), body);
      const i = data.people.findIndex((p) => p.id === personId);
      if (i >= 0 && saved) data.people[i] = saved;
      closeDialog();
      ctx.toast(msg || tx().saved);
      draw();
    } catch (e) {
      fail(e);
    }
  }

  async function onDialogClick(ev) {
    if (ev.target.id === 'mp-ov') return closeDialog();
    const ck = ev.target.closest('[data-step-ck]');
    if (ck) {
      const on = $('mp-on-' + ck.dataset.stepCk);
      if (ck.checked && !on.value) on.value = today();
      if (!ck.checked) on.value = '';
      return;
    }
    const b = ev.target.closest('[data-mpd]');
    if (!b) return;
    const t = tx();
    const d = dialog;
    const a = b.dataset.mpd;
    if (a === 'close') return closeDialog();
    if (a === 'choose') {
      const body = d.kind === 'doctor' ? { doctorId: b.dataset.id, doctorPracticeId: b.dataset.x } : { dentistId: b.dataset.id, dentistPracticeId: b.dataset.x };
      return savePaper(d.personId, body);
    }
    if (a === 'saveSteps') {
      const steps = {};
      for (const s of STEPS) steps[s] = { on: $('mp-on-' + s).value || null, note: $('mp-nt-' + s).value.trim() || null };
      return savePaper(d.personId, { steps });
    }
    if (a === 'star') {
      d.comment = $('mp-rv').value;
      d.rating = Number(b.dataset.v);
      return drawDialog();
    }
    if (a === 'saveReview') {
      try {
        await call('PUT', `/api/mission-papers/providers/${encodeURIComponent(d.providerId)}/review`, { rating: d.rating, comment: $('mp-rv').value.trim() || null });
        closeDialog();
        ctx.toast(t.saved);
        return load();
      } catch (e) {
        return fail(e);
      }
    }
    if (a === 'delReview') {
      try {
        await call('DELETE', `/api/mission-papers/providers/${encodeURIComponent(d.providerId)}/review`);
        closeDialog();
        return load();
      } catch (e) {
        return fail(e);
      }
    }
    if (a === 'addPractice' || a === 'dropPractice') {
      readProviderForm();
      if (a === 'addPractice') d.doc.practices.push({ id: '' });
      else d.doc.practices.splice(Number(b.dataset.v), 1);
      return drawDialog();
    }
    if (a === 'saveProvider') {
      readProviderForm();
      try {
        await call('PUT', '/api/mission-papers/providers/' + encodeURIComponent(d.doc.id), d.doc);
        closeDialog();
        ctx.toast(t.saved);
        return load();
      } catch (e) {
        return fail(e);
      }
    }
    if (a === 'saveDecision') {
      try {
        const r = await call('POST', `/api/mission-papers/providers/${encodeURIComponent(d.providerId)}/decision`, { approve: d.approve, note: $('mp-dn').value.trim() || null });
        closeDialog();
        ctx.toast(t.invites[r] || t.saved);
        return load();
      } catch (e) {
        return fail(e);
      }
    }
  }

  // --------------------------------------------------------------------------------------------- page clicks

  function askTwice(id) {
    if (confirmAt === id) {
      confirmAt = null;
      return true;
    }
    confirmAt = id;
    draw();
    setTimeout(() => {
      if (confirmAt === id) {
        confirmAt = null;
        draw();
      }
    }, 4000);
    return false;
  }

  async function onClick(ev) {
    const b = ev.target.closest('[data-mp]');
    if (!b || !el.contains(b)) return;
    const t = tx();
    const a = b.dataset.mp;
    if (a === 'open') {
      // The first download by a clerk marks it collected: show it after the file starts.
      setTimeout(load, 1500);
      return;
    }
    if (a === 'retry') return load();
    if (a === 'section') {
      section = b.dataset.v;
      return draw();
    }
    if (a === 'toggle') {
      if (openCards.has(b.dataset.id)) openCards.delete(b.dataset.id);
      else openCards.add(b.dataset.id);
      return draw();
    }
    if (a === 'pick') {
      dialog = { type: 'pick', personId: b.dataset.id, kind: b.dataset.kind };
      return drawDialog();
    }
    if (a === 'steps') {
      dialog = { type: 'steps', personId: b.dataset.id };
      return drawDialog();
    }
    if (a === 'review') {
      dialog = { type: 'review', providerId: b.dataset.id };
      return drawDialog();
    }
    if (a === 'newProvider') {
      dialog = { type: 'provider', doc: { id: uid('YSMD'), kind: 'doctor', practices: [{ id: '' }] } };
      return drawDialog();
    }
    if (a === 'editProvider') {
      const p = provider(b.dataset.id);
      dialog = { type: 'provider', doc: JSON.parse(JSON.stringify({ ...p, practices: p.practices.length ? p.practices : [{ id: '' }] })) };
      return drawDialog();
    }
    if (a === 'decide') {
      dialog = { type: 'decide', providerId: b.dataset.id, approve: b.dataset.v === 'approve' };
      return drawDialog();
    }
    if (a === 'copyLink') {
      try {
        await navigator.clipboard.writeText(b.dataset.v);
        ctx.toast(t.copied);
      } catch (_) {
        ctx.toast(b.dataset.v);
      }
      return;
    }
    try {
      if (a === 'invite') {
        const r = await call('POST', `/api/mission-papers/providers/${encodeURIComponent(b.dataset.id)}/invite`);
        ctx.toast(t.invites[r] || t.saved);
        return;
      }
      if (a === 'removeProvider') {
        if (!askTwice(b.dataset.id)) return;
        await call('DELETE', '/api/mission-papers/providers/' + encodeURIComponent(b.dataset.id));
        return load();
      }
      if (a === 'delForm') {
        if (!askTwice(b.dataset.id)) return;
        await call('DELETE', '/api/mission-papers/forms/' + encodeURIComponent(b.dataset.id));
        return load();
      }
      if (a === 'hideReview') {
        await call('POST', `/api/mission-papers/reviews/${encodeURIComponent(b.dataset.id)}/hide?hidden=${b.dataset.v}`);
        return load();
      }
    } catch (e) {
      fail(e);
    }
  }

  async function onChange(ev) {
    const input = ev.target;
    if (!(input.dataset && (input.dataset.mpUp || input.dataset.mpBlank)) || !input.files || !input.files[0] || !el.contains(input)) return;
    const t = tx();
    const file = input.files[0];
    input.value = '';
    if (file.size > 10 * 1024 * 1024 || !['application/pdf', 'image/jpeg', 'image/png'].includes(file.type)) return ctx.toast(t.uploadErr);
    const kind = input.dataset.kind || input.dataset.mpBlank;
    const url = input.dataset.mpUp
      ? `/api/mission-papers/people/${encodeURIComponent(input.dataset.mpUp)}/forms?kind=${kind}&name=${encodeURIComponent(file.name)}`
      : `/api/mission-papers/blank-forms?kind=${kind}&name=${encodeURIComponent(file.name)}`;
    ctx.toast(t.uploading);
    try {
      await call('POST', url, file, file.type);
      ctx.toast(t.uploaded);
      load();
    } catch (e) {
      if (e && e.message === 'signin') return;
      ctx.toast((e && e.message) || t.uploadErr);
    }
  }

  function attach(target, c) {
    css();
    const first = el !== target || data === null;
    if (el !== target) {
      el = target;
      el.addEventListener('click', onClick);
      el.addEventListener('change', onChange);
    }
    ctx = { ...ctx, ...c };
    draw();
    if (first || Date.now() - loadedAt > 30000) load();
  }

  // The PMM app.
  window.ysaMissionPapers = {
    mount: (target, c) => attach(target, c),
    reload: () => load(),
  };

  // The bishopric tool (index.html): the Papeles tab.
  window.ysaViews = window.ysaViews || {};
  window.ysaViews.papers = {
    label: (lang) => (L[lang] || L.es).tab,
    render(target, c) {
      attach(target, { lang: (c && c.lang) || 'es', toast: (c && c.toast) || (() => {}), heading: true });
    },
  };
})();
