// "Instalar app" button in the header of /app (public/index.html calls window.ysaInstall.render(lang) on each render).
//
// Shown only when the app can be installed and is not already open as an installed app:
//   Chrome, Edge, Android: the browser's own install prompt (beforeinstallprompt), one tap.
//   iPhone and iPad (Safari has no prompt): a short dialog with the Share → "Agregar a pantalla de inicio" steps.
// Once installed, or when opened from the home screen, the button goes away.
(() => {
  const TXT = {
    es: {
      btn: 'Instalar app',
      title: 'Instalar en tu iPhone',
      steps: [
        'Abre esta página en <b>Safari</b>.',
        'Toca el botón <b>Compartir</b> (el cuadro con la flecha hacia arriba).',
        'Elige <b>Agregar a pantalla de inicio</b> y luego <b>Agregar</b>.',
        'Abre <b>YSA 14</b> desde tu pantalla de inicio e inicia sesión una vez.',
      ],
      ok: 'Entendido',
    },
    en: {
      btn: 'Install app',
      title: 'Install on your iPhone',
      steps: [
        'Open this page in <b>Safari</b>.',
        'Tap the <b>Share</b> button (the square with the up arrow).',
        'Choose <b>Add to Home Screen</b>, then <b>Add</b>.',
        'Open <b>YSA 14</b> from your home screen and sign in once.',
      ],
      ok: 'Got it',
    },
  };

  const standalone = () =>
    window.matchMedia('(display-mode: standalone)').matches || window.navigator.standalone === true;
  const ios = /iphone|ipad|ipod/i.test(navigator.userAgent) ||
    (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);

  let prompt = null;
  let lang = 'es';

  const api = {
    render(l) {
      lang = TXT[l] ? l : 'es';
      const top = document.querySelector('header .top');
      if (!top) return;
      let btn = document.getElementById('install-app');
      const show = !standalone() && (prompt || ios);
      if (!show) { if (btn) btn.remove(); return; }
      if (!btn) {
        if (!document.getElementById('install-style')) {
          const style = document.createElement('style');
          style.id = 'install-style';
          style.textContent =
            '#install-app{background:var(--gold);color:var(--blue);border:0;border-radius:8px;padding:6px 12px;min-height:34px;font-weight:700;white-space:nowrap;cursor:pointer}' +
            '#install-app:focus-visible{outline:2px solid #fff;outline-offset:2px}' +
            '#install-ios ol{margin:8px 0 4px;padding-left:22px}#install-ios li{margin:6px 0}';
          document.head.appendChild(style);
        }
        btn = document.createElement('button');
        btn.id = 'install-app';
        btn.type = 'button';
        btn.addEventListener('click', install);
        top.insertBefore(btn, top.querySelector('.lang'));
      }
      btn.textContent = '⤓ ' + TXT[lang].btn;
    },
  };
  window.ysaInstall = api;

  async function install() {
    if (prompt) {
      const p = prompt;
      prompt = null;
      p.prompt();
      try { await p.userChoice; } catch (_) {}
      api.render(lang);
      return;
    }
    iosHelp();
  }

  // The steps for Safari, in the page's own dialog (#ov / #dlg in index.html).
  function iosHelp() {
    const ov = document.getElementById('ov');
    const dlg = document.getElementById('dlg');
    if (!ov || !dlg) return;
    const t = TXT[lang];
    dlg.innerHTML =
      `<div id="install-ios"><h3>${t.title}</h3><ol>${t.steps.map((s) => `<li>${s}</li>`).join('')}</ol>` +
      `<div class="row"><span class="sp"></span><button class="pri" data-act="close">${t.ok}</button></div></div>`;
    ov.classList.add('show');
    dlg.querySelector('button').focus();
  }

  window.addEventListener('beforeinstallprompt', (e) => {
    e.preventDefault(); // our button instead of the browser's mini banner
    prompt = e;
    api.render(lang);
  });
  window.addEventListener('appinstalled', () => { prompt = null; api.render(lang); });
})();
