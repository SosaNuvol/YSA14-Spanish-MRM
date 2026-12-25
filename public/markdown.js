// Small, safe Markdown for the bishopric messages (messages.js in /app, and the public page /mensaje/{key}).
// window.ysaMd = { html(text, base), plain(text), whatsapp(text), sms(title, url) }.
//
// The text is never inserted as HTML: every piece is escaped first, and only a few tags are built (headings,
// paragraphs, line breaks, lists, quotes, rules, bold, italic, strikethrough, code and links). Links must be http(s)
// and open in a new tab. Emoji are plain text, so they show everywhere (the app, WhatsApp, text messages, email).
// The same rules as md() in index.html (talk topics), plus a heading base: "# Título" is <h2> here.
(function () {
  const esc = (v) => String(v ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);

  // A link's href when it is http(s), else null.
  function safeHref(u) {
    const h = /^www\./i.test(u) ? 'https://' + u : u;
    try {
      return ['http:', 'https:'].includes(new URL(h).protocol) ? h : null;
    } catch (_) {
      return null;
    }
  }

  // Punctuation after a bare link is not part of it; a closing bracket is, when the link opened it.
  function trimUrl(u) {
    for (;;) {
      const c = u.slice(-1);
      const cnt = (ch) => u.split(ch).length - 1;
      if (c && ('.,;:!?\'"*_'.includes(c) || (c === ')' && cnt(')') > cnt('(')) || (c === ']' && cnt(']') > cnt('[')))) u = u.slice(0, -1);
      else return u;
    }
  }

  const aTag = (href, html) => `<a href="${esc(href)}" target="_blank" rel="noopener noreferrer">${html}</a>`;

  // Bold, italic and strikethrough on text that is already escaped.
  const em = (h) =>
    h
      .replace(/\*\*(?=\S)(.+?)\*\*|__(?=\S)(.+?)__/g, (_, a, b) => `<strong>${a ?? b}</strong>`)
      .replace(/(^|[^*\w])\*(?=\S)([^*]+?)\*(?!\w)/g, '$1<em>$2</em>')
      .replace(/(^|[^_\w])_(?=\S)([^_]+?)_(?!\w)/g, '$1<em>$2</em>')
      .replace(/~~(?=\S)(.+?)~~/g, '<del>$1</del>');

  // One line: `code`, [text](url), bare links, then emphasis on the rest.
  function inline(s) {
    const re = /`([^`]+)`|\[([^\]]+)\]\(\s*([^\s()]+(?:\([^\s()]*\)[^\s()]*)*)\s*\)|(\bhttps?:\/\/[^\s<>"']+|\bwww\.[^\s<>"']+)/gi;
    let out = '';
    let i = 0;
    let m;
    while ((m = re.exec(s))) {
      let piece = null;
      let len = m[0].length;
      if (m[1] !== undefined) piece = `<code>${esc(m[1])}</code>`;
      else if (m[2] !== undefined) {
        const h = safeHref(m[3]);
        if (h) piece = aTag(h, em(esc(m[2])));
      } else {
        const u = trimUrl(m[4]);
        const h = u && safeHref(u);
        if (h) {
          piece = aTag(h, esc(u));
          len = u.length;
        }
      }
      if (piece === null) continue;
      out += em(esc(s.slice(i, m.index))) + piece;
      i = m.index + len;
      re.lastIndex = i;
    }
    return out + em(esc(s.slice(i)));
  }

  // Markdown to HTML. base: the level of "#" (2: "# x" is <h2>, "## x" <h3>, "### x" <h4>).
  function html(text, base) {
    const b = base || 2;
    const lines = String(text ?? '').replace(/\r\n?/g, '\n').split('\n');
    let out = '';
    let para = [];
    let list = null;
    let quote = [];
    const flushP = () => {
      if (para.length) out += `<p>${para.map(inline).join('<br>')}</p>`;
      para = [];
    };
    const flushL = () => {
      if (list) out += `<${list.t}>${list.items.map((x) => `<li>${inline(x)}</li>`).join('')}</${list.t}>`;
      list = null;
    };
    const flushQ = () => {
      if (quote.length) out += `<blockquote>${html(quote.join('\n'), b)}</blockquote>`;
      quote = [];
    };
    const flush = () => {
      flushP();
      flushL();
      flushQ();
    };
    for (const ln of lines) {
      let m;
      if (/^\s*>/.test(ln)) {
        flushP();
        flushL();
        quote.push(ln.replace(/^\s*>\s?/, ''));
        continue;
      }
      flushQ();
      if (!ln.trim()) {
        flushP();
        flushL();
      } else if ((m = ln.match(/^\s*(#{1,6})\s+(.*?)\s*#*\s*$/))) {
        flush();
        const h = Math.min(6, m[1].length + b - 1);
        out += `<h${h}>${inline(m[2])}</h${h}>`;
      } else if (/^\s*([-*_])(\s*\1){1,}\s*$/.test(ln) && !/^\s*[*_]\s*[*_]\s*$/.test(ln)) {
        flush();
        out += '<hr>';
      } else if ((m = ln.match(/^\s*[-*+•]\s+(.*)$/))) {
        flushP();
        if (!list || list.t !== 'ul') {
          flushL();
          list = { t: 'ul', items: [] };
        }
        list.items.push(m[1]);
      } else if ((m = ln.match(/^\s*\d+[.)]\s+(.*)$/))) {
        flushP();
        if (!list || list.t !== 'ol') {
          flushL();
          list = { t: 'ol', items: [] };
        }
        list.items.push(m[1]);
      } else if (list && /^\s{2,}\S/.test(ln)) list.items[list.items.length - 1] += ' ' + ln.trim();
      else {
        flushL();
        para.push(ln.trim());
      }
    }
    flush();
    return out;
  }

  // Plain text (for the short preview on the cards, and the email body's fallback).
  const plain = (t) =>
    String(t ?? '')
      .replace(/\[([^\]]+)\]\([^)]*\)/g, '$1')
      .replace(/^\s*(#{1,6}|>|[-*+•]|\d+[.)])\s+/gm, '')
      .replace(/^\s*([-*_])(\s*\1)+\s*$/gm, '')
      .replace(/(\*\*|__|~~|`)/g, '')
      .replace(/(^|[^\w*])[*_](?=\S)([^*_]+?)[*_](?!\w)/g, '$1$2')
      .replace(/\s+/g, ' ')
      .trim();

  // Readable text with line breaks, for an email (mail apps take plain text from a mailto: link): headings in capitals,
  // lists as "• ", links as "text (url)", no Markdown symbols.
  function text(t) {
    return String(t ?? '')
      .replace(/\r\n?/g, '\n')
      .split('\n')
      .map((ln) => {
        const m = ln.match(/^\s*(#{1,6})\s+(.*?)\s*#*\s*$/);
        if (m) ln = m[1].length === 1 ? m[2].toLocaleUpperCase('es') : m[2];
        return ln
          .replace(/^(\s*)[-*+]\s+/, '$1• ')
          .replace(/^\s*>\s?/, '    ')
          .replace(/^\s*([-*_])(\s*\1){2,}\s*$/, '———')
          .replace(/\[([^\]]+)\]\(\s*([^\s()]+(?:\([^\s()]*\)[^\s()]*)*)\s*\)/g, '$1 ($2)')
          .replace(/(\*\*|__|~~|`)/g, '')
          .replace(/(^|[^\w*])\*(?=\S)([^*]+?)\*(?!\w)/g, '$1$2');
      })
      .join('\n');
  }

  // Markdown to WhatsApp's own formatting: headings and **bold** as *bold*, *italic* as _italic_, ~~x~~ as ~x~, quotes
  // as "> " (WhatsApp shows them as quotes), links as "text (url)".
  function whatsapp(t) {
    return String(t ?? '')
      .replace(/\r\n?/g, '\n')
      .split('\n')
      .map((ln) => {
        const m = ln.match(/^\s*#{1,6}\s+(.*?)\s*#*\s*$/);
        if (m) ln = '\u0001' + m[1].replace(/\*\*|__/g, '') + '\u0001';
        ln = ln.replace(/^(\s*)[*+]\s+/, '$1- ').replace(/\[([^\]]+)\]\(\s*([^\s()]+(?:\([^\s()]*\)[^\s()]*)*)\s*\)/g, '$1 ($2)');
        return ln
          .replace(/\*\*(?=\S)(.+?)\*\*|__(?=\S)(.+?)__/g, (_, a, b) => '\u0001' + (a ?? b) + '\u0001')
          .replace(/(^|[^*\w])\*(?=\S)([^*\u0001]+?)\*(?!\w)/g, '$1_$2_')
          .replace(/\u0001/g, '*')
          .replace(/~~(?=\S)(.+?)~~/g, '~$1~');
      })
      .join('\n');
  }

  window.ysaMd = { esc, html, plain, text, whatsapp };
})();
