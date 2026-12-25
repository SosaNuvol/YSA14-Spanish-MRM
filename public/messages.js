// Bishopric messages (view "messages"). index.html shows it through window.ysaViews: { label(lang), render(el, { lang, esc, toast }) }.
//
// The bishopric (SuperAdmin) writes messages to the whole ward (a Christmas message, an Easter message, a thought for
// the week) in Markdown, with a toolbar for headings, bold, lists, links and emoji, and a preview of how it looks in the
// app and in WhatsApp. A draft is only theirs; a published message is read by everyone signed in (this tab) and by
// anyone with its link (/mensaje/{key}, no sign-in), which WhatsApp and text messages show as a preview card with the
// ward's crest, the message's title and "Mensaje del obispado".
//
// Sending: nothing is sent from the server. WhatsApp gets the whole message (WhatsApp's own *bold* and _italics_,
// headings as bold lines) through the phone's share sheet (the bishopric picks the ward's groups) or wa.me. A text
// message gets one short line with the link, since texting services charge per 160 characters (70 with accents). Email
// opens the bishopric's mail app with every member's email in BCC. Each one records how it was sent; sending a draft
// publishes it first, so its link works. Markdown is rendered by markdown.js, which escapes everything.
(function () {
  const L = {
    es: {
      tab: 'Mensajes',
      heading: 'Mensajes del obispado',
      add: '+ Mensaje',
      intro: 'Mensajes del obispado para todo el barrio. Los publicados los ven todos en la app y en su enlace.',
      none: 'Todavía no hay mensajes.',
      noneBishopric: 'Todavía no hay mensajes. Escribe el primero con + Mensaje.',
      loadErr: 'No se pudieron cargar los mensajes.',
      draft: 'Borrador',
      published: 'Publicado',
      sentVia: 'Enviado por',
      channels: { whatsapp: 'WhatsApp', sms: 'mensaje de texto', email: 'correo' },
      back: '‹ Mensajes',
      read: 'Leer',
      edit: 'Editar',
      del: 'Eliminar',
      delSure: '¿Eliminar este mensaje? Su enlace dejará de funcionar.',
      deleted: 'Mensaje eliminado',
      sign: 'El obispado del Barrio YSA 14',
      newTitle: 'Nuevo mensaje',
      editTitle: 'Editar mensaje',
      title: 'Título',
      titlePh: 'Mensaje de Navidad',
      titleHelp: 'Es lo que se ve en la tarjeta del enlace en WhatsApp.',
      body: 'Mensaje',
      bodyHelp: 'Usa los botones o escribe Markdown: # Título 1, ## Título 2, ### Título 3, **negritas**, *cursivas*, - listas, > citas, [texto](https://…). Los emoji del teclado también sirven.',
      signature: 'Firma',
      signaturePh: 'El obispado del Barrio YSA 14',
      write: 'Escribir',
      preview: 'Vista previa',
      inApp: 'En la app',
      inWa: 'En WhatsApp',
      tools: {
        h1: ['T1', 'Título 1'],
        h2: ['T2', 'Título 2'],
        h3: ['T3', 'Título 3'],
        b: ['B', 'Negritas'],
        i: ['I', 'Cursivas'],
        ul: ['• Lista', 'Lista con viñetas'],
        ol: ['1. Lista', 'Lista numerada'],
        q: ['❝ Cita', 'Cita (una escritura, un discurso)'],
        link: ['🔗 Enlace', 'Enlace'],
        hr: ['— Línea', 'Línea separadora'],
        emoji: ['😊 Emoji', 'Agregar un emoji'],
      },
      linkText: 'texto del enlace',
      bold: 'negritas',
      italic: 'cursivas',
      heading1: 'Título',
      item: 'elemento',
      saveDraft: 'Guardar borrador',
      publish: 'Publicar',
      save: 'Guardar',
      unpublish: 'Volver a borrador',
      unpublishHelp: 'Deja de verse en la app y su enlace deja de funcionar hasta que lo publiques otra vez.',
      cancel: 'Cancelar',
      close: 'Cerrar',
      saved: 'Guardado',
      publishedToast: 'Publicado: el barrio ya lo puede leer',
      err: 'No se pudo guardar',
      needTitle: 'El mensaje necesita un título y un texto.',
      leave: 'Tienes cambios sin guardar. ¿Salir sin guardarlos?',
      send: 'Enviar',
      sendHelp: 'Se abre tu WhatsApp, tus mensajes o tu correo con el mensaje listo; tú eliges a quién y lo envías. Nada se envía solo.',
      sendDraft: 'Este mensaje es un borrador. Al enviarlo se publica, para que su enlace funcione.',
      publishContinue: 'Publicar y continuar',
      wa: 'WhatsApp',
      waHelp: 'Va el mensaje completo, con sus negritas y cursivas, y el enlace al final. En el teléfono eliges los grupos del barrio.',
      waOpen: 'Abrir WhatsApp',
      waCopy: 'Copiar el texto para WhatsApp',
      sms: 'Mensaje de texto',
      smsHelp: 'Va una línea corta con el enlace: los mensajes de texto largos cuestan más (cada 160 letras, o 70 con acentos, es un mensaje aparte para cada persona).',
      smsOpen: 'Abrir Mensajes',
      smsCopyNums: (n) => `Copiar los ${n} números`,
      email: 'Correo',
      emailHelp: (n) => `Se abre tu correo con el mensaje completo y los ${n} correos de los miembros en copia oculta (CCO), para que nadie vea los correos de los demás.`,
      emailOpen: 'Abrir correo',
      emailCopy: (n) => `Copiar los ${n} correos`,
      emailLong: 'Si tu correo corta el mensaje o la lista, usa los botones de copiar y pégalos.',
      copyText: 'Copiar el texto',
      copied: 'Copiado',
      noRecipients: 'No hay miembros con ese dato en Miembros.',
      link: 'Enlace',
      linkHelp: 'Cualquiera con el enlace lo puede leer, sin iniciar sesión. Al pegarlo en WhatsApp se ve una tarjeta con el escudo, el título y «Mensaje del obispado».',
      copyLink: 'Copiar enlace',
      openLink: 'Abrir',
      shareLink: 'Compartir',
      newLink: 'Nuevo enlace',
      newLinkSure: '¿Hacer un enlace nuevo? El enlace anterior dejará de funcionar.',
      newLinkDone: 'Enlace nuevo listo',
      readIt: 'Léelo aquí',
      smsLine: (title) => `${title}: mensaje del obispado del Barrio YSA 14`,
      emoji: 'Emoji',
      emojiHelp: 'También puedes usar los emoji del teclado de tu teléfono.',
      kick: 'Mensaje del obispado',
      kickBishop: 'Mensaje del obispo',
      langEs: 'Español',
      langEn: 'English',
      langBoth: 'Los dos',
      enHelp: 'El español es obligatorio. El inglés es opcional: si lo escribes, quien usa la app en inglés lo lee en inglés, y la página del enlace tiene un botón para cambiar de idioma.',
      needEn: 'La versión en inglés necesita un título y un texto, o déjala vacía.',
      sendLang: 'Idioma',
      sendLangHelp: 'WhatsApp y el correo llevan el mensaje en el idioma que elijas; con «Los dos» va primero en español y después en inglés.',
    },
    en: {
      tab: 'Messages',
      heading: 'Bishopric messages',
      add: '+ Message',
      intro: 'Messages from the bishopric to the whole ward. Published ones are read by everyone in the app and at their link.',
      none: 'No messages yet.',
      noneBishopric: 'No messages yet. Write the first one with + Message.',
      loadErr: 'The messages could not be loaded.',
      draft: 'Draft',
      published: 'Published',
      sentVia: 'Sent by',
      channels: { whatsapp: 'WhatsApp', sms: 'text message', email: 'email' },
      back: '‹ Messages',
      read: 'Read',
      edit: 'Edit',
      del: 'Delete',
      delSure: 'Delete this message? Its link will stop working.',
      deleted: 'Message deleted',
      sign: 'The YSA 14th Ward bishopric',
      newTitle: 'New message',
      editTitle: 'Edit message',
      title: 'Title',
      titlePh: 'Christmas message',
      titleHelp: 'This is what the link card shows in WhatsApp.',
      body: 'Message',
      bodyHelp: 'Use the buttons or type Markdown: # Heading 1, ## Heading 2, ### Heading 3, **bold**, *italics*, - lists, > quotes, [text](https://…). Keyboard emoji work too.',
      signature: 'Signature',
      signaturePh: 'El obispado del Barrio YSA 14',
      write: 'Write',
      preview: 'Preview',
      inApp: 'In the app',
      inWa: 'In WhatsApp',
      tools: {
        h1: ['H1', 'Heading 1'],
        h2: ['H2', 'Heading 2'],
        h3: ['H3', 'Heading 3'],
        b: ['B', 'Bold'],
        i: ['I', 'Italics'],
        ul: ['• List', 'Bulleted list'],
        ol: ['1. List', 'Numbered list'],
        q: ['❝ Quote', 'Quote (a scripture, a talk)'],
        link: ['🔗 Link', 'Link'],
        hr: ['— Line', 'Divider'],
        emoji: ['😊 Emoji', 'Add an emoji'],
      },
      linkText: 'link text',
      bold: 'bold',
      italic: 'italics',
      heading1: 'Heading',
      item: 'item',
      saveDraft: 'Save draft',
      publish: 'Publish',
      save: 'Save',
      unpublish: 'Back to draft',
      unpublishHelp: 'It stops showing in the app and its link stops working until you publish it again.',
      cancel: 'Cancel',
      close: 'Close',
      saved: 'Saved',
      publishedToast: 'Published: the ward can read it now',
      err: 'Could not save',
      needTitle: 'The message needs a title and some text.',
      leave: 'You have unsaved changes. Leave without saving them?',
      send: 'Send',
      sendHelp: 'Your WhatsApp, Messages or mail app opens with the message ready; you choose who gets it and send it. Nothing is sent by itself.',
      sendDraft: 'This message is a draft. Sending it publishes it, so its link works.',
      publishContinue: 'Publish and continue',
      wa: 'WhatsApp',
      waHelp: 'The whole message goes, with its bold and italics, and the link at the end. On a phone you pick the ward groups.',
      waOpen: 'Open WhatsApp',
      waCopy: 'Copy the text for WhatsApp',
      sms: 'Text message',
      smsHelp: 'One short line with the link goes: long texts cost more (every 160 letters, or 70 with accents, is a separate message for each person).',
      smsOpen: 'Open Messages',
      smsCopyNums: (n) => `Copy the ${n} numbers`,
      email: 'Email',
      emailHelp: (n) => `Your mail app opens with the whole message and the members' ${n} emails in BCC, so nobody sees the others' emails.`,
      emailOpen: 'Open email',
      emailCopy: (n) => `Copy the ${n} emails`,
      emailLong: 'If your mail app cuts the message or the list, use the copy buttons and paste them.',
      copyText: 'Copy the text',
      copied: 'Copied',
      noRecipients: 'No members have that in Members.',
      link: 'Link',
      linkHelp: 'Anyone with the link can read it, without signing in. Pasted in WhatsApp, it shows a card with the crest, the title and "Mensaje del obispado".',
      copyLink: 'Copy link',
      openLink: 'Open',
      shareLink: 'Share',
      newLink: 'New link',
      newLinkSure: 'Make a new link? The old link will stop working.',
      newLinkDone: 'New link ready',
      readIt: 'Read it here',
      smsLine: (title) => `${title}: a message from the YSA 14th Ward bishopric`,
      emoji: 'Emoji',
      emojiHelp: 'You can also use your phone keyboard\'s emoji.',
      kick: 'Message from the bishopric',
      kickBishop: 'Message from the bishop',
      langEs: 'Español',
      langEn: 'English',
      langBoth: 'Both',
      enHelp: 'Spanish is required. English is optional: if you write it, members who use the app in English read it in English, and the link\'s page has a button to switch languages.',
      needEn: 'The English version needs a title and some text, or leave it empty.',
      sendLang: 'Language',
      sendLangHelp: 'WhatsApp and email carry the message in the language you pick; with "Both" it goes in Spanish first, then in English.',
    },
  };

  // Emoji for ward messages: holidays, faith, gratitude, the temple and activities. Any other emoji can be typed.
  const EMOJI = ['🎄', '⭐', '🌟', '✨', '🕯️', '🎁', '🔔', '❄️', '🐣', '🌷', '🌸', '🌅', '☀️', '🕊️', '🙏', '📖', '💛', '❤️', '🤍', '🙌', '🤗', '😊', '👏', '🎉', '🎶', '⛪', '🏛️', '👨‍👩‍👧', '🍂', '🦃', '🌎', '📅', '📍', '👉', '✅', '💪'];

  let el = null;
  let ctx = null;
  let api = null;
  let list = null; // the messages, or null before the first load
  let loadErr = false;
  let loadedAt = 0;
  // What the page shows: { mode: 'list' } | { mode: 'read', id } | { mode: 'edit', doc, dirty, pane, look }
  let state = { mode: 'list' };

  const lang = () => (ctx && ctx.lang) || 'es';
  const tx = () => L[lang()] || L.es;
  const esc = (v) => window.ysaMd.esc(v);
  const md = () => window.ysaMd;
  // The link; the English one opens the public page in English.
  const linkOf = (m, l) => (m && m.shareKey ? `${location.origin}/mensaje/${m.shareKey}${l === 'en' ? '?lang=en' : ''}` : '');
  // A message can have an English version (titleEn, bodyEn, both or neither); title and body are the Spanish one.
  const hasEn = (m) => !!(m && m.titleEn && m.bodyEn);
  // One language's version: English only when the message has it.
  const ver = (m, l) => (l === 'en' && hasEn(m) ? { l: 'en', title: m.titleEn, body: m.bodyEn } : { l: 'es', title: m.title, body: m.body });
  const byId = (id) => (list || []).find((m) => m.id === id || m.shareKey === id);
  const canWrite = () => !!(api && api.canWrite);

  function newId() {
    const g = crypto.randomUUID();
    return 'YSBM:P' + String(Math.abs(parseInt(g.slice(0, 8), 16) | 0) % 1000).padStart(3, '0') + ':' + g;
  }

  function fmtDate(ms) {
    if (!ms) return '';
    return new Date(ms).toLocaleDateString(lang() === 'es' ? 'es' : 'en-US', { day: 'numeric', month: 'long', year: 'numeric' });
  }

  // ------------------------------------------------------------------------------------------------- the texts

  const signature = (m, l) => (m.signature || '').trim() || (l === 'en' ? L.en.sign : L.es.sign);
  // The heading above the title follows the signature: signed by the bishop ("El Obispo", "Bishop Sosa"), it reads
  // "Mensaje del obispo"; otherwise "Mensaje del obispado". The link's page and preview card do the same (src/worker.js).
  const fromBishop = (m) => {
    const sig = (m.signature || '').trim();
    return /\b(obispo|bishop)\b/i.test(sig) && !/obispado|bishopric/i.test(sig);
  };
  const kick = (m, l) => L[l][fromBishop(m) ? 'kickBishop' : 'kick'];

  // The texts that are sent, in l: 'es', 'en' or 'both' (Spanish first, then English, with one link at the end).
  // Without an English version every choice is the Spanish one.
  const sendLang = (m, l) => (hasEn(m) && (l === 'en' || l === 'both') ? l : 'es');
  const readLine = (l) => (l === 'both' ? `${L.es.readIt} / ${L.en.readIt}` : L[l].readIt);
  const SPLIT = '— — —';

  // WhatsApp: the whole message in WhatsApp's formatting, signed, with the link (which shows the preview card).
  function waOne(m, l) {
    const v = ver(m, l);
    return [`*${v.title}*`, '', md().whatsapp(v.body).trim(), '', `— ${signature(m, v.l)}`].join('\n');
  }
  function waText(m, lang0) {
    const l = sendLang(m, lang0);
    const parts = l === 'both' ? [waOne(m, 'es'), '', SPLIT, '', waOne(m, 'en')] : [waOne(m, l)];
    const link = linkOf(m, l === 'en' ? 'en' : 'es');
    if (link) parts.push('', `${readLine(l)}: ${link}`);
    return parts.join('\n');
  }

  // A text message: one short line and the link.
  function smsText(m, lang0) {
    const l = sendLang(m, lang0);
    const line = l === 'both' ? `${m.title} / ${m.titleEn}: mensaje del obispado · a message from the bishopric` : L[l].smsLine(ver(m, l).title);
    const who = fromBishop(m) ? line.replace(/obispado/g, 'obispo').replace(/bishopric/g, 'bishop') : line;
    return `${who} ${linkOf(m, l === 'en' ? 'en' : 'es')}`.trim();
  }

  // Email: readable plain text (mail apps take plain text from a mailto: link), signed, with the link.
  function emailOne(m, l) {
    const v = ver(m, l);
    return [md().text(v.body).trim(), '', `— ${signature(m, v.l)}`].join('\n');
  }
  function emailText(m, lang0) {
    const l = sendLang(m, lang0);
    const parts = l === 'both' ? [emailOne(m, 'es'), '', SPLIT, '', m.titleEn.toUpperCase(), '', emailOne(m, 'en')] : [emailOne(m, l)];
    const link = linkOf(m, l === 'en' ? 'en' : 'es');
    if (link) parts.push('', `${readLine(l)}: ${link}`);
    return parts.join('\n');
  }
  function emailSubject(m, lang0) {
    const l = sendLang(m, lang0);
    return l === 'both' ? `${m.title} / ${m.titleEn}` : ver(m, l).title;
  }

  // ------------------------------------------------------------------------------------------------- styles

  function css() {
    if (document.getElementById('bm-css')) return;
    const s = document.createElement('style');
    s.id = 'bm-css';
    s.textContent = `
.bmintro{color:var(--mut);margin:-8px 0 14px;font-size:15px}
.bmlist{display:grid;gap:12px;grid-template-columns:repeat(auto-fill,minmax(280px,1fr))}
.bmcard{display:flex;flex-direction:column;gap:6px;text-align:start;width:100%;font-weight:400;padding:14px 16px;border:1px solid var(--line);border-radius:12px;background:var(--card);cursor:pointer;min-height:0}
.bmcard:hover{border-color:var(--blue2)}
.bmcard b{font-size:17px;line-height:1.25}
.bmcard .pv{color:var(--mut);font-size:14px;display:-webkit-box;-webkit-line-clamp:3;-webkit-box-orient:vertical;overflow:hidden}
.bmmeta{display:flex;gap:6px;flex-wrap:wrap;align-items:center;font-size:13px;color:var(--mut)}
.bmtag{display:inline-block;font-size:12px;font-weight:700;padding:1px 8px;border-radius:99px}
.bmtag.draft{background:#fde7c7;color:#7a4b00}.bmtag.published{background:#d8f0e0;color:#1d5c36}.bmtag.langs{background:var(--col);color:var(--mut)}
.bmlangs{display:flex;gap:10px;align-items:center;flex-wrap:wrap;margin:0 0 12px}
.bmlangs .bmhelp{flex:1;min-width:220px;margin:0}
.bmread{max-width:760px;margin:0 auto}
.bmpaper{border:1px solid var(--line);border-radius:14px;background:var(--card);padding:clamp(18px,4vw,40px)}
.bmpaper .kick{font-family:Cinzel,serif;color:var(--acc);font-size:13px;letter-spacing:.08em;text-transform:uppercase}
.bmpaper h1{font-size:clamp(26px,5vw,36px);line-height:1.15;margin:4px 0 6px;color:var(--blue2)}
.bmpaper .when{color:var(--mut);font-size:14px;margin-bottom:18px}
.bmmd{font-size:17px;line-height:1.65;overflow-wrap:anywhere}
.bmmd>:first-child{margin-top:0}.bmmd p{margin:0 0 14px}
.bmmd h2{font-size:clamp(21px,4vw,26px);line-height:1.2;margin:24px 0 8px;color:var(--blue2)}
.bmmd h3{font-size:clamp(19px,3.4vw,21px);line-height:1.25;margin:20px 0 6px;color:var(--blue2)}
.bmmd h4{font-size:18px;margin:16px 0 4px}
.bmmd ul,.bmmd ol{margin:0 0 14px;padding-left:24px}.bmmd li{margin:3px 0}
.bmmd blockquote{margin:0 0 14px;padding:6px 16px;border-left:4px solid var(--acc);background:var(--col);border-radius:0 8px 8px 0;font-style:italic}
.bmmd blockquote p{margin:6px 0}
.bmmd hr{border:0;border-top:1px solid var(--line);margin:20px 0}
.bmmd a{color:var(--blue2);text-decoration:underline}
.bmmd code{background:var(--col);padding:1px 5px;border-radius:4px;font-size:.9em}
.bmsig{margin-top:22px;font-style:italic;color:var(--mut)}
.bmacts{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin:14px 0}
.bmacts .sp{flex:1}
.bmlink{display:flex;gap:8px;align-items:center;flex-wrap:wrap;background:var(--col);border-radius:10px;padding:10px 12px;margin:12px 0;font-size:14px}
.bmlink code{flex:1;min-width:200px;overflow-wrap:anywhere;font-size:13px}
.bmhelp{font-size:13px;color:var(--mut);margin-top:4px;font-weight:400}
.bmed{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr);gap:16px;align-items:start}
.bmtools{display:flex;gap:4px;flex-wrap:wrap;margin:6px 0;position:relative}
.bmtools button{min-height:34px;padding:3px 10px;font-size:14px}
.bmtools button.b{font-weight:800}.bmtools button.i{font-style:italic;font-family:Georgia,serif}
.bmemoji{position:absolute;top:40px;left:0;z-index:5;background:var(--bg);border:1px solid var(--line);border-radius:12px;padding:8px;box-shadow:0 10px 30px rgba(0,0,0,.2);width:min(340px,92vw)}
.bmemoji .g{display:grid;grid-template-columns:repeat(9,1fr);gap:2px}
.bmemoji .g button{font-size:22px;min-height:36px;padding:0;border:0;background:none}
.bmemoji .g button:hover{background:var(--col)}
textarea#bm-body{min-height:340px;font-family:ui-monospace,SFMono-Regular,Menlo,monospace;font-size:15px;line-height:1.5}
.bmpane{display:none;gap:6px;margin:0 0 8px}
.bmprev{border:1px solid var(--line);border-radius:12px;background:var(--card);padding:16px 18px;max-height:70vh;overflow:auto}
.bmprevhead{display:flex;gap:8px;align-items:center;margin-bottom:8px}
.bmprevhead .sp{flex:1}
.bmseg{display:inline-flex;border:1px solid var(--line);border-radius:8px;overflow:hidden}
.bmseg button{border:0;border-radius:0;min-height:32px;padding:3px 12px;background:var(--card);font-size:14px}
.bmseg button.on{background:var(--blue);color:#fff}
.bmwa{background:#efeae2;border-radius:12px;padding:12px}
.bmwa .bub{background:#fff;color:#111b21;border-radius:8px;padding:8px 10px;white-space:pre-wrap;overflow-wrap:anywhere;font:15px/1.4 system-ui,sans-serif;box-shadow:0 1px 1px rgba(0,0,0,.1)}
.bmwa .bub blockquote{margin:2px 0;border-left:3px solid #25D366;padding-left:8px;color:#54656f}
.bmsend{display:grid;gap:12px}
.bmch{border:1px solid var(--line);border-radius:12px;padding:12px 14px}
.bmch h4{margin:0 0 4px;font-size:17px}
.bmch .row2{display:flex;gap:8px;flex-wrap:wrap;margin-top:8px}
.bmch .pre{white-space:pre-wrap;background:var(--col);border-radius:8px;padding:8px 10px;font-size:14px;margin-top:8px;overflow-wrap:anywhere}
.bmwarn{background:#fde7c7;color:#7a4b00;border-radius:8px;padding:10px 12px;font-size:14px;margin-bottom:10px}
a.bmbtn{display:inline-flex;align-items:center;min-height:36px;padding:4px 14px;border-radius:8px;border:1px solid var(--line);background:var(--card);color:inherit;font-weight:700;font-size:14px;text-decoration:none}
a.bmbtn.wa{background:#25D366;border-color:#25D366;color:#0b3d1f}
a.bmbtn.pri{background:var(--acc);border-color:var(--acc);color:var(--acc-ink)}
@media(max-width:860px){.bmed{grid-template-columns:1fr}.bmpane{display:flex}.bmed[data-pane=write] .bmprevcol{display:none}.bmed[data-pane=preview] .bmwritecol{display:none}}
@media print{header,nav,.bmacts,.bmlink,#status{display:none!important}.bmpaper{border:0;padding:0}}
`;
    document.head.appendChild(s);
  }

  // ------------------------------------------------------------------------------------------------- data

  async function load() {
    try {
      api = api || (await window.claude.use('messages'));
      if (!api) throw new Error('unavailable');
      list = await api.list();
      loadErr = false;
      loadedAt = Date.now();
    } catch (_) {
      list = list || [];
      loadErr = true;
    }
    if (state.mode !== 'edit') draw();
  }

  // ------------------------------------------------------------------------------------------------- the page

  function draw() {
    if (!el || !el.isConnected) return;
    if (state.mode === 'edit') return drawEditor();
    if (state.mode === 'read') {
      const m = byId(state.id);
      if (m) return drawRead(m);
      if (list === null) {
        el.innerHTML = '';
        return;
      }
      state = { mode: 'list' };
    }
    drawList();
  }

  function sentLine(m) {
    if (!m.sentVia) return '';
    const k = tx();
    const via = m.sentVia.split(',').map((c) => k.channels[c] || c).join(', ');
    return `<span>· ${esc(k.sentVia)} ${esc(via)}${m.sent ? ' · ' + esc(fmtDate(m.sent)) : ''}</span>`;
  }

  function drawList() {
    const k = tx();
    const rows = list || [];
    let body;
    if (list === null) body = '';
    else if (loadErr && !rows.length) body = `<div class="empty">${esc(k.loadErr)}</div>`;
    else if (!rows.length) body = `<div class="empty">${esc(canWrite() ? k.noneBishopric : k.none)}</div>`;
    else
      body = `<div class="bmlist">${rows
        .map(
          (m) => {
            const v = ver(m, lang());
            return `<button class="bmcard" data-bm="open" data-id="${esc(m.id)}">
  <span class="bmmeta">${canWrite() ? `<span class="bmtag ${m.status === 'published' ? 'published' : 'draft'}">${esc(m.status === 'published' ? k.published : k.draft)}</span>` : ''}${hasEn(m) ? '<span class="bmtag langs">ES · EN</span>' : ''}<span>${esc(fmtDate(m.published || m.updated))}</span>${canWrite() ? sentLine(m) : ''}</span>
  <b>${esc(v.title)}</b>
  <span class="pv">${esc(md().plain(v.body).slice(0, 300))}</span>
</button>`;
          },
        )
        .join('')}</div>`;
    el.innerHTML = `<div class="bar"><h2>${esc(k.heading)}</h2>${canWrite() ? `<button class="pri" data-bm="new">${esc(k.add)}</button>` : ''}</div>
<p class="bmintro">${esc(k.intro)}</p>
${body}`;
  }

  // The language a message is read in: the one picked on its switch, else the app's (English only if it has it).
  const readLang = (m) => (hasEn(m) ? state.readLang || (lang() === 'en' ? 'en' : 'es') : 'es');

  function langSwitch(action, cur, both) {
    const k = tx();
    const opts = [['es', k.langEs], ['en', k.langEn]].concat(both ? [['both', k.langBoth]] : []);
    return `<span class="bmseg">${opts.map(([v, t]) => `<button type="button" data-bm="${action}" data-v="${v}" class="${cur === v ? 'on' : ''}">${esc(t)}</button>`).join('')}</span>`;
  }

  function drawRead(m) {
    const k = tx();
    const rl = readLang(m);
    const v = ver(m, rl);
    const link = linkOf(m, rl);
    const bishopric = canWrite();
    el.innerHTML = `<div class="bmread">
<div class="bmacts"><button class="sm" data-bm="back">${esc(k.back)}</button><span class="sp"></span>
${bishopric ? `<button class="sm" data-bm="edit">${esc(k.edit)}</button><button class="sm pri" data-bm="send">${esc(k.send)}</button>` : ''}
${!bishopric && link ? `<button class="sm" data-bm="share">${esc(k.shareLink)}</button>` : ''}</div>
${bishopric ? `<div class="bmmeta" style="margin-bottom:8px"><span class="bmtag ${m.status === 'published' ? 'published' : 'draft'}">${esc(m.status === 'published' ? k.published : k.draft)}</span>${sentLine(m)}</div>` : ''}
${hasEn(m) ? `<div class="bmlangs">${langSwitch('readlang', rl)}</div>` : ''}
<article class="bmpaper" lang="${rl}">
  <div class="kick">${esc(kick(m, rl))}</div>
  <h1>${esc(v.title)}</h1>
  <div class="when">${esc(fmtDate(m.published || m.updated))}</div>
  <div class="bmmd">${md().html(v.body, 2)}</div>
  <div class="bmsig">— ${esc(signature(m, rl))}</div>
</article>
${bishopric && link ? `<div class="bmlink"><b>${esc(k.link)}</b><code>${esc(link)}</code><button class="sm" data-bm="copylink">${esc(k.copyLink)}</button><a class="bmbtn" href="${esc(link)}" target="_blank" rel="noopener">${esc(k.openLink)}</a><button class="sm ghost" data-bm="newlink">${esc(k.newLink)}</button></div><div class="bmhelp" style="margin-top:-6px">${esc(k.linkHelp)}</div>` : ''}
${bishopric ? `<div class="bmacts"><span class="sp"></span><button class="sm danger" data-bm="delete">${esc(k.del)}</button></div>` : ''}
</div>`;
  }

  // ------------------------------------------------------------------------------------------------- the editor

  function startEdit(m) {
    state = {
      mode: 'edit',
      doc: m
        ? { id: m.id, title: m.title || '', body: m.body || '', titleEn: m.titleEn || '', bodyEn: m.bodyEn || '', signature: m.signature || '', status: m.status || 'draft' }
        : { id: newId(), title: '', body: '', titleEn: '', bodyEn: '', signature: '', status: 'draft' },
      edLang: 'es',
      isNew: !m,
      dirty: false,
      pane: 'write',
      look: 'app',
      emoji: false,
    };
    drawEditor();
    const t = document.getElementById(m ? 'bm-body' : 'bm-title');
    if (t) t.focus();
  }

  // The editor's fields for the language being written: Spanish (title, body) or English (titleEn, bodyEn).
  const titleKey = () => (state.edLang === 'en' ? 'titleEn' : 'title');
  const bodyKey = () => (state.edLang === 'en' ? 'bodyEn' : 'body');

  function drawEditor() {
    const k = tx();
    const d = state.doc;
    const el2 = state.edLang;
    const tools = ['h1', 'h2', 'h3', 'b', 'i', 'ul', 'ol', 'q', 'link', 'hr', 'emoji'];
    el.innerHTML = `<div class="bar"><h2>${esc(state.isNew ? k.newTitle : k.editTitle)}</h2></div>
<div class="bmpane"><span class="bmseg"><button data-bm="pane" data-v="write" class="${state.pane === 'write' ? 'on' : ''}">${esc(k.write)}</button><button data-bm="pane" data-v="preview" class="${state.pane === 'preview' ? 'on' : ''}">${esc(k.preview)}</button></span></div>
<div class="bmed" data-pane="${state.pane}">
  <div class="bmwritecol">
    <div class="bmlangs">${langSwitch('edlang', el2)}<span class="bmhelp">${esc(k.enHelp)}</span></div>
    <label class="f">${esc(k.title)} (${esc(el2 === 'en' ? k.langEn : k.langEs)})<input id="bm-title" lang="${el2}" maxlength="200" value="${esc(d[titleKey()])}" placeholder="${esc(L[el2].titlePh)}"></label>
    <div class="bmhelp">${esc(k.titleHelp)}</div>
    <div style="margin-top:12px"><label class="f" for="bm-body">${esc(k.body)}</label>
    <div class="bmtools" role="toolbar">${tools
      .map((t) => `<button type="button" class="${t}" data-bm="tool" data-v="${t}" title="${esc(k.tools[t][1])}" aria-label="${esc(k.tools[t][1])}">${esc(k.tools[t][0])}</button>`)
      .join('')}${state.emoji ? emojiPanel() : ''}</div>
    <textarea id="bm-body" lang="${el2}" maxlength="20000">${esc(d[bodyKey()])}</textarea>
    <div class="bmhelp">${esc(k.bodyHelp)}</div></div>
    <label class="f" style="margin-top:12px">${esc(k.signature)}<input id="bm-sig" maxlength="150" value="${esc(d.signature)}" placeholder="${esc(k.signaturePh)}"></label>
  </div>
  <div class="bmprevcol">
    <div class="bmprevhead"><b>${esc(k.preview)}</b><span class="sp"></span><span class="bmseg"><button data-bm="look" data-v="app" class="${state.look === 'app' ? 'on' : ''}">${esc(k.inApp)}</button><button data-bm="look" data-v="wa" class="${state.look === 'wa' ? 'on' : ''}">${esc(k.inWa)}</button></span></div>
    <div id="bm-prev">${previewHtml()}</div>
  </div>
</div>
<div class="bmacts" style="margin-top:16px">
  ${!state.isNew && d.status === 'published' ? `<button class="ghost" data-bm="unpublish" title="${esc(k.unpublishHelp)}">${esc(k.unpublish)}</button>` : ''}
  <span class="sp"></span>
  <button data-bm="cancel">${esc(k.cancel)}</button>
  ${d.status === 'published' ? `<button class="pri" data-bm="save" data-v="published">${esc(k.save)}</button>` : `<button data-bm="save" data-v="draft">${esc(k.saveDraft)}</button><button class="pri" data-bm="save" data-v="published">${esc(k.publish)}</button>`}
</div>`;
    el.oninput = onEditorInput;
  }

  function emojiPanel() {
    const k = tx();
    return `<div class="bmemoji" role="dialog" aria-label="${esc(k.emoji)}"><div class="g">${EMOJI.map((e) => `<button type="button" data-bm="emoji" data-v="${esc(e)}">${esc(e)}</button>`).join('')}</div><div class="bmhelp">${esc(k.emojiHelp)}</div></div>`;
  }

  function previewHtml() {
    const l = state.edLang;
    const d0 = state.doc;
    // The language being written, as a Spanish-only message, so the preview shows what is typed.
    const d = { ...d0, title: d0[titleKey()], body: d0[bodyKey()], titleEn: null, bodyEn: null };
    const k = L[l];
    if (state.look === 'wa') {
      // WhatsApp's own formatting, shown roughly as WhatsApp shows it.
      const m = { ...d, shareKey: (byId(d.id) || {}).shareKey || 'xxxxxxxx' };
      const t = [waOne({ ...m, title: d.title || k.titlePh }, 'es').replace(/— [^\n]*$/, `— ${signature(d, l)}`), '', `${k.readIt}: ${linkOf(m, l)}`].join('\n');
      const h = esc(t)
        .replace(/(^|[\s(])\*(?=\S)([^*\n]+?)\*(?=$|[\s.,;:!?)])/gm, '$1<b>$2</b>')
        .replace(/(^|[\s(])_(?=\S)([^_\n]+?)_(?=$|[\s.,;:!?)])/gm, '$1<i>$2</i>')
        .replace(/(^|[\s(])~(?=\S)([^~\n]+?)~(?=$|[\s.,;:!?)])/gm, '$1<s>$2</s>')
        .replace(/^&gt; (.*)$/gm, '<blockquote>$1</blockquote>');
      return `<div class="bmwa"><div class="bub">${h}</div></div>`;
    }
    return `<div class="bmprev" lang="${l}"><div class="bmpaper" style="border:0;padding:0"><div class="kick">${esc(kick(d, l))}</div><h1>${esc(d.title || k.titlePh)}</h1><div class="bmmd">${md().html(d.body, 2)}</div><div class="bmsig">— ${esc(signature(d, l))}</div></div></div>`;
  }

  function refreshPreview() {
    const p = document.getElementById('bm-prev');
    if (p) p.innerHTML = previewHtml();
  }

  function onEditorInput(ev) {
    if (state.mode !== 'edit') return;
    const id = ev.target && ev.target.id;
    if (id === 'bm-title') state.doc[titleKey()] = ev.target.value;
    else if (id === 'bm-body') state.doc[bodyKey()] = ev.target.value;
    else if (id === 'bm-sig') state.doc.signature = ev.target.value;
    else return;
    state.dirty = true;
    clearTimeout(onEditorInput.t);
    onEditorInput.t = setTimeout(refreshPreview, 150);
  }

  // Wraps the selection (or a placeholder) for the toolbar, or prefixes the selected lines.
  function tool(name) {
    const k = tx();
    const ta = document.getElementById('bm-body');
    if (!ta) return;
    const v = ta.value;
    let s = ta.selectionStart;
    let e = ta.selectionEnd;
    const sel = v.slice(s, e);
    const wrap = (left, right, ph) => {
      const inner = sel || ph;
      ta.setRangeText(left + inner + right, s, e, 'end');
      if (!sel) ta.setSelectionRange(s + left.length, s + left.length + inner.length);
    };
    // On an empty line the placeholder (ph) is selected, so typing replaces it.
    const lines = (fn, ph) => {
      const a = v.lastIndexOf('\n', s - 1) + 1;
      let b = v.indexOf('\n', e > s && v[e - 1] === '\n' ? e - 1 : e);
      if (b < 0) b = v.length;
      const orig = v.slice(a, b);
      const block = orig.split('\n').map(fn).join('\n');
      ta.setRangeText(block, a, b, 'end');
      if (ph && !orig.trim()) {
        const i = block.lastIndexOf(ph);
        if (i >= 0) ta.setSelectionRange(a + i, a + i + ph.length);
      }
    };
    const heading = (n) => lines((ln) => '#'.repeat(n) + ' ' + (ln.replace(/^\s*#{1,6}\s+/, '') || k.heading1), k.heading1);
    if (name === 'h1') heading(1);
    else if (name === 'h2') heading(2);
    else if (name === 'h3') heading(3);
    else if (name === 'b') wrap('**', '**', k.bold);
    else if (name === 'i') wrap('*', '*', k.italic);
    else if (name === 'ul') lines((ln) => '- ' + (ln.replace(/^\s*([-*+•]|\d+[.)])\s+/, '') || k.item), k.item);
    else if (name === 'ol') {
      let n = 0;
      lines((ln) => `${++n}. ` + (ln.replace(/^\s*([-*+•]|\d+[.)])\s+/, '') || k.item), k.item);
    } else if (name === 'q') lines((ln) => '> ' + ln.replace(/^\s*>\s?/, ''));
    else if (name === 'hr') {
      const before = s > 0 && v[s - 1] !== '\n' ? '\n\n' : s > 1 && v[s - 2] !== '\n' ? '\n' : '';
      ta.setRangeText(before + '---\n\n', s, e, 'end');
    } else if (name === 'link') {
      const isUrl = /^https?:\/\//i.test(sel.trim());
      const text = isUrl ? k.linkText : sel || k.linkText;
      const url = isUrl ? sel.trim() : 'https://';
      ta.setRangeText(`[${text}](${url})`, s, e, 'end');
      // Select the part still to fill: the address, or the text.
      const start = s + 1;
      if (isUrl) ta.setSelectionRange(start, start + text.length);
      else ta.setSelectionRange(start + text.length + 2, start + text.length + 2 + url.length);
    } else if (name === 'emoji') {
      state.emoji = !state.emoji;
      const caret = [s, e];
      state.doc[bodyKey()] = ta.value;
      drawEditor();
      const t2 = document.getElementById('bm-body');
      if (t2) t2.setSelectionRange(caret[0], caret[1]);
      return;
    }
    ta.focus();
    state.doc[bodyKey()] = ta.value;
    state.dirty = true;
    refreshPreview();
  }

  function insertEmoji(e) {
    const ta = document.getElementById('bm-body');
    if (!ta) return;
    ta.setRangeText(e, ta.selectionStart, ta.selectionEnd, 'end');
    state.doc[bodyKey()] = ta.value;
    state.dirty = true;
    state.emoji = false;
    const pos = ta.selectionStart;
    drawEditor();
    const t2 = document.getElementById('bm-body');
    if (t2) {
      t2.focus();
      t2.setSelectionRange(pos, pos);
    }
  }

  async function save(status) {
    const k = tx();
    const d = state.doc;
    if (!d.title.trim() || !d.body.trim()) return ctx.toast(k.needTitle);
    // English: both or neither.
    const en = [d.titleEn.trim(), d.bodyEn.trim()];
    if (!!en[0] !== !!en[1]) {
      state.edLang = 'en';
      drawEditor();
      return ctx.toast(k.needEn);
    }
    const doc = { id: d.id, title: d.title.trim(), body: d.body, titleEn: en[0] || null, bodyEn: en[1] ? d.bodyEn : null, signature: d.signature.trim() || null, status };
    try {
      await api.save(doc);
    } catch (_) {
      return ctx.toast(k.err);
    }
    ctx.toast(status === 'published' && d.status !== 'published' ? k.publishedToast : k.saved);
    state = { mode: 'read', id: d.id };
    setHash(d.id);
    list = await api.list().catch(() => list);
    draw();
  }

  function leaveEditor() {
    if (state.mode === 'edit' && state.dirty && !confirm(tx().leave)) return false;
    return true;
  }

  // ------------------------------------------------------------------------------------------------- sending

  function overlay() {
    let ov = document.getElementById('bm-ov');
    if (!ov) {
      ov = document.createElement('div');
      ov.id = 'bm-ov';
      ov.className = 'ov';
      ov.innerHTML = '<div class="dlg wide" id="bm-dlg" role="dialog" aria-modal="true"></div>';
      document.body.appendChild(ov);
      ov.addEventListener('click', (e) => {
        if (e.target === ov) closeDialog();
        else onDialogClick(e);
      });
      document.addEventListener('keydown', (e) => {
        if (e.key === 'Escape' && ov.classList.contains('show')) closeDialog();
      });
    }
    return ov;
  }

  function closeDialog() {
    const ov = document.getElementById('bm-ov');
    if (ov) ov.classList.remove('show');
    sending = null;
  }

  let sending = null; // { id, recipients, l: 'es' | 'en' | 'both' }

  async function openSend(m) {
    sending = { id: m.id, recipients: null, l: hasEn(m) ? 'both' : 'es' };
    overlay().classList.add('show');
    drawSend();
    try {
      sending.recipients = await api.recipients();
    } catch (_) {
      sending.recipients = { emails: [], phones: [] };
    }
    if (sending && sending.id === m.id) drawSend();
  }

  function drawSend() {
    const dlg = document.getElementById('bm-dlg');
    if (!dlg || !sending) return;
    const k = tx();
    const m = byId(sending.id);
    if (!m) return closeDialog();
    const r = sending.recipients || { emails: [], phones: [] };
    const draft = m.status !== 'published';
    let body;
    if (draft) {
      body = `<div class="bmwarn">${esc(k.sendDraft)}</div><div class="row"><span class="sp"></span><button data-bm="d-close">${esc(k.cancel)}</button><button class="pri" data-bm="d-publish">${esc(k.publishContinue)}</button></div>`;
    } else {
      const l = sending.l;
      const wa = waText(m, l);
      const sms = smsText(m, l);
      const mailBody = emailText(m, l);
      const mailto = `mailto:?${r.emails.length ? 'bcc=' + encodeURIComponent(r.emails.join(',')) + '&' : ''}subject=${encodeURIComponent(emailSubject(m, l))}&body=${encodeURIComponent(mailBody)}`;
      const smsHref = `sms:?&body=${encodeURIComponent(sms)}`;
      const waHref = 'https://wa.me/?text=' + encodeURIComponent(wa);
      body = `<p class="bmhelp" style="margin-top:-6px">${esc(k.sendHelp)}</p>
${hasEn(m) ? `<div class="bmlangs"><b>${esc(k.sendLang)}</b>${langSwitch('d-lang', l, true)}<span class="bmhelp">${esc(k.sendLangHelp)}</span></div>` : ''}
<div class="bmsend">
  <div class="bmch"><h4>💬 ${esc(k.wa)}</h4><div class="bmhelp">${esc(k.waHelp)}</div>
    <div class="row2"><a class="bmbtn wa" data-bm="d-wa" href="${esc(waHref)}" target="_blank" rel="noopener">${esc(k.waOpen)}</a><button class="sm" data-bm="d-copy" data-v="wa">${esc(k.waCopy)}</button></div></div>
  <div class="bmch"><h4>📱 ${esc(k.sms)}</h4><div class="bmhelp">${esc(k.smsHelp)}</div><div class="pre">${esc(sms)}</div>
    <div class="row2"><a class="bmbtn" data-bm="d-sms" href="${esc(smsHref)}">${esc(k.smsOpen)}</a><button class="sm" data-bm="d-copy" data-v="sms">${esc(k.copyText)}</button>${r.phones.length ? `<button class="sm" data-bm="d-copy" data-v="phones">${esc(k.smsCopyNums(r.phones.length))}</button>` : sending.recipients ? `<span class="bmhelp">${esc(k.noRecipients)}</span>` : ''}</div></div>
  <div class="bmch"><h4>✉️ ${esc(k.email)}</h4><div class="bmhelp">${esc(r.emails.length ? k.emailHelp(r.emails.length) : sending.recipients ? k.noRecipients : '…')}</div>
    <div class="row2"><a class="bmbtn" data-bm="d-email" href="${esc(mailto)}">${esc(k.emailOpen)}</a><button class="sm" data-bm="d-copy" data-v="email">${esc(k.copyText)}</button>${r.emails.length ? `<button class="sm" data-bm="d-copy" data-v="emails">${esc(k.emailCopy(r.emails.length))}</button>` : ''}</div>
    <div class="bmhelp">${esc(k.emailLong)}</div></div>
</div>
<div class="row"><span class="sp"></span><button data-bm="d-close">${esc(k.close)}</button></div>`;
    }
    dlg.innerHTML = `<h3>${esc(k.send)}: ${esc(m.title)}</h3>${body}`;
  }

  // Records how it was sent, without holding up the app that opens.
  function markSent(id, via) {
    api
      .sent(id, via)
      .then((doc) => {
        const i = (list || []).findIndex((x) => x.id === id);
        if (i >= 0) list[i] = doc;
        if (state.mode === 'read') draw();
      })
      .catch(() => {});
  }

  async function copy(text) {
    try {
      await navigator.clipboard.writeText(text);
      ctx.toast(tx().copied);
      return true;
    } catch (_) {
      const t = document.createElement('textarea');
      t.value = text;
      document.body.appendChild(t);
      t.select();
      document.execCommand('copy');
      t.remove();
      ctx.toast(tx().copied);
      return true;
    }
  }

  async function onDialogClick(ev) {
    const b = ev.target.closest('[data-bm]');
    if (!b || !sending) return;
    const a = b.dataset.bm;
    const m = byId(sending.id);
    if (!m) return;
    if (a === 'd-close') return closeDialog();
    if (a === 'd-lang') {
      sending.l = b.dataset.v;
      return drawSend();
    }
    if (a === 'd-publish') {
      b.disabled = true;
      try {
        await api.save({ id: m.id, title: m.title, body: m.body, titleEn: m.titleEn || null, bodyEn: m.bodyEn || null, signature: m.signature || null, status: 'published' });
        list = await api.list();
      } catch (_) {
        b.disabled = false;
        return ctx.toast(tx().err);
      }
      if (state.mode === 'read') draw();
      return drawSend();
    }
    if (a === 'd-wa') {
      // On a phone, the share sheet lets the bishopric pick several WhatsApp groups at once.
      if (navigator.share && /Android|iPhone|iPad|iPod/i.test(navigator.userAgent)) {
        ev.preventDefault();
        navigator.share({ text: waText(m, sending.l) }).then(() => markSent(m.id, 'whatsapp')).catch(() => {});
        return;
      }
      return markSent(m.id, 'whatsapp');
    }
    if (a === 'd-sms') return markSent(m.id, 'sms');
    if (a === 'd-email') return markSent(m.id, 'email');
    if (a === 'd-copy') {
      const r = sending.recipients || { emails: [], phones: [] };
      const v = b.dataset.v;
      const l = sending.l;
      const text = { wa: waText(m, l), sms: smsText(m, l), email: emailText(m, l), phones: r.phones.join(', '), emails: r.emails.join(', ') }[v];
      await copy(text || '');
      if (v === 'wa') markSent(m.id, 'whatsapp');
      else if (v === 'sms') markSent(m.id, 'sms');
      else if (v === 'email') markSent(m.id, 'email');
    }
  }

  // ------------------------------------------------------------------------------------------------- events

  function setHash(id) {
    const h = id ? '#messages/' + id : '#messages';
    if (location.hash !== h) history.replaceState(null, '', h);
  }

  async function onPageClick(ev) {
    const b = ev.target.closest('[data-bm]');
    if (!b) return;
    const a = b.dataset.bm;
    const k = tx();
    if (a === 'new') return startEdit(null);
    if (a === 'open') {
      state = { mode: 'read', id: b.dataset.id };
      setHash(b.dataset.id);
      draw();
      return window.scrollTo(0, 0);
    }
    if (a === 'back') {
      state = { mode: 'list' };
      setHash(null);
      return draw();
    }
    // The editor.
    if (a === 'tool') return tool(b.dataset.v);
    if (a === 'emoji') return insertEmoji(b.dataset.v);
    if (a === 'edlang') {
      state.edLang = b.dataset.v;
      state.emoji = false;
      drawEditor();
      return document.getElementById('bm-body')?.focus();
    }
    if (a === 'pane' || a === 'look') {
      state[a] = b.dataset.v;
      const keep = [document.getElementById('bm-body')?.selectionStart, document.getElementById('bm-body')?.selectionEnd];
      drawEditor();
      const ta = document.getElementById('bm-body');
      if (ta && keep[0] != null) ta.setSelectionRange(keep[0], keep[1]);
      return;
    }
    if (a === 'save') return save(b.dataset.v);
    if (a === 'unpublish') return save('draft');
    if (a === 'cancel') {
      if (!leaveEditor()) return;
      const id = state.isNew ? null : state.doc.id;
      state = id ? { mode: 'read', id } : { mode: 'list' };
      setHash(id);
      return draw();
    }
    // Reading.
    const m = state.mode === 'read' ? byId(state.id) : null;
    if (!m) return;
    if (a === 'readlang') {
      state.readLang = b.dataset.v;
      return draw();
    }
    if (a === 'edit') return startEdit(m);
    if (a === 'send') return openSend(m);
    if (a === 'copylink') return copy(linkOf(m, readLang(m)));
    if (a === 'share') {
      const link = linkOf(m, readLang(m));
      if (navigator.share) return navigator.share({ title: ver(m, readLang(m)).title, url: link }).catch(() => {});
      return copy(link);
    }
    if (a === 'newlink') {
      if (!confirm(k.newLinkSure)) return;
      try {
        const doc = await api.newLink(m.id);
        const i = list.findIndex((x) => x.id === m.id);
        if (i >= 0) list[i] = doc;
        ctx.toast(k.newLinkDone);
      } catch (_) {
        ctx.toast(k.err);
      }
      return draw();
    }
    if (a === 'delete') {
      if (!confirm(k.delSure)) return;
      try {
        await api.remove(m.id);
      } catch (_) {
        return ctx.toast(k.err);
      }
      list = list.filter((x) => x.id !== m.id);
      state = { mode: 'list' };
      setHash(null);
      ctx.toast(k.deleted);
      return draw();
    }
  }

  window.addEventListener('beforeunload', (e) => {
    if (state.mode === 'edit' && state.dirty) {
      e.preventDefault();
      e.returnValue = '';
    }
  });

  window.ysaViews = window.ysaViews || {};
  window.ysaViews.messages = {
    label: (lang) => (L[lang] || L.es).tab,
    async render(target, c) {
      css();
      const first = el !== target || list === null;
      const langChanged = ctx && ctx.lang !== c.lang;
      el = target;
      ctx = c;
      el.onclick = onPageClick;
      // #messages/{id or link key}: open that message (from the public page's "open in the app", or a reload).
      const sub = decodeURIComponent(location.hash.split('/')[1] || '');
      if (state.mode !== 'edit') {
        if (sub && !(state.mode === 'read' && state.id === sub)) state = { mode: 'read', id: sub };
        else if (!sub && state.mode === 'read') state = { mode: 'list' };
      }
      // The page redraws every view on each data poll; keep the editor (and what is being typed) as it is.
      if (state.mode === 'edit' && el.querySelector('#bm-body') && !langChanged) return;
      if (first) api = await window.claude.use('messages');
      draw();
      if (first || Date.now() - loadedAt > 30000) load();
    },
  };
})();
