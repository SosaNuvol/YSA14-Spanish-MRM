// "Memorizar" tab: texts the ward's members and leaders memorize. Everyone signed in sees it, Members included.
// index.html shows it through window.ysaViews: { label(lang), render(el, { lang, esc, toast }) }.
//
// TO ADD A DOCUMENT: add one entry to DOCS below. Nothing else changes (no database, no API).
//   id     short, unique, lowercase (it is kept in the browser to remember the last one opened)
//   title  { es, en }
//   source { es, en }   the reference or author, shown under the title
//   note   { es, en }   optional, one line on why the ward memorizes it
//   es, en              the text: a list of lines. A line can be a string, or [number, text] for a numbered verse.
//                       Short lines (one phrase each) are easier to memorize. Leave out a language you don't have:
//                       the page then shows the other one.
// The order of DOCS is the order of the list.
(function () {
  const DOCS = [
    {
      id: 'efesios6',
      title: { es: 'La armadura de Dios', en: 'The Armor of God' },
      source: { es: 'Efesios 6:10–17', en: 'Ephesians 6:10–17' },
      note: {
        es: 'El lema de nuestro barrio: firmes en la verdad.',
        en: "Our ward's motto: standing firm in the truth.",
      },
      es: [
        [10, 'Por lo demás, hermanos míos, fortaleceos en el Señor, y en la fuerza de su poder.'],
        [11, 'Vestíos de toda la armadura de Dios, para que podáis estar firmes contra las asechanzas del diablo.'],
        [12, 'Porque no tenemos lucha contra sangre y carne, sino contra principados, contra potestades, contra los gobernadores de las tinieblas de este mundo, contra las fuerzas espirituales de maldad en las regiones celestes.'],
        [13, 'Por tanto, tomad toda la armadura de Dios, para que podáis resistir en el día malo, y habiendo acabado todo, estar firmes.'],
        [14, 'Estad pues firmes, ceñidos vuestros lomos con la verdad, y vestidos con la coraza de justicia.'],
        [15, 'Y calzados los pies con la preparación del evangelio de paz;'],
        [16, 'sobre todo, tomad el escudo de la fe, con el que podáis apagar todos los dardos de fuego del maligno.'],
        [17, 'Y tomad el yelmo de la salvación, y la espada del Espíritu, que es la palabra de Dios;'],
      ],
      en: [
        [10, 'Finally, my brethren, be strong in the Lord, and in the power of his might.'],
        [11, 'Put on the whole armour of God, that ye may be able to stand against the wiles of the devil.'],
        [12, 'For we wrestle not against flesh and blood, but against principalities, against powers, against the rulers of the darkness of this world, against spiritual wickedness in high places.'],
        [13, 'Wherefore take unto you the whole armour of God, that ye may be able to withstand in the evil day, and having done all, to stand.'],
        [14, 'Stand therefore, having your loins girt about with truth, and having on the breastplate of righteousness;'],
        [15, 'And your feet shod with the preparation of the gospel of peace;'],
        [16, 'Above all, taking the shield of faith, wherewith ye shall be able to quench all the fiery darts of the wicked.'],
        [17, 'And take the helmet of salvation, and the sword of the Spirit, which is the word of God:'],
      ],
    },
    {
      id: 'estandarte',
      title: { es: 'El estandarte de la verdad', en: 'The Standard of Truth' },
      source: { es: 'José Smith, 1842', en: 'Joseph Smith, 1842' },
      es: [
        'El estandarte de la verdad se ha izado.',
        'Ninguna mano impía puede detener el progreso de la obra:',
        'las persecuciones se encarnizarán,',
        'el populacho podrá conspirar,',
        'los ejércitos podrán congregarse',
        'y la calumnia podrá difamar;',
        'mas la verdad de Dios seguirá adelante',
        'valerosa, noble e independiente',
        'hasta que haya penetrado en todo continente,',
        'visitado toda región,',
        'abarcado todo país',
        'y resonado en todo oído;',
        'hasta que se cumplan los propósitos de Dios',
        'y el gran Jehová diga que la obra está concluida.',
      ],
      en: [
        'The Standard of Truth has been erected;',
        'no unhallowed hand can stop the work from progressing;',
        'persecutions may rage,',
        'mobs may combine,',
        'armies may assemble,',
        'calumny may defame,',
        'but the truth of God will go forth',
        'boldly, nobly, and independent,',
        'till it has penetrated every continent,',
        'visited every clime,',
        'swept every country,',
        'and sounded in every ear,',
        'till the purposes of God shall be accomplished,',
        'and the Great Jehovah shall say the work is done.',
      ],
    },
  ];

  const L = {
    es: {
      tab: 'Memorizar',
      title: 'Para memorizar',
      help: 'Textos que el barrio aprende de memoria, miembros y líderes. Lee, practica con las primeras letras y al final dilo de memoria. «Proyectar» lo muestra en pantalla completa para el proyector.',
      read: 'Leer',
      letters: 'Primeras letras',
      hide: 'De memoria',
      hideHelp: 'Toca una línea para verla.',
      showAll: 'Mostrar todo',
      toEn: 'Ver en inglés',
      toEs: 'Ver en español',
      back: '← Lista',
      copy: 'Copiar texto',
      copied: 'Copiado',
      project: 'Proyectar',
      close: 'Cerrar',
      keys: 'Esc sale · → o clic: siguiente línea / texto · ← anterior · 1 2 3 modo · I idioma',
    },
    en: {
      tab: 'Memorize',
      title: 'To memorize',
      help: 'Texts the ward learns by heart, members and leaders. Read it, practice with the first letters, and last say it from memory. "Project" shows it full screen for the projector.',
      read: 'Read',
      letters: 'First letters',
      hide: 'From memory',
      hideHelp: 'Tap a line to see it.',
      showAll: 'Show all',
      toEn: 'See in English',
      toEs: 'See in Spanish',
      back: '← List',
      copy: 'Copy text',
      copied: 'Copied',
      project: 'Project',
      close: 'Close',
      keys: 'Esc exits · → or click: next line / text · ← back · 1 2 3 mode · L language',
    },
  };

  const KEY = 'bp-memorize';
  const MODES = ['read', 'letters', 'hide'];
  let st = { id: DOCS[0].id, mode: 'read', swap: false };
  try { st = Object.assign(st, JSON.parse(localStorage.getItem(KEY) || '{}')); } catch (_) {}
  if (!DOCS.some((d) => d.id === st.id)) st.id = DOCS[0].id;
  if (!MODES.includes(st.mode)) st.mode = 'read';
  let shown = new Set(); // lines revealed in "from memory"
  let picked = false;    // on phones: the list or the text
  let ctx = null;        // { target, c } of the last render, to redraw the tab after the projector changes something

  const keep = () => { try { localStorage.setItem(KEY, JSON.stringify(st)); } catch (_) {} };
  const pick = (o, lang) => (o ? o[lang] || o.es || o.en || '' : '');
  const cur = () => DOCS.find((x) => x.id === st.id) || DOCS[0];
  const has = (d, l) => !!(d[l] && d[l].length);
  // The text's language: the page's language, or the other one with "Ver en inglés".
  const textLang = (d, lang) => {
    let l = st.swap ? (lang === 'es' ? 'en' : 'es') : lang;
    if (!has(d, l)) l = has(d, 'es') ? 'es' : 'en';
    return l;
  };
  // "Primeras letras": every word keeps its first letter and its punctuation.
  const firstLetters = (s) => s.replace(/[\p{L}\p{M}'’]+/gu, (w) => w[0] + '·'.repeat(Math.min(w.length - 1, 8)));
  const esc = (v) => String(v ?? '').replace(/[&<>"']/g, (ch) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[ch]));

  function css() {
    if (document.getElementById('mz-css')) return;
    const s = document.createElement('style');
    s.id = 'mz-css';
    s.textContent = `
.mz{display:grid;grid-template-columns:260px minmax(0,1fr);gap:20px;align-items:start}
.mz .aglist button small{display:block;color:var(--mut);font-size:13px}
.mzsheet{border:1px solid var(--line);border-radius:12px;padding:clamp(16px,3vw,32px);background:var(--card);border-top:4px solid var(--gold)}
.mzsheet h3{font-family:Cinzel,Georgia,serif;font-size:clamp(24px,3.4vw,32px);margin:0;line-height:1.15;color:var(--blue2)}
.mzsrc{font-weight:700;color:var(--mut);margin-top:4px}
.mznote{font-style:italic;color:var(--mut);margin-top:6px;font-size:15px}
.mzbar{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin:16px 0 6px}
.mzseg{display:inline-flex;border:1px solid var(--line);border-radius:8px;overflow:hidden}
.mzseg button{border:0;border-radius:0;min-height:36px;background:var(--card)}
.mzseg button[aria-pressed=true]{background:var(--blue);color:#fff}
.mztext{font-size:clamp(18px,2.2vw,21px);line-height:1.7;margin:14px 0 0;max-width:62ch}
.mzline{display:block;margin:0 0 .35em;border-radius:6px}
.mzline sup{font-weight:800;color:var(--gold);font-size:.62em;margin-right:.3em}
.mzline.hid{cursor:pointer;color:transparent;background:var(--col);user-select:none}
.mzline.hid sup{color:var(--mut)}
.mzline.hid:focus-visible{outline:2px solid var(--blue2)}
.mzlet{letter-spacing:.04em}
.mzback{display:none;margin-bottom:10px}
@media(max-width:800px){.mz{grid-template-columns:1fr}.mz.sel .mzlist{display:none}.mz:not(.sel) .mzsheet{display:none}.mz.sel .mzback{display:inline-block}.mz .aglist{flex-direction:column}.mz .aglist button{width:100%}}
/* Projector: navy ground, white text, gold title, text sized to fill the screen. */
.mzproj{position:fixed;inset:0;z-index:50;background:#16264A;color:#fff;display:flex;flex-direction:column;padding:3vh 5vw;cursor:default;font-family:Manrope,system-ui,sans-serif}
.mzproj.idle{cursor:none}
.mzproj .pj{flex:1;min-height:0;display:flex;flex-direction:column;justify-content:center;overflow:hidden}
.mzproj .pjin{max-width:100%}
.mzproj h3{font-family:Cinzel,Georgia,serif;color:#C9A23A;margin:0;line-height:1.1;font-size:1.25em;letter-spacing:.02em}
.mzproj .pjsrc{color:#d9dde6;font-weight:700;font-size:.6em;margin:.15em 0 .6em;padding-bottom:.35em;border-bottom:2px solid #C9A23A}
.mzproj .mztext{font-size:1em;line-height:1.38;margin:0;max-width:none}
.mzproj .mzline{margin:0 0 .18em}
.mzproj .mzline sup{color:#C9A23A}
.mzproj .mzline.hid{background:rgba(255,255,255,.08);color:transparent}
.mzproj .mzline.hid sup{color:rgba(255,255,255,.45)}
.mzproj .pjbar{position:absolute;top:10px;right:12px;display:flex;gap:6px;flex-wrap:wrap;justify-content:flex-end;transition:opacity .3s}
.mzproj.idle .pjbar,.mzproj.idle .pjkeys{opacity:0;pointer-events:none}
.mzproj .pjbar button{background:rgba(255,255,255,.12);border:1px solid rgba(255,255,255,.3);color:#fff;min-height:34px;padding:4px 12px;font-size:14px}
.mzproj .pjbar button[aria-pressed=true]{background:#C9A23A;border-color:#C9A23A;color:#16264A}
.mzproj .pjkeys{position:absolute;bottom:8px;left:0;right:0;text-align:center;font-size:13px;color:rgba(255,255,255,.55);transition:opacity .3s}
.mzproj .pjcrest{position:absolute;left:12px;top:10px;width:40px;height:40px;opacity:.9}
@media print{header,nav,.mzlist,.mzbar,.mzback,.status,.mzhelp{display:none!important}.mz{display:block}.mzsheet{border:0}.mzline.hid{color:inherit;background:none}}`;
    document.head.appendChild(s);
  }

  function linesHtml(d, tl, k) {
    return (d[tl] || []).map((ln, i) => {
      const n = Array.isArray(ln) ? ln[0] : null;
      const txt = Array.isArray(ln) ? ln[1] : ln;
      const num = n != null ? `<sup>${esc(n)}</sup>` : '';
      if (st.mode === 'hide' && !shown.has(i)) {
        return `<span class="mzline hid" data-mz-line="${i}" role="button" tabindex="0" aria-label="${esc((n != null ? n + ': ' : '') + k.hideHelp)}">${num}${esc(txt)}</span>`;
      }
      if (st.mode === 'letters') return `<span class="mzline">${num}<span class="mzlet">${esc(firstLetters(txt))}</span></span>`;
      return `<span class="mzline">${num}${esc(txt)}</span>`;
    }).join('');
  }

  function sheet(d, lang) {
    const k = L[lang];
    const tl = textLang(d, lang);
    const both = has(d, 'es') && has(d, 'en');
    return `<button class="ghost mzback" data-mz-back>${esc(k.back)}</button>
<div class="mzsheet" lang="${tl}">
 <h3>${esc(pick(d.title, tl))}</h3>
 <div class="mzsrc">${esc(pick(d.source, tl))}</div>
 ${d.note ? `<div class="mznote">${esc(pick(d.note, tl))}</div>` : ''}
 <div class="mzbar">
  <button class="pri" data-mz-proj>▶ ${esc(k.project)}</button>
  <div class="mzseg" role="group">${MODES.map((m) => `<button data-mz-mode="${m}" aria-pressed="${st.mode === m}">${esc(k[m])}</button>`).join('')}</div>
  ${st.mode === 'hide' ? `<button class="sm" data-mz-all>${esc(k.showAll)}</button>` : ''}
  ${both ? `<button class="sm ghost" data-mz-swap>${esc(tl === 'es' ? k.toEn : k.toEs)}</button>` : ''}
  <button class="sm ghost" data-mz-copy>${esc(k.copy)}</button>
 </div>
 ${st.mode === 'hide' ? `<div class="mut small">${esc(k.hideHelp)}</div>` : ''}
 <p class="mztext">${linesHtml(d, tl, k)}</p>
</div>`;
  }

  /* ---------- projector ---------- */
  let pj = null; // { el, lang, idleT }
  function pjRender() {
    if (!pj) return;
    const k = L[pj.lang];
    const d = cur();
    const tl = textLang(d, pj.lang);
    const both = has(d, 'es') && has(d, 'en');
    pj.el.innerHTML = `
<svg class="pjcrest" aria-hidden="true" viewBox="0 0 64 64"><path d="M8,5 H56 V30 C56,46 45,55 32,60 C19,55 8,46 8,30 Z" fill="none" stroke="#C9A23A" stroke-width="3" stroke-linejoin="round"/></svg>
<div class="pjbar">
 ${MODES.map((m) => `<button data-mz-mode="${m}" aria-pressed="${st.mode === m}">${esc(k[m])}</button>`).join('')}
 ${both ? `<button data-mz-swap>${tl === 'es' ? 'EN' : 'ES'}</button>` : ''}
 <button data-mz-close aria-label="${esc(k.close)}">✕</button>
</div>
<div class="pj"><div class="pjin" lang="${tl}">
 <h3>${esc(pick(d.title, tl))}</h3>
 <div class="pjsrc">${esc(pick(d.source, tl))}</div>
 <p class="mztext">${linesHtml(d, tl, k)}</p>
</div></div>
<div class="pjkeys">${esc(k.keys)}</div>`;
    pjFit();
  }
  // The largest font size at which the whole text fits on the screen.
  function pjFit() {
    if (!pj) return;
    const box = pj.el.querySelector('.pj');
    const inner = pj.el.querySelector('.pjin');
    if (!box || !inner) return;
    let lo = 12, hi = 160;
    while (hi - lo > 1) {
      const mid = (lo + hi) >> 1;
      inner.style.fontSize = mid + 'px';
      if (inner.scrollHeight <= box.clientHeight && inner.scrollWidth <= box.clientWidth) lo = mid; else hi = mid;
    }
    inner.style.fontSize = lo + 'px';
  }
  function pjWake() {
    if (!pj) return;
    pj.el.classList.remove('idle');
    clearTimeout(pj.idleT);
    pj.idleT = setTimeout(() => pj && pj.el.classList.add('idle'), 2500);
  }
  function pjStep(dir) {
    const d = cur();
    const n = (d[textLang(d, pj.lang)] || []).length;
    if (st.mode === 'hide') {
      if (dir > 0 && shown.size < n) { for (let i = 0; i < n; i++) if (!shown.has(i)) { shown.add(i); break; } pjRender(); return; }
      if (dir < 0 && shown.size > 0) { shown.delete(Math.max(...shown)); pjRender(); return; }
    }
    const i = DOCS.indexOf(d) + dir;
    if (i < 0 || i >= DOCS.length) return;
    st.id = DOCS[i].id; shown = new Set(); keep(); pjRender();
  }
  function pjKey(e) {
    if (!pj) return;
    const key = e.key;
    if (key === 'Escape') { pjClose(); return; }
    if (['ArrowRight', 'ArrowDown', 'PageDown', ' ', 'Enter'].includes(key)) { e.preventDefault(); pjStep(1); return; }
    if (['ArrowLeft', 'ArrowUp', 'PageUp', 'Backspace'].includes(key)) { e.preventDefault(); pjStep(-1); return; }
    if (['1', '2', '3'].includes(key)) { st.mode = MODES[+key - 1]; shown = new Set(); keep(); pjRender(); return; }
    if (/^[lLiI]$/.test(key)) { st.swap = !st.swap; keep(); pjRender(); }
  }
  function pjOpen(lang) {
    if (pj) return;
    css();
    const el = document.createElement('div');
    el.className = 'mzproj';
    el.setAttribute('role', 'dialog');
    el.setAttribute('aria-modal', 'true');
    document.body.appendChild(el);
    pj = { el, lang, idleT: 0 };
    el.addEventListener('click', (e) => {
      pjWake();
      const b = e.target.closest('button');
      if (b) {
        if (b.dataset.mzMode) { st.mode = b.dataset.mzMode; shown = new Set(); keep(); pjRender(); }
        else if (b.hasAttribute('data-mz-swap')) { st.swap = !st.swap; keep(); pjRender(); }
        else if (b.hasAttribute('data-mz-close')) pjClose();
        return;
      }
      const ln = e.target.closest('[data-mz-line]');
      if (ln) { shown.add(+ln.dataset.mzLine); pjRender(); return; }
      if (st.mode === 'hide') pjStep(1);
    });
    el.addEventListener('mousemove', pjWake);
    addEventListener('keydown', pjKey, true);
    addEventListener('resize', pjFit);
    document.addEventListener('fullscreenchange', pjFsChange);
    pjRender();
    pjWake();
    if (el.requestFullscreen) el.requestFullscreen().catch(() => {});
    if (document.fonts && document.fonts.ready) document.fonts.ready.then(pjFit);
  }
  function pjFsChange() { if (pj && !document.fullscreenElement) pjClose(); }
  function pjClose() {
    if (!pj) return;
    const p = pj; pj = null;
    clearTimeout(p.idleT);
    removeEventListener('keydown', pjKey, true);
    removeEventListener('resize', pjFit);
    document.removeEventListener('fullscreenchange', pjFsChange);
    if (document.fullscreenElement && document.exitFullscreen) document.exitFullscreen().catch(() => {});
    p.el.remove();
    if (ctx && ctx.target.isConnected) window.ysaViews.memorize.render(ctx.target, ctx.c);
  }

  window.ysaViews = window.ysaViews || {};
  window.ysaViews.memorize = {
    docs: DOCS,
    label: (lang) => (L[lang] || L.es).tab,
    render(target, c) {
      css();
      ctx = { target, c };
      const lang = c.lang === 'en' ? 'en' : 'es';
      const k = L[lang];
      const d = cur();
      const list = DOCS.map((x) => `<button data-mz-doc="${esc(x.id)}" class="${x.id === d.id ? 'on' : ''}"><b>${esc(pick(x.title, lang))}</b><small>${esc(pick(x.source, lang))}</small></button>`).join('');
      target.innerHTML = `<div class="bar"><h2>${esc(k.title)}</h2></div>
<p class="mut mzhelp" style="margin:-6px 0 16px;max-width:70ch">${esc(k.help)}</p>
<div class="mz${picked ? ' sel' : ''}"><div class="mzlist"><div class="aglist">${list}</div></div><div>${sheet(d, lang)}</div></div>`;
      const again = () => this.render(target, c);
      target.onclick = (e) => {
        const b = e.target.closest('[data-mz-doc],[data-mz-mode],[data-mz-line],[data-mz-all],[data-mz-swap],[data-mz-back],[data-mz-copy],[data-mz-proj]');
        if (!b) return;
        if (b.dataset.mzDoc) { st.id = b.dataset.mzDoc; shown = new Set(); picked = true; keep(); again(); return; }
        if (b.dataset.mzMode) { st.mode = b.dataset.mzMode; shown = new Set(); keep(); again(); return; }
        if (b.dataset.mzLine !== undefined) { shown.add(+b.dataset.mzLine); again(); return; }
        if (b.hasAttribute('data-mz-all')) { st.mode = 'read'; shown = new Set(); keep(); again(); return; }
        if (b.hasAttribute('data-mz-swap')) { st.swap = !st.swap; keep(); again(); return; }
        if (b.hasAttribute('data-mz-back')) { picked = false; again(); return; }
        if (b.hasAttribute('data-mz-proj')) { pjOpen(lang); return; }
        if (b.hasAttribute('data-mz-copy')) {
          const tl = textLang(d, lang);
          const txt = (d[tl] || []).map((ln) => (Array.isArray(ln) ? ln[0] + ' ' + ln[1] : ln)).join('\n');
          const out = pick(d.title, tl) + '\n' + pick(d.source, tl) + '\n\n' + txt;
          if (navigator.clipboard) navigator.clipboard.writeText(out).then(() => c.toast(k.copied), () => {});
        }
      };
      target.onkeydown = (e) => {
        const b = e.target.closest && e.target.closest('[data-mz-line]');
        if (b && (e.key === 'Enter' || e.key === ' ')) { e.preventDefault(); shown.add(+b.dataset.mzLine); again(); const n = target.querySelector('[data-mz-line]'); if (n) n.focus(); }
      };
    },
  };
})();
