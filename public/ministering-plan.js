// The individual ministering plan (Plan de Ministración Individual) of a potential missionary, from the Utah Area
// missionary brigades' paper form. Both the Mentoría tab (mentorship.js) and the PMM app (pmm.js) open it with
// window.ysaMinisteringPlan.open({ personId, name, lang, toast, onSaved }).
//
// The API (GET/PUT /api/mentorship/plans/{personId}) decides who sees and changes it: the PM's mentor, their manager and
// the bishopric keep it; the ward mission leader reads it without the private items (emotional health, illnesses); the
// PM never sees it. Worthiness is not kept here: the form leaves it to bishops and stake presidents.
(function () {
  const AREAS = [
    ['spiritual', ['testimony', 'scriptures', 'recommend', 'blessing']],
    ['financial', ['work', 'sacrifice']],
    ['emotional', ['emotional', 'anxiety']],
    ['social', ['social', 'media', 'studies', 'friends']],
    ['physical', ['illness', 'habits']],
  ];
  const PRIVATE = ['emotional', 'anxiety', 'illness'];
  const STEPS = ['visitedOn', 'interviewedOn', 'ministersOn', 'brigadeOn', 'prepClassOn'];
  const TEXTS = [
    ['biggestChallenge', 2000],
    ['otherChallenges', 2000],
    ['ministeringPlan', 4000],
    ['familyGoals', 2000],
  ];

  const L = {
    es: {
      title: 'Plan de Ministración Individual',
      purpose:
        'Propósito: ayudar a cada joven a desarrollar un testimonio más profundo y una relación más cercana con su Salvador, Jesucristo, que transforme su vida, fortalezca su bienestar y bendiga a las personas a quienes servirá.',
      ward: 'Barrio',
      stake: 'Estaca',
      stepsTitle: 'Ministrar, nutrir e invitar',
      stepsHelp: 'Marca cada paso cuando se haga; la fecha queda guardada.',
      steps: {
        visitedOn: 'Visitarlo en su hogar o en la Iglesia e invitarlo a servir una misión',
        interviewedOn: 'Entrevistar a los padres y/o al joven',
        ministersOn: 'Hermanos ministrantes asignados que velen por el joven y ayuden a los padres',
        brigadeOn: 'Invitado a la brigada misional (recogerlo y llevarlo)',
        prepClassOn: 'Inscrito en el curso de preparación misional y del templo',
      },
      progressTitle: 'Ayudar al joven a progresar',
      progressHelp: 'Haz seguimiento de su progreso en estas áreas.',
      areas: { spiritual: 'Espiritual', financial: 'Financiero', emotional: 'Emocional', social: 'Social', physical: 'Físico' },
      items: {
        testimony: 'Fortalecer el testimonio y la conversión',
        scriptures: 'Lectura de las escrituras',
        recommend: 'Recomendación para el templo vigente',
        blessing: 'Bendición patriarcal',
        work: 'Trabajo actual y plan para ahorros personales',
        sacrifice: 'Cuota de sacrificio del futuro misionero',
        emotional: 'Salud emocional actual (¿requerirá de un profesional?)',
        anxiety: 'Ansiedad o depresión',
        social: 'Habilidades sociales',
        media: 'Apego a las redes sociales',
        studies: 'Estudios y planes académicos',
        friends: 'Amistades',
        illness: 'Enfermedades en tratamiento',
        habits: 'Hábitos y ejercicios',
      },
      worthiness: 'Establecer la dignidad: sólo obispos y presidentes de estaca. No se registra aquí.',
      statuses: { '': '—', good: 'Bien', working: 'En progreso', help: 'Necesita ayuda' },
      note: 'Nota',
      privateTag: 'Privado',
      privateHelp: 'Solo su mentor, su manager y el obispado ven los temas privados.',
      privateHidden: 'Los temas emocionales y de salud solo los ven su mentor, su manager y el obispado.',
      planTitle: 'Plan individual',
      texts: {
        biggestChallenge: 'El mayor desafío individual que impide que este joven sirva en una misión',
        otherChallenges: 'Otros desafíos individuales y familiares que le impiden servir una misión',
        ministeringPlan: 'Plan de ministración individual para este joven y su familia',
        familyGoals: 'Metas individuales para este joven y su familia',
      },
      goalsHelp: 'Las metas semanales que le llegan por WhatsApp se ponen en Metas.',
      readOnly: 'Solo lectura: su mentor, su manager o el obispado lo actualizan.',
      updated: (who, when) => `Actualizado por ${who} el ${when}`,
      notYet: 'Todavía no se ha llenado.',
      save: 'Guardar',
      cancel: 'Cancelar',
      close: 'Cerrar',
      print: 'Imprimir',
      saved: 'Plan guardado.',
      err: 'No se pudo guardar el plan.',
      loadErr: 'No se pudo cargar el plan.',
    },
    en: {
      title: 'Individual Ministering Plan',
      purpose:
        'Purpose: help each young person develop a deeper testimony and a closer relationship with their Savior, Jesus Christ, that transforms their life, strengthens their well-being and blesses the people they will serve.',
      ward: 'Ward',
      stake: 'Stake',
      stepsTitle: 'Minister, nurture and invite',
      stepsHelp: 'Check each step when it is done; the date is kept.',
      steps: {
        visitedOn: 'Visit them at home or at church and invite them to serve a mission',
        interviewedOn: 'Interview the parents and/or the young person',
        ministersOn: 'Ministering brothers assigned to watch over them and help the parents',
        brigadeOn: 'Invited to the missionary brigade (pick them up and bring them)',
        prepClassOn: 'Enrolled in mission prep and temple prep',
      },
      progressTitle: 'Help them progress',
      progressHelp: 'Follow up on their progress in these areas.',
      areas: { spiritual: 'Spiritual', financial: 'Financial', emotional: 'Emotional', social: 'Social', physical: 'Physical' },
      items: {
        testimony: 'Strengthen testimony and conversion',
        scriptures: 'Scripture reading',
        recommend: 'Current temple recommend',
        blessing: 'Patriarchal blessing',
        work: 'Current job and personal savings plan',
        sacrifice: 'Missionary sacrifice amount',
        emotional: 'Current emotional health (will they need a professional?)',
        anxiety: 'Anxiety or depression',
        social: 'Social skills',
        media: 'Attachment to social media',
        studies: 'Studies and school plans',
        friends: 'Friendships',
        illness: 'Illnesses being treated',
        habits: 'Habits and exercise',
      },
      worthiness: 'Establishing worthiness: bishops and stake presidents only. Not recorded here.',
      statuses: { '': '—', good: 'Good', working: 'In progress', help: 'Needs help' },
      note: 'Note',
      privateTag: 'Private',
      privateHelp: 'Only their mentor, their manager and the bishopric see the private items.',
      privateHidden: 'Emotional and health items are seen only by their mentor, their manager and the bishopric.',
      planTitle: 'Individual plan',
      texts: {
        biggestChallenge: 'The biggest personal challenge keeping this young person from serving a mission',
        otherChallenges: 'Other personal and family challenges keeping them from serving',
        ministeringPlan: 'Ministering plan for this young person and their family',
        familyGoals: 'Individual goals for this young person and their family',
      },
      goalsHelp: 'The weekly goals they get on WhatsApp are set under Goals.',
      readOnly: 'Read only: their mentor, their manager or the bishopric update it.',
      updated: (who, when) => `Updated by ${who} on ${when}`,
      notYet: 'Not filled in yet.',
      save: 'Save',
      cancel: 'Cancel',
      close: 'Close',
      print: 'Print',
      saved: 'Plan saved.',
      err: 'Could not save the plan.',
      loadErr: 'Could not load the plan.',
    },
  };

  let state = null; // { opts, plan, busy }
  const tx = () => L[(state && state.opts.lang) === 'en' ? 'en' : 'es'];
  const esc = (s) =>
    String(s == null ? '' : s).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
  const today = () => {
    const d = new Date();
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  };
  const url = (id) => '/api/mentorship/plans/' + encodeURIComponent(id);

  async function call(method, id, body) {
    const headers = { Accept: 'application/json', 'X-Requested-With': 'ysa14' };
    if (body) headers['Content-Type'] = 'application/json';
    const r = await fetch(url(id), { method, headers, body: body ? JSON.stringify(body) : undefined, credentials: 'same-origin' });
    let env = null;
    try {
      env = await r.json();
    } catch (_) {}
    if (!r.ok) {
      const v = env && env.validationErrors;
      let msg = null;
      if (Array.isArray(v) && v.length) msg = v[0].message;
      else if (v && typeof v === 'object') msg = (Object.values(v)[0] || [])[0];
      throw { status: r.status, message: msg || null };
    }
    return env ? env.payload : null;
  }

  function css() {
    if (document.getElementById('mp-css')) return;
    const s = document.createElement('style');
    s.id = 'mp-css';
    s.textContent = `
#mp-ov{z-index:40}
#mp-ov .dlg{width:min(780px,100%)}
.mp-sub{color:var(--mut);font-size:13px;margin:-6px 0 12px}
.mp-sec{border-top:1px solid var(--line);padding-top:12px;margin-top:14px}
.mp-sec h4{margin:0 0 2px;font-size:16px;color:var(--blue2)}
.mp-help{font-size:12px;color:var(--mut);font-weight:400;margin:2px 0 8px}
.mp-step{display:flex;gap:10px;align-items:center;padding:6px 0;border-bottom:1px dashed var(--line)}
.mp-step input[type=checkbox]{width:auto;flex:none;transform:scale(1.2)}
.mp-step span{flex:1;min-width:0}
.mp-step input[type=date]{width:auto;flex:none;max-width:160px}
.mp-area{margin:10px 0 4px;font-weight:800}
.mp-item{display:grid;grid-template-columns:minmax(0,1.3fr) 150px minmax(0,1.5fr);gap:6px 8px;align-items:center;padding:5px 0;border-bottom:1px dashed var(--line)}
.mp-item .lbl{font-size:14px}
.mp-item select,.mp-item input{margin:0}
.mp-item select.good{border-color:var(--ok);color:var(--ok);font-weight:700}
.mp-item select.working{border-color:var(--gold);font-weight:700}
.mp-item select.help{border-color:#c0392b;color:#c0392b;font-weight:700}
.mp-tag{display:inline-block;font-size:10px;font-weight:800;text-transform:uppercase;border-radius:5px;padding:1px 5px;margin-left:4px;background:#fdecea;color:#a12d22;vertical-align:1px}
.mp-dim{color:var(--mut);font-size:13px;font-style:italic;margin:6px 0}
.mp-foot{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin-top:16px}
.mp-foot .sp{flex:1}
@media (max-width:600px){.mp-item{grid-template-columns:1fr 1fr}.mp-item .lbl{grid-column:1/-1}}
@media print{body>*:not(#mp-ov){display:none!important}#mp-ov{position:static;display:block;background:none;padding:0}#mp-ov .dlg{box-shadow:none;width:100%}.mp-foot{display:none}}
`;
    document.head.appendChild(s);
  }

  function overlay() {
    let ov = document.getElementById('mp-ov');
    if (!ov) {
      ov = document.createElement('div');
      ov.id = 'mp-ov';
      ov.className = 'ov';
      ov.innerHTML = '<div class="dlg" id="mp-dlg" role="dialog" aria-modal="true"></div>';
      document.body.appendChild(ov);
      ov.addEventListener('click', onClick);
      ov.addEventListener('change', onChange);
      document.addEventListener('keydown', (e) => {
        if (e.key === 'Escape' && ov.classList.contains('show')) close();
      });
    }
    return ov;
  }

  function close() {
    state = null;
    const ov = document.getElementById('mp-ov');
    if (ov) ov.classList.remove('show');
  }

  function html() {
    const k = tx();
    const p = state.plan;
    const ro = !p.canEdit;
    const dis = ro ? ' disabled' : '';
    const steps = STEPS.map(
      (s) => `<label class="mp-step"><input type="checkbox" data-step="${s}"${p[s] ? ' checked' : ''}${dis}><span>${esc(k.steps[s])}</span>${
        p[s] ? `<input type="date" data-date="${s}" value="${esc(p[s])}" max="${today()}"${dis}>` : ''
      }</label>`,
    ).join('');
    const areas = AREAS.map(([area, items]) => {
      const shown = items.filter((i) => p.private || !PRIVATE.includes(i));
      const rows = shown
        .map((i) => {
          const it = (p.progress && p.progress[i]) || {};
          const st = it.status || '';
          return `<div class="mp-item"><div class="lbl">${esc(k.items[i])}${PRIVATE.includes(i) ? `<span class="mp-tag">${esc(k.privateTag)}</span>` : ''}</div>
<select data-status="${i}" class="${esc(st)}"${dis}>${Object.keys(k.statuses).map((v) => `<option value="${v}"${v === st ? ' selected' : ''}>${esc(k.statuses[v])}</option>`).join('')}</select>
<input data-note="${i}" maxlength="500" placeholder="${esc(k.note)}" value="${esc(it.note || '')}"${dis}></div>`;
        })
        .join('');
      const extra =
        area === 'spiritual'
          ? `<div class="mp-dim">${esc(k.worthiness)}</div>`
          : !p.private && shown.length < items.length
            ? `<div class="mp-dim">${esc(k.privateHidden)}</div>`
            : '';
      return `<div class="mp-area">${esc(k.areas[area])}</div>${extra}${rows}`;
    }).join('');
    const texts = TEXTS.map(
      ([f, max]) => `<label class="f">${esc(k.texts[f])}<textarea data-text="${f}" rows="3" maxlength="${max}"${dis}>${esc(p[f] || '')}</textarea>${
        f === 'familyGoals' ? `<div class="mp-help">${esc(k.goalsHelp)}</div>` : ''
      }</label>`,
    ).join('');
    const when = p.updated ? new Date(p.updated) : null;
    const stamp = when
      ? k.updated(p.updatedBy || '—', when.toLocaleDateString(tx() === L.en ? 'en' : 'es', { day: 'numeric', month: 'short', year: 'numeric' }))
      : k.notYet;
    return `<h3>${esc(k.title)}</h3><div class="mp-sub"><b>${esc(state.opts.name || '')}</b> · ${esc(stamp)}</div>
<div class="mp-help">${esc(k.purpose)}</div>
${ro ? `<div class="mp-dim">${esc(k.readOnly)}</div>` : ''}
<div class="f2"><label class="f">${esc(k.ward)}<input data-text="ward" maxlength="100" value="${esc(p.ward || '')}"${dis}></label>
<label class="f">${esc(k.stake)}<input data-text="stake" maxlength="100" value="${esc(p.stake || '')}"${dis}></label></div>
<div class="mp-sec"><h4>${esc(k.stepsTitle)}</h4><div class="mp-help">${esc(k.stepsHelp)}</div>${steps}</div>
<div class="mp-sec"><h4>${esc(k.progressTitle)}</h4><div class="mp-help">${esc(k.progressHelp)}${p.private && !ro ? ' ' + esc(k.privateHelp) : ''}</div>${areas}</div>
<div class="mp-sec"><h4>${esc(k.planTitle)}</h4>${texts}</div>
<div class="mp-foot"><button class="sm" data-mp="print">${esc(k.print)}</button><span class="sp"></span>${
      ro
        ? `<button data-mp="close">${esc(k.close)}</button>`
        : `<button data-mp="close">${esc(k.cancel)}</button><button class="pri" data-mp="save"${state.busy ? ' disabled' : ''}>${esc(k.save)}</button>`
    }</div>`;
  }

  function draw() {
    const ov = overlay();
    document.getElementById('mp-dlg').innerHTML = html();
    ov.classList.add('show');
  }

  // What the dialog shows now, into state.plan (so a redraw keeps what was typed).
  function read() {
    const dlg = document.getElementById('mp-dlg');
    if (!dlg || !state) return;
    const p = state.plan;
    dlg.querySelectorAll('[data-text]').forEach((x) => (p[x.dataset.text] = x.value.trim() || null));
    dlg.querySelectorAll('[data-date]').forEach((x) => (p[x.dataset.date] = x.value || today()));
    const prog = { ...(p.progress || {}) };
    dlg.querySelectorAll('[data-status]').forEach((x) => {
      const i = x.dataset.status;
      prog[i] = { ...(prog[i] || {}), status: x.value || null };
    });
    dlg.querySelectorAll('[data-note]').forEach((x) => {
      const i = x.dataset.note;
      prog[i] = { ...(prog[i] || {}), note: x.value.trim() || null };
    });
    p.progress = prog;
  }

  async function save() {
    const k = tx();
    read();
    const p = state.plan;
    const doc = { progress: {} };
    for (const f of ['ward', 'stake', ...STEPS, ...TEXTS.map((t) => t[0])]) doc[f] = p[f] || null;
    for (const [i, it] of Object.entries(p.progress || {})) if (it && (it.status || it.note)) doc.progress[i] = { status: it.status || '', note: it.note || '' };
    state.busy = true;
    draw();
    const opts = state.opts;
    try {
      await call('PUT', p.personId, doc);
      if (opts.toast) opts.toast(k.saved);
      close();
      if (opts.onSaved) opts.onSaved();
    } catch (e) {
      if (state) {
        state.busy = false;
        draw();
      }
      if (opts.toast) opts.toast((e && e.message) || k.err);
    }
  }

  function onClick(ev) {
    const ov = document.getElementById('mp-ov');
    if (ev.target === ov) return close();
    const b = ev.target.closest('[data-mp]');
    if (!b) return;
    if (b.dataset.mp === 'close') return close();
    if (b.dataset.mp === 'save') return save();
    if (b.dataset.mp === 'print') return window.print();
  }

  function onChange(ev) {
    const t = ev.target;
    if (t.dataset.step) {
      // Checking a step dates it today; unchecking clears it.
      read();
      state.plan[t.dataset.step] = t.checked ? today() : null;
      return draw();
    }
    if (t.dataset.status !== undefined) t.className = t.value;
  }

  window.ysaMinisteringPlan = {
    async open(opts) {
      css();
      state = { opts, plan: null, busy: false };
      try {
        const plan = await call('GET', opts.personId);
        if (!state || state.opts !== opts) return;
        state.plan = plan;
        draw();
      } catch (_) {
        if (opts.toast) opts.toast(tx().loadErr);
        state = null;
      }
    },
  };
})();
