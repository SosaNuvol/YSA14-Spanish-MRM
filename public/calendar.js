// The ward calendar (view "calendar"). index.html shows it through window.ysaViews: { label(lang), render(el, { lang, esc, toast }) }.
// Everyone signed in sees it. Leaders, clerks and the bishopric (SuperAdmin, Admin, Leader) propose and edit events
// and see every status; only the bishopric (SuperAdmin) approves or declines them. Members see approved events only:
// the API filters them (GET /api/calendar), so hiding them here is not what keeps them private.
// A recurring event (family home evening every Monday, the temple trip every third Saturday) is one row per date that
// shares a series: each date keeps its own activity and its own approval. Events may have a flyer (stored like member
// photos) to share by WhatsApp: on a phone the share sheet sends the flyer and the text to the groups the person picks;
// elsewhere wa.me opens with the text. WhatsApp has no way for a site to post into a group by itself.
(function () {
  const L = {
    es: {
      tab: 'Calendario',
      add: '+ Evento',
      today: 'Hoy',
      month: 'Mes',
      list: 'Lista',
      prev: 'Mes anterior',
      next: 'Mes siguiente',
      days: ['Dom', 'Lun', 'Mar', 'Mié', 'Jue', 'Vie', 'Sáb'],
      filters: { all: 'Todos', proposed: 'Pendientes', approved: 'Aprobados', declined: 'No aprobados' },
      statuses: { proposed: 'Pendiente de aprobación', approved: 'Aprobado', declined: 'No aprobado' },
      pending: (n) => (n === 1 ? 'Hay 1 evento esperando la aprobación del obispado.' : `Hay ${n} eventos esperando la aprobación del obispado.`),
      review: 'Revisar',
      none: 'No hay eventos.',
      noneUpcoming: 'No hay eventos próximos.',
      loadErr: 'No se pudo cargar el calendario.',
      more: (n) => `+${n} más`,
      allDay: 'Todo el día',
      dlgNew: 'Nuevo evento',
      dlgEdit: 'Editar evento',
      title: 'Título',
      date: 'Fecha',
      start: 'Hora de inicio',
      end: 'Hora de término',
      location: 'Lugar',
      organizer: 'Organiza',
      orgs: ['Obispado', 'Cuórum de élderes', 'Sociedad de Socorro', 'Escuela Dominical', 'Obra misional', 'Templo e historia familiar', 'Actividades', 'Noche de hogar', 'Instituto', 'Estaca'],
      desc: 'Actividad',
      descHelp: 'Qué se hará en esta fecha. Los enlaces (https://…) se pueden abrir.',
      flyer: 'Flyer',
      flyerAdd: 'Subir flyer',
      flyerChange: 'Cambiar flyer',
      flyerRemove: 'Quitar flyer',
      flyerUploading: 'Subiendo el flyer…',
      flyerErr: 'No se pudo subir el flyer (JPEG, PNG, WebP o GIF, hasta 5 MB).',
      flyerDownload: 'Descargar flyer',
      repeat: 'Se repite',
      repeats: { '': 'No se repite', weekly: 'Cada semana', biweekly: 'Cada 2 semanas', monthly: 'Cada mes' },
      monthlyOn: 'Qué semana del mes',
      until: 'Hasta',
      untilHelp: 'Hasta un año. Cada fecha queda como su propio evento: se puede cambiar su actividad y aprobar por separado.',
      ordinals: { 1: 'el primer', 2: 'el segundo', 3: 'el tercer', 4: 'el cuarto', 5: 'el último' },
      weekdays: ['domingo', 'lunes', 'martes', 'miércoles', 'jueves', 'viernes', 'sábado'],
      every: { weekly: 'Cada semana', biweekly: 'Cada 2 semanas', monthly: 'Cada mes' },
      applySeries: 'Aplicar también el título, el horario, el lugar, quién organiza y el flyer a las siguientes fechas de la serie (la actividad de cada fecha no cambia)',
      status: 'Estado',
      backToReview: 'Este evento ya tiene la decisión del obispado. Si cambias algo, vuelve a quedar pendiente de aprobación.',
      save: 'Guardar',
      cancel: 'Cancelar',
      close: 'Cerrar',
      edit: 'Editar',
      del: 'Eliminar',
      delOne: 'Eliminar esta fecha',
      delRest: 'Eliminar esta y las siguientes',
      sure: '¿Seguro? Toca otra vez',
      saved: 'Guardado',
      savedSeries: (n) => `Serie creada: ${n} fechas`,
      deleted: 'Eliminado',
      err: 'No se pudo guardar',
      needTitle: 'Escribe el título.',
      needDate: 'Elige la fecha.',
      needUntil: 'Elige hasta qué fecha se repite.',
      badEnd: 'La hora de término debe ser después de la de inicio.',
      decision: 'Decisión del obispado',
      note: 'Nota para quien lo propuso (opcional)',
      approve: 'Aprobar',
      decline: 'No aprobar',
      approveSeries: 'Aprobar todas las pendientes de la serie',
      declineSeries: 'No aprobar las pendientes de la serie',
      decidedSeries: (n) => (n === 1 ? '1 fecha actualizada' : `${n} fechas actualizadas`),
      proposedBy: 'Propuesto por',
      decidedBy: 'Decidido por',
      bishopNote: 'Nota del obispado',
      share: 'Compartir por WhatsApp',
      shareHelp: 'En el teléfono se abre WhatsApp con el flyer y los detalles; tú eliges los grupos.',
      shareHelpDesk: 'Se abre WhatsApp con los detalles; elige el grupo. Para enviar el flyer, descárgalo y adjúntalo.',
      seeCalendar: 'Ver el calendario del barrio',
    },
    en: {
      tab: 'Calendar',
      add: '+ Event',
      today: 'Today',
      month: 'Month',
      list: 'List',
      prev: 'Previous month',
      next: 'Next month',
      days: ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'],
      filters: { all: 'All', proposed: 'Pending', approved: 'Approved', declined: 'Declined' },
      statuses: { proposed: 'Waiting for approval', approved: 'Approved', declined: 'Declined' },
      pending: (n) => (n === 1 ? '1 event is waiting for the bishopric’s approval.' : `${n} events are waiting for the bishopric’s approval.`),
      review: 'Review',
      none: 'No events.',
      noneUpcoming: 'No upcoming events.',
      loadErr: 'The calendar could not be loaded.',
      more: (n) => `+${n} more`,
      allDay: 'All day',
      dlgNew: 'New event',
      dlgEdit: 'Edit event',
      title: 'Title',
      date: 'Date',
      start: 'Start time',
      end: 'End time',
      location: 'Place',
      organizer: 'Organized by',
      orgs: ['Bishopric', 'Elders quorum', 'Relief Society', 'Sunday School', 'Missionary work', 'Temple and family history', 'Activities', 'Family home evening', 'Institute', 'Stake'],
      desc: 'Activity',
      descHelp: 'What will happen on this date. Links (https://…) can be opened.',
      flyer: 'Flyer',
      flyerAdd: 'Upload flyer',
      flyerChange: 'Change flyer',
      flyerRemove: 'Remove flyer',
      flyerUploading: 'Uploading the flyer…',
      flyerErr: 'The flyer could not be uploaded (JPEG, PNG, WebP or GIF, up to 5 MB).',
      flyerDownload: 'Download flyer',
      repeat: 'Repeats',
      repeats: { '': 'Does not repeat', weekly: 'Every week', biweekly: 'Every 2 weeks', monthly: 'Every month' },
      monthlyOn: 'Which week of the month',
      until: 'Until',
      untilHelp: 'Up to a year. Each date is its own event: its activity can change and it is approved on its own.',
      ordinals: { 1: 'the first', 2: 'the second', 3: 'the third', 4: 'the fourth', 5: 'the last' },
      weekdays: ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'],
      every: { weekly: 'Every week', biweekly: 'Every 2 weeks', monthly: 'Every month' },
      applySeries: 'Also apply the title, times, place, organizer and flyer to the later dates of the series (each date keeps its own activity)',
      status: 'Status',
      backToReview: 'The bishopric already decided on this event. If you change anything, it goes back to waiting for approval.',
      save: 'Save',
      cancel: 'Cancel',
      close: 'Close',
      edit: 'Edit',
      del: 'Delete',
      delOne: 'Delete this date',
      delRest: 'Delete this and later dates',
      sure: 'Sure? Tap again',
      saved: 'Saved',
      savedSeries: (n) => `Series created: ${n} dates`,
      deleted: 'Deleted',
      err: 'Could not save',
      needTitle: 'Type a title.',
      needDate: 'Pick the date.',
      needUntil: 'Pick the date it repeats until.',
      badEnd: 'The end time must be after the start time.',
      decision: 'Bishopric decision',
      note: 'Note for whoever proposed it (optional)',
      approve: 'Approve',
      decline: 'Decline',
      approveSeries: 'Approve all pending dates in the series',
      declineSeries: 'Decline the pending dates in the series',
      decidedSeries: (n) => (n === 1 ? '1 date updated' : `${n} dates updated`),
      proposedBy: 'Proposed by',
      decidedBy: 'Decided by',
      bishopNote: 'Bishopric note',
      share: 'Share on WhatsApp',
      shareHelp: 'On a phone WhatsApp opens with the flyer and the details; you pick the groups.',
      shareHelpDesk: 'WhatsApp opens with the details; pick the group. To send the flyer, download it and attach it.',
      seeCalendar: 'See the ward calendar',
    },
  };

  let el = null;
  let ctx = null;
  let api = null;
  let events = null; // null: not loaded yet
  let loadErr = false;
  let loadedAt = 0;
  let month = null; // first day of the month shown, as a Date
  let mode = null; // 'month' or 'list'
  let filter = 'all';
  let open = null; // { id } in view mode, or { edit: doc } in the form
  let shareFile = null; // the flyer as a File, fetched when the dialog opens (sharing must start right on the tap)

  const tx = () => L[ctx && ctx.lang] || L.es;
  const esc = (v) => String(v ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
  const pad = (n) => String(n).padStart(2, '0');
  const iso = (d) => d.getFullYear() + '-' + pad(d.getMonth() + 1) + '-' + pad(d.getDate());
  const parse = (s) => {
    const [y, m, d] = String(s || '').split('-').map(Number);
    return new Date(y, (m || 1) - 1, d || 1);
  };
  const todayIso = () => iso(new Date());
  const locale = () => (ctx && ctx.lang === 'en' ? 'en-US' : 'es');
  const cap = (s) => s.charAt(0).toUpperCase() + s.slice(1);
  const fmtDay = (s, opts) => parse(s).toLocaleDateString(locale(), opts || { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });
  const fmtTime = (hm) => {
    if (!hm) return '';
    const [h, m] = hm.split(':').map(Number);
    return new Date(2000, 0, 1, h, m).toLocaleTimeString(locale(), { hour: 'numeric', minute: '2-digit' });
  };
  const when = (e) => (e.start ? fmtTime(e.start) + (e.end ? ' – ' + fmtTime(e.end) : '') : tx().allDay);
  // 1 to 4 for the first to fourth of its weekday in the month; 5 when it is the last one (as the API counts).
  const weekOfMonth = (d) => {
    const n = new Date(d);
    n.setDate(n.getDate() + 7);
    return n.getMonth() !== d.getMonth() ? 5 : Math.floor((d.getDate() - 1) / 7) + 1;
  };
  const repeatLabel = (e) => {
    if (!e.recurrence) return '';
    const k = tx();
    if (e.recurrence !== 'monthly') return k.every[e.recurrence] || e.recurrence;
    const d = parse(e.date);
    return `${k.every.monthly}, ${k.ordinals[weekOfMonth(d)]} ${k.weekdays[d.getDay()]}`;
  };
  // Plain text with line breaks; only http(s) links become links (new tab). Never HTML.
  const linkify = (s) =>
    esc(s).replace(/https?:\/\/[^\s<>"']+[^\s<>"'.,;:!?)]/g, (u) => `<a href="${u}" target="_blank" rel="noopener noreferrer">${u}</a>`);
  const uid = () => {
    const g = crypto.randomUUID();
    return 'YSCE:P' + String(Math.abs(parseInt(g.slice(0, 8), 16) | 0) % 1000).padStart(3, '0') + ':' + g;
  };
  const photoUrl = (id) => '/api/photos/' + encodeURIComponent(id);
  const byId = (id) => (events || []).find((e) => e.id === id);
  const sorted = (list) => [...list].sort((a, b) => (a.date + (a.start || '')).localeCompare(b.date + (b.start || '')));
  const visible = () => (events || []).filter((e) => filter === 'all' || e.status === filter);
  const errText = (e, fallback) => {
    const v = e && e.validationErrors;
    if (v && typeof v === 'object') {
      const first = Array.isArray(v) ? v[0] : Object.values(v)[0];
      const m = first && (first.message || (Array.isArray(first) ? first[0] : first));
      if (m) return String(m);
    }
    return fallback;
  };

  function css() {
    if (document.getElementById('cal-css')) return;
    const s = document.createElement('style');
    s.id = 'cal-css';
    s.textContent = `
.calbar{display:flex;gap:8px;align-items:center;flex-wrap:wrap;margin:-4px 0 12px}
.calbar h3{margin:0 8px 0 0;font-size:20px;min-width:9ch}
.calseg{display:inline-flex;border:1px solid var(--line);border-radius:8px;overflow:hidden}
.calseg button{border:0;border-radius:0;min-height:34px;padding:4px 12px;background:var(--card)}
.calseg button.on{background:var(--blue);color:#fff}
.calchips{display:flex;gap:6px;flex-wrap:wrap;margin:0 0 12px}
.calchips button{min-height:32px;padding:3px 12px;border-radius:99px;font-size:14px}
.calchips button.on{background:var(--blue);border-color:var(--blue);color:#fff}
.calpend{display:flex;gap:10px;align-items:center;flex-wrap:wrap;background:#fde7c7;color:#7a4b00;border-radius:10px;padding:10px 14px;margin:0 0 12px;font-weight:600}
.calgrid{display:grid;grid-template-columns:repeat(7,minmax(0,1fr));border:1px solid var(--line);border-radius:12px;overflow:hidden;background:var(--line);gap:1px}
.calgrid .h{background:var(--col);font-size:12px;font-weight:700;color:var(--mut);text-align:center;padding:6px 2px;text-transform:uppercase}
.calgrid .d{background:var(--card);min-height:104px;padding:4px;display:flex;flex-direction:column;gap:3px;min-width:0}
.calgrid .d.out{background:var(--col);opacity:.6}
.calgrid .d .n{font-size:13px;font-weight:700;color:var(--mut);padding:0 2px}
.calgrid .d.today .n{color:var(--acc-ink);background:var(--acc);border-radius:99px;align-self:flex-start;padding:0 7px}
.calev{display:block;width:100%;text-align:start;font-size:12px;font-weight:600;line-height:1.25;padding:2px 5px;min-height:0;border-radius:5px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;border:1px solid transparent}
.calev.approved{background:#d8f0e0;color:#1d5c36}
.calev.proposed{background:#fff6dc;color:#7a4b00;border:1px dashed #c9a23a}
.calev.declined{background:var(--col);color:var(--mut);text-decoration:line-through}
.calmore{font-size:12px;color:var(--mut);background:none;border:0;min-height:0;padding:0 4px;text-align:start}
.callist{display:grid;gap:14px}
.callist .day{border:1px solid var(--line);border-radius:12px;padding:10px 14px;background:var(--col)}
.callist .day h4{margin:0 0 6px;font-size:16px}
.calrow{display:grid;grid-template-columns:96px minmax(0,1fr) auto;gap:10px;align-items:center;padding:8px 0;border-top:1px solid var(--line);cursor:pointer;text-align:start;background:none;border-left:0;border-right:0;border-bottom:0;border-radius:0;width:100%;font-weight:400;min-height:0}
.calrow:first-of-type{border-top:0}
.calrow .tm{font-weight:800;color:var(--blue2);font-size:14px}
.calrow .tl b{display:block}
.calrow .tl small{color:var(--mut)}
.calrow img{width:44px;height:44px;object-fit:cover;border-radius:6px}
.calrow.declined b{text-decoration:line-through;color:var(--mut)}
.caltag{display:inline-block;font-size:12px;font-weight:700;padding:1px 8px;border-radius:99px;vertical-align:1px}
.caltag.approved{background:#d8f0e0;color:#1d5c36}.caltag.proposed{background:#fde7c7;color:#7a4b00}.caltag.declined{background:var(--col);color:var(--mut);border:1px solid var(--line)}
.calfly{display:block;max-width:100%;max-height:60vh;margin:12px auto;border-radius:10px;border:1px solid var(--line)}
.calinfo{display:grid;gap:4px;margin:6px 0 10px;font-size:15px}
.calinfo .mut{color:var(--mut)}
.caldesc{white-space:pre-wrap;overflow-wrap:anywhere;background:var(--col);border-radius:10px;padding:10px 12px;margin:10px 0}
.caldesc a{color:var(--blue2);text-decoration:underline}
.caldec{border-top:1px solid var(--line);margin-top:14px;padding-top:12px}
.caldec h4{margin:0 0 8px}
.calok{background:#2d7a4b!important;border-color:#2d7a4b!important;color:#fff!important}
.calnote{background:#fff6dc;color:#5a3a00;border-radius:8px;padding:8px 12px;margin:8px 0;white-space:pre-wrap}
.calwarn{background:#fde7c7;color:#7a4b00;border-radius:8px;padding:8px 12px;margin:8px 0;font-size:14px}
.calhelp{font-size:13px;color:var(--mut);margin-top:4px;font-weight:400}
.calflyedit{display:flex;gap:10px;align-items:center;flex-wrap:wrap;margin-top:4px}
.calflyedit img{width:72px;height:72px;object-fit:cover;border-radius:8px;border:1px solid var(--line)}
.calchk{display:flex;gap:8px;align-items:flex-start;font-size:14px;margin:10px 0}
.calchk input{width:20px;height:20px;flex:none;margin-top:1px}
@media(max-width:700px){.calt{display:none}.calgrid .d{min-height:70px;padding:2px}.calev{font-size:10px;padding:1px 3px}.calgrid .h{font-size:10px}.calrow{grid-template-columns:72px minmax(0,1fr) auto}}
`;
    document.head.appendChild(s);
  }

  async function load() {
    try {
      api = api || (await window.claude.use('calendar'));
      if (!api) throw new Error('unavailable');
      events = await api.list();
      loadErr = false;
      loadedAt = Date.now();
    } catch (_) {
      events = events || [];
      loadErr = true;
    }
    draw();
    if (open && open.id) drawDialog();
  }

  // ------------------------------------------------------------------------------------------------- the page

  function draw() {
    if (!el || !el.isConnected) return;
    const k = tx();
    const canEdit = !!(api && api.canEdit);
    const canApprove = !!(api && api.canApprove);
    const pending = (events || []).filter((e) => e.status === 'proposed' && e.date >= todayIso()).length;
    const title = cap(month.toLocaleDateString(locale(), { month: 'long', year: 'numeric' }));

    let body;
    if (events === null) body = '';
    else if (loadErr && !events.length) body = `<div class="empty">${esc(k.loadErr)}</div>`;
    else body = mode === 'list' ? listView() : monthView();

    el.innerHTML = `<div class="bar"><h2>${esc(k.tab)}</h2>${canEdit ? `<button class="pri" data-cal="new">${esc(k.add)}</button>` : ''}</div>
${canApprove && pending ? `<div class="calpend"><span>${esc(k.pending(pending))}</span><button class="sm" data-cal="review">${esc(k.review)}</button></div>` : ''}
<div class="calbar">
  ${mode === 'month' ? `<button class="sm" data-cal="prev" aria-label="${esc(k.prev)}">‹</button><h3>${esc(title)}</h3><button class="sm" data-cal="next" aria-label="${esc(k.next)}">›</button>` : ''}
  <button class="sm" data-cal="today">${esc(k.today)}</button>
  <span style="flex:1"></span>
  <span class="calseg"><button data-cal="mode" data-v="month" class="${mode === 'month' ? 'on' : ''}">${esc(k.month)}</button><button data-cal="mode" data-v="list" class="${mode === 'list' ? 'on' : ''}">${esc(k.list)}</button></span>
</div>
${canEdit ? `<div class="calchips">${Object.keys(k.filters).map((f) => `<button data-cal="filter" data-v="${f}" class="${f === filter ? 'on' : ''}">${esc(k.filters[f])}</button>`).join('')}</div>` : ''}
${body}`;
  }

  function monthView() {
    const k = tx();
    const first = new Date(month.getFullYear(), month.getMonth(), 1);
    const start = new Date(first);
    start.setDate(1 - first.getDay());
    const byDay = {};
    for (const e of sorted(visible())) (byDay[e.date] = byDay[e.date] || []).push(e);
    const t = todayIso();
    let cells = k.days.map((d) => `<div class="h">${esc(d)}</div>`).join('');
    const d = new Date(start);
    for (let i = 0; i < 42; i++) {
      const key = iso(d);
      const list = byDay[key] || [];
      const out = d.getMonth() !== month.getMonth();
      if (i === 35 && out) break; // five weeks are enough
      cells += `<div class="d${out ? ' out' : ''}${key === t ? ' today' : ''}"><span class="n">${d.getDate()}</span>${list
        .slice(0, 3)
        .map((e) => `<button class="calev ${esc(e.status)}" data-cal="open" data-id="${esc(e.id)}" title="${esc(e.title)}">${e.start ? `<span class="calt">${esc(fmtTime(e.start))} </span>` : ''}${esc(e.title)}</button>`)
        .join('')}${list.length > 3 ? `<button class="calmore" data-cal="day" data-v="${key}">${esc(k.more(list.length - 3))}</button>` : ''}</div>`;
      d.setDate(d.getDate() + 1);
    }
    return `<div class="calgrid">${cells}</div>`;
  }

  function listView() {
    const k = tx();
    const t = todayIso();
    const list = sorted(visible().filter((e) => e.date >= t));
    if (!list.length) return `<div class="empty">${esc(k.noneUpcoming)}</div>`;
    const days = [];
    for (const e of list) {
      if (!days.length || days[days.length - 1].date !== e.date) days.push({ date: e.date, list: [] });
      days[days.length - 1].list.push(e);
    }
    const canEdit = !!(api && api.canEdit);
    return `<div class="callist">${days
      .map(
        (g) => `<div class="day"><h4>${esc(cap(fmtDay(g.date)))}</h4>${g.list
          .map(
            (e) => `<button class="calrow ${esc(e.status)}" data-cal="open" data-id="${esc(e.id)}"><span class="tm">${esc(when(e))}</span><span class="tl"><b>${esc(e.title)}</b><small>${esc(
              [e.location, e.organizer, repeatLabel(e)].filter(Boolean).join(' · '),
            )}</small>${canEdit ? ` <span class="caltag ${esc(e.status)}">${esc(k.statuses[e.status] || e.status)}</span>` : ''}</span>${
              e.flyerId ? `<img alt="" loading="lazy" src="${esc(photoUrl(e.flyerId))}">` : '<span></span>'
            }</button>`,
          )
          .join('')}</div>`,
      )
      .join('')}</div>`;
  }

  // ----------------------------------------------------------------------------------------------- the dialog

  function overlay() {
    let ov = document.getElementById('cal-ov');
    if (!ov) {
      ov = document.createElement('div');
      ov.id = 'cal-ov';
      ov.className = 'ov';
      ov.innerHTML = '<div class="dlg" id="cal-dlg" role="dialog" aria-modal="true"></div>';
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
    shareFile = null;
    const ov = document.getElementById('cal-ov');
    if (ov) ov.classList.remove('show');
  }

  function openEvent(id) {
    open = { id };
    shareFile = null;
    const e = byId(id);
    // Fetch the flyer now: the share sheet only opens straight from a tap, with the file already in hand.
    if (e && e.flyerId && e.status === 'approved' && navigator.canShare) {
      fetch(photoUrl(e.flyerId), { credentials: 'same-origin' })
        .then((r) => (r.ok ? r.blob() : null))
        .then((b) => {
          if (!b || !open || open.id !== id) return;
          const ext = (b.type.split('/')[1] || 'jpg').replace('jpeg', 'jpg');
          const f = new File([b], 'flyer.' + ext, { type: b.type });
          if (navigator.canShare({ files: [f] })) shareFile = f;
        })
        .catch(() => {});
    }
    drawDialog();
  }

  function drawDialog() {
    const ov = overlay();
    const dlg = document.getElementById('cal-dlg');
    if (open && open.edit) dlg.innerHTML = formHtml(open.edit);
    else {
      const e = open && byId(open.id);
      if (!e) return close();
      dlg.innerHTML = viewHtml(e);
    }
    ov.classList.add('show');
  }

  function viewHtml(e) {
    const k = tx();
    const canEdit = !!(api && api.canEdit);
    const canApprove = !!(api && api.canApprove);
    const mayDelete = canEdit && (e.status !== 'approved' || canApprove);
    const pendingInSeries = e.series ? (events || []).filter((x) => x.series === e.series && x.status === 'proposed').length : 0;
    const mobileShare = !!(navigator.canShare && navigator.share);
    return `<h3>${esc(e.title)}</h3>
${canEdit ? `<div><span class="caltag ${esc(e.status)}">${esc(k.statuses[e.status] || e.status)}</span></div>` : ''}
<div class="calinfo">
  <div>📅 <b>${esc(fmtDay(e.date))}</b> · ${esc(when(e))}</div>
  ${e.location ? `<div>📍 ${esc(e.location)}</div>` : ''}
  ${e.organizer ? `<div class="mut">${esc(k.organizer)}: ${esc(e.organizer)}</div>` : ''}
  ${e.recurrence ? `<div class="mut">🔁 ${esc(repeatLabel(e))}</div>` : ''}
</div>
${e.description ? `<div class="caldesc">${linkify(e.description)}</div>` : ''}
${e.flyerId ? `<img class="calfly" alt="${esc(k.flyer)}" src="${esc(photoUrl(e.flyerId))}">` : ''}
${canEdit && e.decisionNote ? `<div class="calnote"><b>${esc(k.bishopNote)}:</b> ${esc(e.decisionNote)}</div>` : ''}
${canEdit && (e.proposedBy || e.decidedBy) ? `<div class="calhelp">${e.proposedBy ? `${esc(k.proposedBy)}: ${esc(e.proposedBy)}` : ''}${e.decidedBy ? ` · ${esc(k.decidedBy)}: ${esc(e.decidedBy)}` : ''}</div>` : ''}
${
  e.status === 'approved'
    ? `<div class="row" style="justify-content:flex-start"><button class="calok" data-cal="share">${esc(k.share)}</button>${
        e.flyerId ? `<a class="ghost" style="align-self:center" href="${esc(photoUrl(e.flyerId))}" download="flyer">${esc(k.flyerDownload)}</a>` : ''
      }</div><div class="calhelp">${esc(mobileShare ? k.shareHelp : k.shareHelpDesk)}</div>`
    : ''
}
${
  canApprove
    ? `<div class="caldec"><h4>${esc(k.decision)}</h4>
  <label class="f">${esc(k.note)}<textarea id="cal-note" rows="2" maxlength="1000">${esc(e.decisionNote || '')}</textarea></label>
  <div class="row" style="justify-content:flex-start">
    <button class="calok" data-cal="decide" data-v="approved">${esc(k.approve)}</button>
    <button class="danger" data-cal="decide" data-v="declined">${esc(k.decline)}</button>
  </div>
  ${
    pendingInSeries > 1 || (pendingInSeries === 1 && e.status !== 'proposed')
      ? `<div class="row" style="justify-content:flex-start;margin-top:8px"><button class="sm" data-cal="decideSeries" data-v="approved">${esc(k.approveSeries)} (${pendingInSeries})</button><button class="sm danger" data-cal="decideSeries" data-v="declined">${esc(k.declineSeries)}</button></div>`
      : ''
  }
</div>`
    : ''
}
<div class="row">
  ${mayDelete ? `<button class="ghost danger" data-cal="del">${esc(e.series ? k.delOne : k.del)}</button>` : ''}
  ${mayDelete && e.series ? `<button class="ghost danger" data-cal="delRest">${esc(k.delRest)}</button>` : ''}
  <span class="sp"></span>
  ${canEdit ? `<button data-cal="edit">${esc(k.edit)}</button>` : ''}
  <button class="pri" data-cal="close">${esc(k.close)}</button>
</div>`;
  }

  function formHtml(x) {
    const k = tx();
    const isNew = !byId(x.id);
    const canApprove = !!(api && api.canApprove);
    const prev = byId(x.id);
    const d = x.date ? parse(x.date) : null;
    const wk = x.repeatWeek || (d ? weekOfMonth(d) : 1);
    const wdName = d ? k.weekdays[d.getDay()] : '';
    return `<h3>${esc(isNew ? k.dlgNew : k.dlgEdit)}</h3>
${!canApprove && prev && prev.status !== 'proposed' ? `<div class="calwarn">${esc(k.backToReview)}</div>` : ''}
<label class="f">${esc(k.title)}<input id="cal-title" maxlength="200" value="${esc(x.title || '')}"></label>
<div class="f2">
  <label class="f">${esc(k.date)}<input id="cal-date" type="date" value="${esc(x.date || '')}"></label>
  <label class="f">${esc(k.start)}<input id="cal-start" type="time" value="${esc(x.start || '')}"></label>
  <label class="f">${esc(k.end)}<input id="cal-end" type="time" value="${esc(x.end || '')}"></label>
</div>
<div class="f2">
  <label class="f">${esc(k.location)}<input id="cal-loc" maxlength="200" value="${esc(x.location || '')}"></label>
  <label class="f">${esc(k.organizer)}<input id="cal-org" maxlength="150" list="cal-orgs" value="${esc(x.organizer || '')}"><datalist id="cal-orgs">${k.orgs.map((o) => `<option value="${esc(o)}">`).join('')}</datalist></label>
</div>
<label class="f">${esc(k.desc)}<textarea id="cal-desc" rows="4" maxlength="4000">${esc(x.description || '')}</textarea><div class="calhelp">${esc(k.descHelp)}</div></label>
<div class="f" style="margin-top:12px"><label class="f">${esc(k.flyer)}</label>
  <div class="calflyedit">${x.flyerId ? `<img alt="" src="${esc(photoUrl(x.flyerId))}">` : ''}
    <label class="sm" style="display:inline-flex;align-items:center;border:1px solid var(--line);border-radius:8px;padding:4px 12px;min-height:32px;cursor:pointer;font-weight:600;font-size:14px;background:var(--card)">${esc(x.flyerId ? k.flyerChange : k.flyerAdd)}<input id="cal-file" type="file" accept="image/jpeg,image/png,image/webp,image/gif" style="display:none"></label>
    ${x.flyerId ? `<button class="sm ghost danger" data-cal="flyerRemove">${esc(k.flyerRemove)}</button>` : ''}
    <span id="cal-upl" class="calhelp"></span>
  </div>
</div>
${
  isNew
    ? `<div class="f2">
  <label class="f">${esc(k.repeat)}<select id="cal-rep">${Object.keys(k.repeats).map((r) => `<option value="${r}" ${r === (x.repeat || '') ? 'selected' : ''}>${esc(k.repeats[r])}</option>`).join('')}</select></label>
  ${
    x.repeat === 'monthly'
      ? `<label class="f">${esc(k.monthlyOn)}<select id="cal-wk">${[1, 2, 3, 4, 5].map((n) => `<option value="${n}" ${n === Number(wk) ? 'selected' : ''}>${esc(k.ordinals[n] + ' ' + wdName)}</option>`).join('')}</select></label>`
      : ''
  }
  ${x.repeat ? `<label class="f">${esc(k.until)}<input id="cal-until" type="date" value="${esc(x.until || '')}"></label>` : ''}
</div>${x.repeat ? `<div class="calhelp">${esc(k.untilHelp)}</div>` : ''}`
    : x.series
      ? `<label class="calchk"><input type="checkbox" id="cal-applys" ${x.applyToSeries ? 'checked' : ''}><span>${esc(k.applySeries)}</span></label>`
      : ''
}
${
  canApprove
    ? `<label class="f" style="margin-top:12px">${esc(k.status)}<select id="cal-status">${['approved', 'proposed', 'declined'].map((s) => `<option value="${s}" ${s === x.status ? 'selected' : ''}>${esc(k.statuses[s])}</option>`).join('')}</select></label>`
    : ''
}
<div class="row"><span class="sp"></span><button data-cal="cancel">${esc(k.cancel)}</button><button class="pri" data-cal="save">${esc(k.save)}</button></div>`;
  }

  // Keep what is typed when the form redraws (a new repeat choice, a flyer).
  function readForm() {
    const x = open.edit;
    const v = (id) => {
      const n = document.getElementById(id);
      return n ? n.value : undefined;
    };
    x.title = v('cal-title');
    x.date = v('cal-date');
    x.start = v('cal-start');
    x.end = v('cal-end');
    x.location = v('cal-loc');
    x.organizer = v('cal-org');
    x.description = v('cal-desc');
    if (v('cal-rep') !== undefined) x.repeat = v('cal-rep');
    if (v('cal-wk') !== undefined) x.repeatWeek = Number(v('cal-wk'));
    if (v('cal-until') !== undefined) x.until = v('cal-until');
    if (v('cal-status') !== undefined) x.status = v('cal-status');
    const a = document.getElementById('cal-applys');
    if (a) x.applyToSeries = a.checked;
    return x;
  }

  function startEdit(e) {
    const canApprove = !!(api && api.canApprove);
    open = {
      edit: e
        ? { ...e, applyToSeries: false }
        : { id: uid(), title: '', date: iso(mode === 'month' && month.getMonth() !== new Date().getMonth() ? month : new Date()), status: canApprove ? 'approved' : 'proposed', repeat: '' },
    };
    drawDialog();
    const t = document.getElementById('cal-title');
    if (t && !e) t.focus();
  }

  async function save() {
    const k = tx();
    const x = readForm();
    if (!String(x.title || '').trim()) return ctx.toast(k.needTitle);
    if (!x.date) return ctx.toast(k.needDate);
    if (x.end && (!x.start || x.end < x.start)) return ctx.toast(k.badEnd);
    if (x.repeat && !x.until) return ctx.toast(k.needUntil);
    const isNew = !byId(x.id);
    const doc = {
      id: x.id,
      title: x.title.trim(),
      description: (x.description || '').trim() || null,
      organizer: (x.organizer || '').trim() || null,
      location: (x.location || '').trim() || null,
      date: x.date,
      start: x.start || null,
      end: x.end || null,
      status: x.status || 'proposed',
      decisionNote: x.decisionNote || null,
      flyerId: x.flyerId || null,
    };
    if (isNew && x.repeat) doc.repeat = { every: x.repeat, until: x.until, week: x.repeat === 'monthly' ? Number(x.repeatWeek || weekOfMonth(parse(x.date))) : null };
    if (!isNew && x.applyToSeries) doc.applyToSeries = true;
    const btn = document.querySelector('[data-cal="save"]');
    if (btn) btn.disabled = true;
    try {
      await api.save(doc);
      close();
      await load();
      ctx.toast(doc.repeat ? k.savedSeries((events || []).filter((e) => e.series && e.series === (byId(doc.id) || {}).series).length) : k.saved);
    } catch (e) {
      if (btn) btn.disabled = false;
      ctx.toast(errText(e, k.err));
    }
  }

  // Flyers are resized in the browser (longest side 1600 px, JPEG): sharp on a phone and well under the 5 MB limit.
  async function shrink(file) {
    if (file.type === 'image/gif') return file; // keep the animation
    const url = URL.createObjectURL(file);
    try {
      const img = await new Promise((res, rej) => {
        const i = new Image();
        i.onload = () => res(i);
        i.onerror = rej;
        i.src = url;
      });
      const max = 1600;
      const scale = Math.min(1, max / Math.max(img.naturalWidth, img.naturalHeight));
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

  async function uploadFlyer(file) {
    const k = tx();
    readForm();
    const msg = document.getElementById('cal-upl');
    if (msg) msg.textContent = k.flyerUploading;
    try {
      const r = await api.uploadFlyer(await shrink(file));
      if (open && open.edit) {
        open.edit.flyerId = r.id;
        drawDialog();
      }
    } catch (_) {
      if (msg) msg.textContent = '';
      ctx.toast(k.flyerErr);
    }
  }

  // The message for WhatsApp: always in Spanish (the ward's language), with WhatsApp's *bold*.
  function shareText(e) {
    const d = parse(e.date).toLocaleDateString('es', { weekday: 'long', day: 'numeric', month: 'long' });
    const t = e.start
      ? new Date(2000, 0, 1, ...e.start.split(':').map(Number)).toLocaleTimeString('es', { hour: 'numeric', minute: '2-digit' }) +
        (e.end ? ' a ' + new Date(2000, 0, 1, ...e.end.split(':').map(Number)).toLocaleTimeString('es', { hour: 'numeric', minute: '2-digit' }) : '')
      : '';
    const lines = [`*${e.title}*`, `📅 ${d.charAt(0).toUpperCase() + d.slice(1)}${t ? ' · ' + t : ''}`];
    if (e.location) lines.push(`📍 ${e.location}`);
    if (e.organizer) lines.push(`👥 ${e.organizer}`);
    if (e.description) lines.push('', e.description);
    lines.push('', `${L.es.seeCalendar}: ${location.origin}/app#calendar`);
    return lines.join('\n');
  }

  async function share(e) {
    const text = shareText(e);
    if (shareFile && navigator.canShare && navigator.canShare({ files: [shareFile] })) {
      try {
        await navigator.share({ files: [shareFile], text });
        return;
      } catch (err) {
        if (err && err.name === 'AbortError') return;
      }
    }
    window.open('https://wa.me/?text=' + encodeURIComponent(text), '_blank', 'noopener');
  }

  async function decide(e, status) {
    const k = tx();
    const note = (document.getElementById('cal-note') || {}).value || '';
    try {
      await api.save({ ...e, status, decisionNote: note.trim() || null, repeat: null, applyToSeries: false });
      ctx.toast(k.saved);
      await load();
    } catch (err) {
      ctx.toast(errText(err, k.err));
    }
  }

  async function decideSeries(e, status) {
    const k = tx();
    const note = (document.getElementById('cal-note') || {}).value || '';
    try {
      const n = await api.decideSeries(e.series, status, note.trim());
      ctx.toast(k.decidedSeries(n || 0));
      await load();
    } catch (err) {
      ctx.toast(errText(err, k.err));
    }
  }

  async function remove(e, rest, button) {
    const k = tx();
    if (!button.dataset.sure) {
      button.dataset.sure = '1';
      button.textContent = k.sure;
      return;
    }
    try {
      if (rest) await api.removeSeries(e.series, e.date);
      else await api.remove(e.id);
      close();
      ctx.toast(k.deleted);
      await load();
    } catch (err) {
      ctx.toast(errText(err, k.err));
    }
  }

  function onDialogClick(ev) {
    const b = ev.target.closest('[data-cal]');
    if (!b) return;
    const a = b.dataset.cal;
    const e = open && open.id ? byId(open.id) : null;
    if (a === 'close' || a === 'cancel') {
      if (a === 'cancel' && open && open.edit && byId(open.edit.id)) return openEvent(open.edit.id);
      return close();
    }
    if (a === 'edit' && e) return startEdit(e);
    if (a === 'save') return save();
    if (a === 'flyerRemove' && open && open.edit) {
      readForm();
      open.edit.flyerId = null;
      return drawDialog();
    }
    if (a === 'share' && e) return share(e);
    if (a === 'decide' && e) return decide(e, b.dataset.v);
    if (a === 'decideSeries' && e) return decideSeries(e, b.dataset.v);
    if (a === 'del' && e) return remove(e, false, b);
    if (a === 'delRest' && e) return remove(e, true, b);
  }

  function onDialogChange(ev) {
    if (!open || !open.edit) return;
    if (ev.target.id === 'cal-file' && ev.target.files && ev.target.files[0]) return uploadFlyer(ev.target.files[0]);
    if (ev.target.id === 'cal-rep' || (ev.target.id === 'cal-date' && open.edit.repeat === 'monthly')) {
      readForm();
      if (ev.target.id === 'cal-date' && open.edit.date) open.edit.repeatWeek = weekOfMonth(parse(open.edit.date));
      if (open.edit.repeat && !open.edit.until && open.edit.date) {
        const u = parse(open.edit.date);
        u.setMonth(u.getMonth() + 3);
        open.edit.until = iso(u);
      }
      drawDialog();
    }
  }

  function onPageClick(ev) {
    const b = ev.target.closest('[data-cal]');
    if (!b) return;
    const a = b.dataset.cal;
    if (a === 'new') return startEdit(null);
    if (a === 'open') return openEvent(b.dataset.id);
    if (a === 'prev' || a === 'next') {
      month = new Date(month.getFullYear(), month.getMonth() + (a === 'prev' ? -1 : 1), 1);
      return draw();
    }
    if (a === 'today') {
      const n = new Date();
      month = new Date(n.getFullYear(), n.getMonth(), 1);
      return draw();
    }
    if (a === 'mode') {
      mode = b.dataset.v;
      try {
        localStorage.setItem('ysa-cal-mode', mode);
      } catch (_) {}
      return draw();
    }
    if (a === 'filter') {
      filter = b.dataset.v;
      return draw();
    }
    if (a === 'review') {
      filter = 'proposed';
      mode = 'list';
      return draw();
    }
    if (a === 'day') {
      // "+n más" in a month cell: the list from that day on.
      mode = 'list';
      return draw();
    }
  }

  window.ysaViews = window.ysaViews || {};
  window.ysaViews.calendar = {
    label: (lang) => (L[lang] || L.es).tab,
    async render(target, c) {
      css();
      const first = el !== target || events === null;
      el = target;
      ctx = c;
      if (!month) {
        const n = new Date();
        month = new Date(n.getFullYear(), n.getMonth(), 1);
      }
      if (!mode) {
        try {
          mode = localStorage.getItem('ysa-cal-mode');
        } catch (_) {}
        if (mode !== 'month' && mode !== 'list') mode = window.matchMedia && matchMedia('(max-width: 700px)').matches ? 'list' : 'month';
      }
      el.onclick = onPageClick;
      if (first) {
        api = await window.claude.use('calendar');
      }
      draw();
      // The page redraws every view on each data poll (about every 20 seconds); reload the calendar at most every 30.
      if (first || Date.now() - loadedAt > 30000) load();
    },
  };
})();
