// The first questions, asked while the rest of the page is still on its way: this file and the few it needs come first (index.html).
// app.js asks for the same afterwards and gets these answers; when something went wrong here, it tries anew by itself.
import { tg } from './tg.js';
import { api } from './api.js';
if (!/[?&]stubs/.test(location.search)) { tg.ready(); api.init().catch(() => {}); }
