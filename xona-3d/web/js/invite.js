// THE WHISPER: the hero sits in the dark fir tree and whispers the question; letters of others are already hidden in the branches.
const W = 1080, H = 1920, LORA = 'Lora, Georgia, "Times New Roman", serif', INK = '#4a1512';
const picture = src => new Promise((ok, no) => { const i = new Image(); i.onload = () => ok(i); i.onerror = () => no(new Error('picture')); setTimeout(i.onerror, 2e4); i.src = src; });
const icon = name => picture(new URL(`../icons/${name}.webp`, import.meta.url).href);
const signs = s => typeof Intl !== 'undefined' && Intl.Segmenter ? [...new Intl.Segmenter().segment(s)].map(x => x.segment) : Array.from(s);
const dice = n => () => { n = n + 0x6D2B79F5 | 0; let t = Math.imul(n ^ n >>> 15, 1 | n); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
const shade = (c, color, blur, dy) => { c.shadowColor = color; c.shadowBlur = blur; c.shadowOffsetY = dy; }, plain = c => shade(c, 'transparent', 0, 0);
const ramp = (g, ...stops) => { stops.forEach((s, i) => g.addColorStop(i / (stops.length - 1), s)); return g; };
const round = (c, x, y, w, h, r) => { c.beginPath(); c.moveTo(x + r, y); c.arcTo(x + w, y, x + w, y + h, r); c.arcTo(x + w, y + h, x, y + h, r); c.arcTo(x, y + h, x, y, r); c.arcTo(x, y, x + w, y, r); c.closePath(); };
const placed = (c, x, y, turn, size, draw) => { c.save(); c.translate(x, y); c.rotate(turn * Math.PI / 180); c.scale(size, size); draw(); c.restore(); };
const lines = (c, text, wide) => text.split('\n').flatMap(part => { const out = []; let line = ''; for (const w of part.split(/ +/)) { const l = line ? line + ' ' + w : w; if (line && c.measureText(l).width > wide) { out.push(line); line = w; } else line = l; } return [...out, line]; });
/** the largest letters that fit, then the narrowest column with as many lines, so that no word stands alone */
function fit(c, text, weight, wide, high, most, lead, near = .84) {
  const at = s => { c.font = `${weight} ${s}px ${LORA}`; const l = lines(c, text, wide); return (l.length * s * lead <= high && l.every(x => c.measureText(x).width <= wide) || s <= 20) && l; };
  let first = most; while (!at(first)) first -= 2; const many = at(first).length; for (let s = first; s > first * near; s -= 2) { const l = at(s); if (l.length < many && c.measureText(l[l.length - 1]).width > wide * .4) { first = s; break; } }
  for (let s = first; ;) {
    let l = at(s);
    for (let w = wide - 10; w > 80; w -= 10) { const n = lines(c, text, w); if (n.length > l.length || n.some(x => c.measureText(x).width > w)) break; l = n; } return { s, l, step: s * lead };
  }
}
function oneLine(c, text, most, least, wide) { let s = most; do c.font = `700 ${s}px ${LORA}`; while (c.measureText(text).width > wide && (s -= 2) >= least); const t = signs(text); let cut = text; while (t.length > 1 && c.measureText(cut).width > wide) { t.pop(); cut = t.join('').trim() + '…'; } return cut; }
/** one fir branch, drawn once and used many times */
function branch(r, sharp, dark, mid, light) {
  const can = document.createElement('canvas'), c = can.getContext('2d'); can.width = 760 * sharp; can.height = 480 * sharp; c.scale(sharp, sharp); c.lineCap = 'round';
  const twig = (x, y, a, len, pass) => { for (let i = 0; i <= len; i += 7) for (const side of [-1, 1]) { const k = 1 - i / len * .45, b = a + side * (.62 + r() * .3), n = 44 * k * (.8 + r() * .4), px = x + Math.cos(a) * i, py = y + Math.sin(a) * i; if (pass === 2 && r() > .42) continue; c.strokeStyle = [dark, mid, light][pass]; c.globalAlpha = pass ? .55 + r() * .45 : 1; c.lineWidth = [7, 4, 2.4][pass]; c.beginPath(); c.moveTo(px, py + (pass ? 0 : 7)); c.quadraticCurveTo(px + Math.cos(a) * n * .5, py + Math.sin(a) * n * .5, px + Math.cos(b) * n, py + Math.sin(b) * n + (pass ? 0 : 7)); c.stroke(); } };
  for (const pass of [0, 1, 2]) { for (let i = 0; i < 9; i++) for (const side of [-1, 1]) twig(20 + i * 66, 240, side * (.75 - i * .035), 215 - i * 17, pass); twig(0, 240, 0, 690, pass); }
  return can;
}
/** where the hat begins, as a part of the picture's height */
function topOf(pic) { const n = 160, can = document.createElement('canvas'), c = can.getContext('2d', { willReadFrequently: true }); can.width = can.height = n; c.drawImage(pic, 0, 0, n, n); const a = c.getImageData(0, 0, n, n).data; for (let i = 3; i < a.length; i += 4) if (a[i] > 128) return (i / 4 / n | 0) / n; return .16; }
/** a sealed letter around 0,0 : 200 x 134 */
function letter(c, tint, seal, dark) {
  shade(c, 'rgba(0,0,0,.6)', 26, 10); c.fillStyle = ramp(c.createLinearGradient(0, -67, 0, 67), '#fffaf0', tint); round(c, -100, -67, 200, 134, 8); c.fill(); plain(c);
  c.strokeStyle = 'rgba(110,70,40,.35)'; c.lineWidth = 2.5; c.beginPath(); c.moveTo(-98, 64); c.lineTo(-14, 0); c.moveTo(98, 64); c.lineTo(14, 0); c.stroke();
  shade(c, 'rgba(70,35,10,.55)', 9, 5); c.fillStyle = ramp(c.createLinearGradient(0, -67, 0, 24), '#fffdf6', tint); c.beginPath(); c.moveTo(-97, -67); c.lineTo(97, -67); c.quadraticCurveTo(20, 16, 0, 20); c.quadraticCurveTo(-20, 16, -97, -67); c.fill();
  c.fillStyle = ramp(c.createRadialGradient(-8, 4, 3, 0, 12, 30), seal[0], seal[1], seal[2]); c.beginPath(); for (let i = 0; i < 40; i++) { const a = i / 40 * 6.283, q = 28 + Math.sin(a * 5) * 2; c.lineTo(Math.cos(a) * q, 12 + Math.sin(a) * q); } c.fill(); plain(c);
  c.fillStyle = '#ffe9b8'; c.font = `700 42px ${LORA}`; c.textAlign = 'center'; c.fillText('?', 0, 27);
  c.fillStyle = ramp(c.createLinearGradient(-60, -67, 40, 80), `rgba(62,32,8,${dark * .25})`, `rgba(38,20,6,${dark})`); round(c, -101, -68, 202, 136, 8); c.fill();
}
export async function drawInvite(d) {
  const can = document.createElement('canvas'), c = can.getContext('2d'), r = dice(7 + d.seed); can.width = W; can.height = H;
  const [back, logo, paper, hero] = await Promise.all([icon('card'), icon('logo'), icon('paper'), d.figure ? picture(d.figure).catch(() => null) : null, document.fonts && document.fonts.load(`700 40px Lora`, d.hook + d.who).catch(() => {})]);
  const near = branch(r, .8, '#06140c', '#1d4a2b', '#5d9350'), far = branch(r, .3, '#040d08', '#12301d', '#285735'), fir = (pic, x, y, turn, size, flip = 1) => { c.save(); c.translate(x, y); c.rotate(turn * Math.PI / 180); c.scale(size, size * flip); c.drawImage(pic, 0, -240, 760, 480); c.restore(); };
  const tints = ['#f0d9a8', '#f3d3b4', '#efdcb6', '#ecd094'], seals = [['#ff7a68', '#c5282c', '#6d0f12'], ['#ff8672', '#b3202a', '#5f0c12'], ['#ffe08a', '#cf8b20', '#7c4708']];
  const peep = (x, y, turn, size, i, ...twigs) => { placed(c, x, y, turn + (r() - .5) * 10, size, () => letter(c, tints[(i + d.seed) % 4], seals[(i + d.seed) % 3], y < 1200 ? .26 : .2)); for (const [dx, dy, a, k, f] of twigs) { shade(c, 'rgba(0,0,0,.55)', 16, 8); fir(near, x + dx * size, y + dy * size, a, k * size, f); plain(c); } };
  const lamp = (x, y, color, k = 1) => { c.globalCompositeOperation = 'screen'; c.fillStyle = ramp(c.createRadialGradient(x, y, 2, x, y, 80 * k), color, 'rgba(255,150,40,.12)', 'rgba(0,0,0,0)'); c.fillRect(x - 90 * k, y - 90 * k, 180 * k, 180 * k); c.globalCompositeOperation = 'source-over'; c.fillStyle = '#fff6d8'; c.beginPath(); c.ellipse(x, y, 8 * k, 11 * k, .5, 0, 7); c.fill(); };
  // night in the tree, warm light behind the hero
  c.drawImage(back, 0, 0, W, H); c.fillStyle = 'rgba(4,16,14,.42)'; c.fillRect(0, 0, W, H);
  c.globalCompositeOperation = 'screen'; c.fillStyle = ramp(c.createRadialGradient(400, 1080, 60, 470, 1080, 740), 'rgba(255,186,84,.95)', 'rgba(200,100,30,.4)', 'rgba(0,0,0,0)'); c.fillRect(0, 0, W, H); c.globalCompositeOperation = 'source-over';
  for (const f of [[-60, 90, 20, 1], [1140, 60, 158, 1.05], [-90, 640, 8, .8], [1170, 700, 172, .85], [-150, 1120, -10, .7], [1200, 1100, 190, .6], [300, -60, 70, .8], [800, -70, 112, .8]]) fir(far, ...f);
  for (const f of [[-120, 250, 6, .72], [1200, 300, 176, .74], [-110, 20, 28, .8], [1190, 10, 150, .8], [1200, 960, 186, .5], [-140, 1000, -4, .5], [380, -120, 62, .55], [760, -110, 118, .55]]) fir(near, ...f);
  peep(205, 286, -12, 1.16, 0, [-240, 92, -3, .44], [74, 160, -58, .32]); peep(890, 292, 11, 1.2, 2, [240, 92, 183, .44], [-68, 160, 238, .32]);
  c.fillStyle = ramp(c.createRadialGradient(W / 2, 900, 620, W / 2, 900, 1240), 'rgba(2,10,14,0)', 'rgba(2,10,14,.5)'); c.fillRect(0, 0, W, H);
  for (const [x, y, k] of [[70, 170, 1], [365, 205, .8], [745, 215, .9], [1015, 160, 1.1], [420, 60, 1], [1030, 420, .8], [40, 420, .9]]) lamp(x, y, ['rgba(255,196,84,.9)', 'rgba(255,120,80,.85)', 'rgba(255,214,120,.9)'][(k * 10 + d.seed) % 3 | 0], k);
  c.globalCompositeOperation = 'screen'; c.fillStyle = ramp(c.createRadialGradient(W / 2, 292, 10, W / 2, 292, 210), 'rgba(255,190,90,.6)', 'rgba(255,160,60,.22)', 'rgba(0,0,0,0)'); c.fillRect(W / 2 - 220, 72, 440, 440); c.globalCompositeOperation = 'source-over'; // the logo has a lamp of its own
  const lh = 132, lw = lh * logo.width / logo.height; shade(c, 'rgba(0,0,0,.75)', 34, 10); c.drawImage(logo, (W - lw) / 2, 226, lw, lh); plain(c);

  // the whisper: a paper bubble with a stitched edge, its tail at the lips of the hero
  const t = fit(c, d.hook, 700, 880, 366, 130, 1.07), x = 42, w = W - 84, y = 440, h = t.l.length * t.step + 118, end = y + h;
  const crown = hero ? topOf(hero) : 0, k = Math.min(1120, (1376 - end + 40) / (.668 - crown)), hx = 292 - k * .5, hy = end - 40 - k * crown, tx = Math.max(452, hx + k * .665 + 16), ty = hy + k * .5; // where he stands, and the end of the tail beside his mouth
  const shape = (g) => { const X = x + g, Y = y + g, R = x + w - g, B = y + h - g, q = 86 - g; c.beginPath(); c.moveTo(X + q, Y); c.quadraticCurveTo(W / 2, Y - 14, R - q, Y); c.quadraticCurveTo(R, Y, R, Y + q); c.quadraticCurveTo(R + 10, (Y + B) / 2, R, B - q); c.quadraticCurveTo(R, B, R - q, B); const n = ty - end; if (hero) { c.lineTo(tx + 142 - g * 1.4, B + 3); c.quadraticCurveTo(tx + 118, B + n * .62 - g * 2, tx - 26 + g * 2, B + n - g * 3.2); c.quadraticCurveTo(tx + 34, B + n * .5, tx + 30 + g, B + 3); } c.lineTo(X + q, B); c.quadraticCurveTo(X, B, X, B - q); c.quadraticCurveTo(X - 10, (Y + B) / 2, X, Y + q); c.quadraticCurveTo(X, Y, X + q, Y); c.closePath(); };
  shape(0); shade(c, 'rgba(0,0,0,.75)', 60, 24); c.fillStyle = '#f6e8cb'; c.fill(); plain(c); c.save(); c.clip(); c.fillStyle = c.createPattern(paper, 'repeat'); c.fillRect(0, y - 40, W, h + 460); c.fillStyle = ramp(c.createRadialGradient(W / 2, y + h / 2, 160, W / 2, y + h / 2, 640), 'rgba(255,250,228,.7)', 'rgba(255,240,205,.2)', 'rgba(165,95,40,.35)'); c.fillRect(0, y - 40, W, h + 460); c.restore();
  shape(20); c.setLineDash([20, 15]); c.lineCap = 'round'; c.lineWidth = 5; c.strokeStyle = '#c0392f'; c.stroke(); c.setLineDash([]);
  c.textAlign = 'center'; c.font = `700 ${t.s}px ${LORA}`; t.l.forEach((l, i) => { const at = y + 66 + t.step * i + t.s * .84; c.fillStyle = '#fffdf4'; c.fillText(l, W / 2, at + 4); c.fillStyle = INK; c.fillText(l, W / 2, at); if (i === t.l.length - 1) { const end = l.slice(-1), left = W / 2 + c.measureText(l).width / 2 - c.measureText(end).width; c.save(); c.beginPath(); c.rect(left + t.s * .035, at - t.s, t.s, t.s * 1.4); c.clip(); c.fillStyle = '#c5282c'; c.fillText(l, W / 2, at); c.restore(); } });
  // whose question it is: a red plate on the edge, as in the dialogues of games
  const name = oneLine(c, d.who, 60, 34, 640), nw = c.measureText(name).width + 84; if (name) placed(c, 92 + nw / 2, y - 4, nw > 480 ? -.8 : -2.5, 1, () => { round(c, -nw / 2, -46, nw, 92, 22); shade(c, 'rgba(0,0,0,.6)', 20, 8); c.fillStyle = ramp(c.createLinearGradient(0, -42, 0, 42), '#d23a33', '#8e1a1c'); c.fill(); plain(c); c.lineWidth = 5; c.strokeStyle = '#ffd175'; c.stroke(); c.fillStyle = '#fff6df'; c.fillText(name, 0, 19); });

  if (hero) { c.save(); c.beginPath(); c.rect(0, 0, W, 1560); c.clip(); shade(c, 'rgba(20,8,0,.6)', 40, 10); c.drawImage(hero, hx, hy, k, k); c.restore(); }
  // how it works, on a letter that is just coming out of its envelope
  placed(c, hero ? 800 : W / 2, hero ? 1290 : 1250, 2.5, hero ? 1 : 1.3, () => { // without a hero (his picture could not be drawn) the letter takes his place

    const f = fit(c, d.text.replace(/([.!?…]) /g, '$1\n'), 700, 418, 240, 52, 1.18, .9), hh = f.l.length * f.step + 86; shade(c, 'rgba(0,0,0,.6)', 30, 12); c.fillStyle = '#b98f5c'; c.beginPath(); c.moveTo(-246, 0); c.lineTo(0, -150); c.lineTo(246, 0); c.lineTo(246, 190); c.lineTo(-246, 190); c.fill();
    c.fillStyle = ramp(c.createLinearGradient(0, -hh, 0, 40), '#fffaec', '#f4e2bd'); c.fillRect(-226, 20 - hh, 452, hh + 40); shade(c, 'rgba(70,35,10,.6)', 16, -4); c.fillStyle = ramp(c.createLinearGradient(0, 20, 0, 190), '#f1dcb2', '#d9b67f'); c.beginPath(); c.moveTo(-246, 0); c.quadraticCurveTo(-10, 96, 0, 96); c.quadraticCurveTo(10, 96, 246, 0); c.lineTo(246, 190); c.lineTo(-246, 190); c.fill(); plain(c);
    c.fillStyle = '#3a2418'; c.textAlign = 'center'; let red = false; f.l.forEach((l, i) => { c.font = `${red ? 700 : 400} ${f.s}px ${LORA}`; c.fillStyle = red ? '#b01f27' : '#3a2418'; red = red || /[.!?…]$/.test(l); c.fillText(l, 0, 54 - hh + f.step * i + f.s * .8); }); });
  for (const f of [[-160, 1600, -6, .8], [1230, 1670, 188, .85], [1150, 1590, 184, .5], [-60, 1700, -24, 1], [1140, 1700, 204, 1], [540, 1960, -92, 1.05], [200, 1960, -100, 1], [880, 1960, -80, 1]]) fir(near, ...f);
  c.fillStyle = ramp(c.createLinearGradient(0, 1372, 0, 1920), 'rgba(3,14,9,0)', 'rgba(3,14,9,.86)', 'rgba(3,14,9,.84)', 'rgba(3,14,9,.6)', 'rgba(3,14,9,.45)', 'rgba(3,14,9,.45)'); c.fillRect(0, 1372, W, 548);
  peep(185, 1715, -12, 1.45, 2, [-150, 90, -10, .4], [60, 160, -70, .34]); peep(885, 1730, 13, 1.5, 4, [150, 90, 190, .4], [-70, 160, 250, .34]);
  for (const [x, y, k] of [[372, 1672, .9], [712, 1690, .8], [42, 1600, .8], [1040, 1590, .9]]) lamp(x, y, 'rgba(255,196,84,.9)', k);

  c.textAlign = 'center'; const call = oneLine(c, d.call, 58, 34, W - 180); shade(c, 'rgba(0,0,0,.9)', 18, 3); c.fillStyle = '#fff3d6'; c.fillText(call, W / 2, 1448); plain(c);
  const link = oneLine(c, d.link, 42, 26, 400), wide = Math.max(380, c.measureText(link).width + 80); round(c, (W - wide) / 2, 1472, wide, 80, 40); shade(c, 'rgba(0,0,0,.6)', 24, 8); c.fillStyle = ramp(c.createLinearGradient(0, 1472, 0, 1552), '#d23a33', '#8e1a1c'); c.fill(); plain(c); c.lineWidth = 5; c.strokeStyle = '#ffd175'; c.stroke(); c.fillStyle = '#fff3d6'; c.fillText(link, W / 2, 1526);
  return new Promise((ok, no) => can.toBlob(b => b ? ok(b) : no(new Error('picture')), 'image/jpeg', .84));
}
