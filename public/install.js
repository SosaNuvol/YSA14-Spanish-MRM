// "Instalar app" button in the header of /app (public/index.html calls window.ysaInstall.render(lang) on each render).
//
// Shown when the app is not already open as an installed app:
//   Chrome, Edge: the browser's own install prompt (beforeinstallprompt), one tap, when the browser offers it.
//   Android: always. Chrome on Android only fires beforeinstallprompt after the person has tapped the page and stayed
//     a while, and Samsung Internet, Firefox and in-app browsers (Facebook, Instagram) never do; without the prompt
//     the button shows the menu steps for Chrome and Samsung Internet instead.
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
      aTitle: 'Instalar en tu Android',
      aChrome: 'En <b>Chrome</b>: toca el menú <b>⋮</b> (arriba a la derecha) y elige <b>Instalar app</b> o <b>Agregar a la pantalla principal</b>, luego <b>Instalar</b>.',
      aSamsung: 'En <b>Samsung Internet</b>: toca el menú <b>≡</b> (abajo), elige <b>Agregar página a</b> y luego <b>Pantalla de inicio</b>.',
      aInApp: 'Si abriste el enlace desde otra app (Facebook, Instagram…), primero ábrelo en Chrome: menú <b>⋮</b> → <b>Abrir en Chrome</b>.',
      aAfter: 'Abre <b>YSA 14</b> desde tu pantalla de inicio e inicia sesión una vez.',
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
      aTitle: 'Install on your Android',
      aChrome: 'In <b>Chrome</b>: tap the <b>⋮</b> menu (top right) and choose <b>Install app</b> or <b>Add to Home screen</b>, then <b>Install</b>.',
      aSamsung: 'In <b>Samsung Internet</b>: tap the <b>≡</b> menu (bottom), choose <b>Add page to</b>, then <b>Home screen</b>.',
      aInApp: 'If you opened the link from another app (Facebook, Instagram…), open it in Chrome first: <b>⋮</b> menu → <b>Open in Chrome</b>.',
      aAfter: 'Open <b>YSA 14</b> from your home screen and sign in once.',
    },
  };

  const standalone = () =>
    window.matchMedia('(display-mode: standalone)').matches || window.navigator.standalone === true;
  const ios = /iphone|ipad|ipod/i.test(navigator.userAgent) ||
    (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
  const android = /android/i.test(navigator.userAgent);
  const samsung = /SamsungBrowser/i.test(navigator.userAgent);
  const inApp = /; wv\)|FBAN|FBAV|Instagram|Line\//i.test(navigator.userAgent);

  let prompt = null;
  let lang = 'es';

  const api = {
    render(l) {
      lang = TXT[l] ? l : 'es';
      const top = document.querySelector('header .top');
      if (!top) return;
      let btn = document.getElementById('install-app');
      const show = !standalone() && (prompt || ios || android);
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
    if (android) androidHelp(); else iosHelp();
  }

  // The menu steps for Android browsers that did not offer the prompt.
  function androidHelp() {
    const t = TXT[lang];
    const steps = inApp ? [t.aInApp, t.aChrome] : samsung ? [t.aSamsung] : [t.aChrome, t.aSamsung];
    showSteps(t.aTitle, steps.concat(t.aAfter));
  }

  // The steps for Safari, in the page's own dialog (#ov / #dlg in index.html).
  function iosHelp() {
    const t = TXT[lang];
    showSteps(t.title, t.steps);
  }

  function showSteps(title, steps) {
    const ov = document.getElementById('ov');
    const dlg = document.getElementById('dlg');
    if (!ov || !dlg) return;
    const t = TXT[lang];
    dlg.innerHTML =
      `<div id="install-ios"><h3>${title}</h3><ol>${steps.map((s) => `<li>${s}</li>`).join('')}</ol>` +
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
