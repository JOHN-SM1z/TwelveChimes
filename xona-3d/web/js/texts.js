// Every sentence the player reads, in the language he has chosen. The words themselves: lang/uz.js, lang/ru.js, lang/en.js (the same keys in all).
// Names come from other people: they are only ever put on the page with textContent.
import uz from './lang/uz.js';
import ru from './lang/ru.js';
import en from './lang/en.js';

const WORDS = { uz, ru, en };
/** What the languages are called, each in its own words, and the question before one is chosen. */
export const LANGS = [['uz', 'O‘zbekcha'], ['ru', 'Русский'], ['en', 'English']], ASK = ['Tilni tanlang', 'Выберите язык', 'Choose your language'];
/** The words of the present language. Always the same object, so whoever has imported it sees the new ones after speak(). */
export const T = { ...uz };
export let lang = 'uz';
export function speak(l) { if (!Object.hasOwn(WORDS, l)) return; lang = l; Object.assign(T, WORDS[l]); document.documentElement.lang = l; document.title = tabName(); }
/** What stands on the tab of the browser, and over a link sent from a phone. */
export const tabName = () => `Momiq · ${T.game}`;
export const speaks = l => typeof l === 'string' && Object.hasOwn(WORDS, l);
/** Until he has chosen: the first language of his Telegram or device that we speak ('ru-RU' -> 'ru'), otherwise Uzbek. */
export const guess = codes => codes.map(c => String(c || '').slice(0, 2).toLowerCase()).find(speaks) || 'uz';

/** today, 19:05 / yesterday, 23:10 / 25 Dec, 19:05 */
export function when(at) {
  const d = new Date(typeof at === 'number' && at < 1e12 ? at * 1000 : at); if (!at || isNaN(d)) return '';
  const day = x => new Date(x.getFullYear(), x.getMonth(), x.getDate()).getTime();
  return T.when(Math.round((day(new Date()) - day(d)) / 864e5), `${d.getHours()}:${String(d.getMinutes()).padStart(2, '0')}`, d.getDate(), d.getMonth());
}

/** Does it name anybody? As the server sees it: at least a letter, a digit or an emoji, not only dots or signs that show nothing. */
export const isName = n => /[\p{L}\p{N}\p{Extended_Pictographic}\p{RI}]/u.test((n || '').replace(/[\u115F\u1160\u17B4\u17B5\u2800\u3164\uFFA0\u203C\u2049\u3030\u303D]/g, ''));
/** The greeting at the door. As long as the owner has not written his own, everybody reads the usual one in his own language. (A room is called after its owner: T.roomTitle.) */
export const noteOf = note => Object.values(WORDS).some(w => w.noteDefault === note || w.noteOld === note) ? T.noteDefault : note;
