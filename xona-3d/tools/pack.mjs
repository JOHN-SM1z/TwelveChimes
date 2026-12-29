// Packs the page's files with brotli, which makes the models a third smaller than gzip does; Python has no brotli of its own, so it is done here, before a version is sent out.
//   node tools/pack.mjs <empty folder>      -> <folder>/<fingerprint of the plain file>.br, to lie in server/br on the server
// server.py finds a packing by the fingerprint of the file it is about to send: an old or a missing one can never be sent in place of the right one, then gzip is used as before.
import { createHash } from 'node:crypto';
import { mkdirSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { extname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { brotliCompressSync, constants as C, gzipSync } from 'node:zlib';

const WEB = fileURLToPath(new URL('../web', import.meta.url)), to = process.argv[2]; if (!to) throw new Error('node tools/pack.mjs <folder>');
const KINDS = new Set(['.js', '.mjs', '.css', '.json', '.glb', '.svg', '.txt', '.webmanifest']); // not .html: the server writes something into the pages
let n = 0, gzip = 0, small = 0; mkdirSync(to, { recursive: true });
(function walk(folder, top) {
  for (const e of readdirSync(folder, { withFileTypes: true })) {
    const full = join(folder, e.name); if (e.name.startsWith('.') || top && e.name === 'test') continue;
    if (e.isDirectory()) { walk(full); continue; } if (!KINDS.has(extname(e.name).toLowerCase())) continue;
    const data = readFileSync(full), g = gzipSync(data, { level: 9 }).length, b = brotliCompressSync(data, { params: { [C.BROTLI_PARAM_QUALITY]: 11, [C.BROTLI_PARAM_LGWIN]: 24, [C.BROTLI_PARAM_SIZE_HINT]: data.length } });
    if (b.length >= g) continue; writeFileSync(join(to, createHash('sha256').update(data).digest('hex').slice(0, 20) + '.br'), b); n++; gzip += g; small += b.length;
  }
})(WEB, true);
console.log(`${n} files: gzip ${Math.round(gzip / 1024)} KB, brotli ${Math.round(small / 1024)} KB`);
