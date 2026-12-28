// The picture of a letter that its reader shows to others: a story (9:16) or a post (4:5). Drawn here, on his own device: nothing about the letter goes anywhere until he sends the picture himself.
// On it stands only what he sees on the paper anyway: the words, the name under them, the figures. Never an account, a photo or an id, and of an anonymous letter nothing about whoever wrote it.
const W = 1080, SHAPES = { story: { h: 1920, from: 0, logo: 236, title: 548, top: 604, end: 1392, call: 1470, pill: 1504 }, post: { h: 1350, from: 330, logo: 40, title: 338, top: 384, end: 1108, call: 1186, pill: 1216 } };
const INK = '#3a2418', INK2 = '#7b5a42', WAX = '#a3262a', LORA = 'Lora, Georgia, "Times New Roman", serif';
const here = p => new URL(p, import.meta.url).href;
const picture = src => new Promise((ok, no) => { const i = new Image(); i.onload = () => ok(i); i.onerror = () => no(new Error('picture')); setTimeout(i.onerror, 2e4); i.src = src; }); // neither here nor refused after 20 seconds: he may try again
const kept = new Map(), icon = name => { if (!kept.has(name)) { const p = picture(here(`../icons/${name}.webp`)); kept.set(name, p); p.catch(() => kept.delete(name)); } return kept.get(name); };

/** Words into lines no wider than wide. A word that is wider itself is broken between whole signs, so that no emoji falls apart. */
const signs = s => typeof Intl !== 'undefined' && Intl.Segmenter ? [...new Intl.Segmenter().segment(s)].map(x => x.segment) : Array.from(s);
function lines(c, text, wide) {
  const out = [];
  for (const part of text.split('\n')) {
    let line = '';
    for (const word of part.split(/ +/)) {
      const longer = line ? line + ' ' + word : word; if (c.measureText(longer).width <= wide) { line = longer; continue; }
      if (line) out.push(line); line = '';
      if (c.measureText(word).width <= wide) { line = word; continue; }
      for (const s of signs(word)) { if (line && c.measureText(line + s).width > wide) { out.push(line); line = ''; } line += s; }
    }
    out.push(line);
  }
  return out;
}
/** The largest letters with which the words fit into the height; if even the smallest do not, the last line ends with three dots. */
function fit(c, text, wide, high, most, least) {
  for (let size = most; ; size -= 2) {
    c.font = `400 ${size}px ${LORA}`; const step = Math.round(size * 1.42), l = lines(c, text, wide); if (l.length * step <= high) return { size, step, l };
    if (size <= least) { const n = Math.max(1, Math.floor(high / step)), cut = l.slice(0, n); let end = signs(cut[n - 1]); while (end.length && c.measureText(end.join('') + '…').width > wide) end.pop(); cut[n - 1] = end.join('') + '…'; return { size, step, l: cut, cut: true }; }
  }
}
function oneLine(c, text, weight, most, least, wide) { let s = most; do c.font = `${weight} ${s}px ${LORA}`; while (c.measureText(text).width > wide && (s -= 2) >= least); if (c.measureText(text).width <= wide) return { s, text }; const t = signs(text); while (t.length > 1 && c.measureText(t.join('') + '…').width > wide) t.pop(); return { s, text: t.join('') + '…' }; }
const round = (c, x, y, w, h, r) => { c.beginPath(); c.moveTo(x + r, y); c.arcTo(x + w, y, x + w, y + h, r); c.arcTo(x + w, y + h, x, y + h, r); c.arcTo(x, y + h, x, y, r); c.arcTo(x, y, x + w, y, r); c.closePath(); };
const shade = (c, color, blur, dy) => { c.shadowColor = color; c.shadowBlur = blur; c.shadowOffsetY = dy; }, plain = c => shade(c, 'transparent', 0, 0);
/** cream letters in a golden rim, as on the logo */
function gold(c, text, x, y, size) {
  const g = c.createLinearGradient(0, y - size * .75, 0, y + size * .1), f = c.createLinearGradient(0, y - size * .75, 0, y + size * .1); g.addColorStop(0, '#ffdf8a'); g.addColorStop(.5, '#d79433'); g.addColorStop(1, '#a8641c'); f.addColorStop(0, '#fffdf2'); f.addColorStop(.6, '#fff0cc'); f.addColorStop(1, '#fbd48c');
  c.lineJoin = 'round'; shade(c, 'rgba(8,5,2,.9)', size * .34, size * .05); c.strokeStyle = '#4d1d08'; c.lineWidth = size * .11; c.strokeText(text, x, y + size * .045); plain(c); c.strokeStyle = g; c.lineWidth = size * .075; c.strokeText(text, x, y); c.fillStyle = f; c.fillText(text, x, y);
}
async function face(c, pic, name, x, y, r) { // a round portrait, or the first letter of the name (? without one), as on the pages
  c.save(); c.beginPath(); c.arc(x, y, r, 0, 7); c.fillStyle = '#5b2a22'; c.fill(); c.clip();
  if (pic) c.drawImage(await picture(pic), x - r, y - r, r * 2, r * 2); else { c.fillStyle = '#ffedbf'; c.font = `700 ${r * 1.1}px ${LORA}`; c.textAlign = 'center'; c.textBaseline = 'middle'; c.fillText(name, x, y + r * .06); }
  c.restore(); c.beginPath(); c.arc(x, y, r, 0, 7); c.lineWidth = 5; c.strokeStyle = '#c9963f'; c.stroke();
}

/** kind: 'story' | 'post'. d: { text, who, sub, face (a picture's address or null), mark (one sign instead of it), sign, figure (a picture's address or null), title, call, link }. Gives a JPEG. */
export async function drawCard(kind, d) {
  const s = SHAPES[kind], can = document.createElement('canvas'), c = can.getContext('2d'); can.width = W; can.height = s.h;
  const [back, logo, paper, corners] = await Promise.all([icon('card'), icon('logo'), icon('paper'), icon('corners'), ...(document.fonts ? ['400', '700', 'italic 400'].map(w => document.fonts.load(`${w} 40px Lora`, d.text + d.title).catch(() => {})) : [])]);
  const figure = d.figure && await picture(d.figure).catch(() => null);
  c.textBaseline = 'alphabetic'; c.drawImage(back, 0, -s.from, W, 1920);
  const lh = 200, lw = lh * logo.width / logo.height; shade(c, 'rgba(0,0,0,.6)', 34, 10); c.drawImage(logo, (W - lw) / 2, s.logo, lw, lh); plain(c);
  c.textAlign = 'center'; const t = oneLine(c, d.title, 700, 82, 40, W - 110); gold(c, t.text, W / 2, s.title, t.s);

  // the paper is as high as its words need; the figure stands behind it and the two together are in the middle of the free place
  const x = 74, w = W - x * 2, pad = 58, head = 118, foot = d.sign ? 74 : 20, all = d.text.replace(/\s*\n\s*\n\s*\n\s*/g, '\n\n'); let FIG, room, words;
  // the best of several ways: large letters, his face to be seen, the lines as they were written. What is lost of each costs something
  const near = d.text.replace(/\s*\n\s*/g, '\n'), flat = d.text.replace(/\s+/g, ' '); let best = null;
  for (const [fig, less] of [[300, 0], [250, 0], [200, 4], [150, 10], [120, 14]]) for (const [text, loss] of [[all, 0], [near, 3], [flat, 14]]) {
    const high = s.end - s.top - (figure ? fig : 0), way = fit(c, text, w - pad * 2, high - head - foot - pad * 1.7, 58, 28), worth = Math.min(way.size, 50) - less - loss - (way.cut ? 100 : 0);
    if (!best || worth > best.worth) best = { worth, way, high, fig: figure ? fig : 0 };
  }
  FIG = best.fig; room = best.high; words = best.way;
  const h = Math.max(300, Math.round(words.l.length * words.step + head + foot + pad * 1.7)), y = Math.round(s.top + FIG + (room - h) / 2);
  if (figure) { const k = 640; shade(c, 'rgba(0,0,0,.45)', 30, 8); c.save(); c.beginPath(); c.rect(0, 0, W, y + 60); c.clip(); c.drawImage(figure, W / 2 - k / 2, y - FIG - 70, k, k); c.restore(); plain(c); }
  c.save(); c.translate(W / 2, y + h / 2); c.rotate(-.012); c.translate(-W / 2, -y - h / 2);
  shade(c, 'rgba(0,0,0,.62)', 60, 22); c.fillStyle = '#f3e6cc'; c.fillRect(x, y, w, h); plain(c);
  c.save(); c.beginPath(); c.rect(x, y, w, h); c.clip(); const p = c.createPattern(paper, 'repeat'); c.translate(x, y); c.fillStyle = p; c.fillRect(0, 0, w, h); c.translate(-x, -y);
  const e = c.createRadialGradient(W / 2, y + h / 2, Math.min(w, h) * .35, W / 2, y + h / 2, Math.hypot(w, h) * .56); e.addColorStop(0, 'rgba(150,100,50,0)'); e.addColorStop(1, 'rgba(150,100,50,.3)'); c.fillStyle = e; c.fillRect(x, y, w, h); c.restore();
  const q = 62, z = 14, cw = corners.width, ch = corners.height, cut = 48; for (const [a, b] of [[0, 0], [1, 0], [0, 1], [1, 1]]) c.drawImage(corners, a ? cw - cut : 0, b ? ch - cut : 0, cut, cut, a ? x + w - q - z : x + z, b ? y + h - q - z : y + z, q, q);

  await face(c, d.face, d.mark, x + pad + 36, y + pad + 34, 38);
  c.textAlign = 'left'; const n = oneLine(c, d.who, 700, 42, 26, w - pad * 2 - 100); c.fillStyle = INK; c.fillText(n.text, x + pad + 96, y + pad + (d.sub ? 30 : 48)); if (d.sub) { c.font = `400 27px ${LORA}`; c.fillStyle = INK2; c.fillText(d.sub, x + pad + 96, y + pad + 64); }
  c.font = `400 ${words.size}px ${LORA}`; let at = y + pad + head - 26 + words.step * .74 + (h === 300 ? (300 - head - foot - pad * 1.7 - words.l.length * words.step) / 2 : 0); c.strokeStyle = 'rgba(140,92,50,.26)'; c.lineWidth = 2;
  for (const l of words.l) { c.beginPath(); c.moveTo(x + pad, at + words.size * .3); c.lineTo(x + w - pad, at + words.size * .3); c.stroke(); c.fillStyle = INK; c.fillText(l, x + pad, at); at += words.step; }
  if (d.sign) { c.textAlign = 'right'; const g = oneLine(c, d.sign, 'italic 400', 38, 24, w - pad * 2); c.fillStyle = WAX; c.fillText(g.text, x + w - pad, y + h - pad * .78); }
  c.restore();

  c.textAlign = 'center'; const k = oneLine(c, d.call, 700, 50, 28, W - 160); shade(c, 'rgba(0,0,0,.9)', 18, 3); c.fillStyle = '#fff3d6'; c.fillText(k.text, W / 2, s.call); c.fillText(k.text, W / 2, s.call); plain(c);
  const l = oneLine(c, d.link, 700, 44, 24, W - 260), wide = c.measureText(l.text).width + 96; round(c, (W - wide) / 2, s.pill, wide, 84, 42); const r = c.createLinearGradient(0, s.pill, 0, s.pill + 84); r.addColorStop(0, '#c8342f'); r.addColorStop(1, '#8e1a1c'); shade(c, 'rgba(0,0,0,.6)', 24, 8); c.fillStyle = r; c.fill(); plain(c); c.lineWidth = 4; c.strokeStyle = '#ffd175'; c.stroke(); c.fillStyle = '#fff3d6'; c.fillText(l.text, W / 2, s.pill + 57);
  return new Promise((ok, no) => can.toBlob(b => b ? ok(b) : no(new Error('picture')), 'image/jpeg', .9));
}
