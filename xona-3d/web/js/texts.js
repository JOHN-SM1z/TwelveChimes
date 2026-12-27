// Every sentence the player reads (Uzbek, Latin). o‘ g‘ = U+2018, tutuq belgisi ’ = U+2019.
// Names come from other people: they are only ever put on the page with textContent.

const cyr = s => /[\u0400-\u04FF]$/.test(s);
const last = s => s.slice(-1).toLowerCase();
/** Alining, Дилшоднинг */
export const ning = n => n + (cyr(n) ? 'нинг' : 'ning');
/** Aliga, Malikka, Shafiqqa, Дилшодга */
export const ga = n => { const l = last(n); return cyr(n) ? n + (l === 'к' ? 'ка' : l === 'қ' ? 'қа' : 'га') : n + (l === 'k' ? 'ka' : l === 'q' ? 'qa' : 'ga'); };

const MONTHS = ['yanvar', 'fevral', 'mart', 'aprel', 'may', 'iyun', 'iyul', 'avgust', 'sentabr', 'oktabr', 'noyabr', 'dekabr'];
/** bugun, 19:05 / kecha, 23:10 / 25-dekabr, 19:05 */
export function when(at) {
  const d = new Date(typeof at === 'number' && at < 1e12 ? at * 1000 : at); if (!at || isNaN(d)) return '';
  const time = `${d.getHours()}:${String(d.getMinutes()).padStart(2, '0')}`, day = x => new Date(x.getFullYear(), x.getMonth(), x.getDate()).getTime();
  const ago = Math.round((day(new Date()) - day(d)) / 864e5);
  return ago === 0 ? `bugun, ${time}` : ago === 1 ? `kecha, ${time}` : `${d.getDate()}-${MONTHS[d.getMonth()]}, ${time}`;
}

export const T = {
  game: 'Yangi yil xonasi',
  loading: ['Archa chiroqlari yoqilmoqda', 'Sovg‘alar taxlanmoqda', 'Mosh kresloda uxlab qoldi', 'Derazada qor yog‘yapti', 'Xona deyarli tayyor'],
  loadingLabel: 'Xona yuklanmoqda',
  turnPhone: 'Telefonni yonboshlating',
  widen: 'Oynani kengaytiring: xona kattaroq ko‘rinadi.',
  errorTitle: 'Xona ochilmadi',
  errorNet: 'Internet aloqasini tekshirib, yana bir marta urinib ko‘ring.',
  error3d: 'Bu qurilma 3D xonani ko‘rsata olmadi. Boshqa brauzerda ochib ko‘ring.',
  errorRoom: 'Bunday xona topilmadi. Havola to‘liq ko‘chirilganini tekshiring.',
  errorBlocked: 'Bu xonaga kirib bo‘lmaydi.',
  retry: 'Qayta urinish',
  ownRoomInstead: 'O‘z xonamga o‘tish',
  failed: 'Hozircha bo‘lmadi. Yana bir marta urinib ko‘ring.',

  makerTitle: 'Qahramoningizni yasang',
  makerGuest: host => `${ning(host)} xonasiga kiramiz`,
  makerGuestSub: 'Avval o‘z qahramoningizni yasang',
  makerEdit: 'Ism va avatar',
  name: 'Ismingiz', namePlaceholder: 'Ismingizni yozing', nameMissing: 'Avval ismingizni yozing',
  random: 'Tasodifiy', done: 'Tayyor', save: 'Saqlash', cancel: 'Bekor qilish',
  turn: 'Aylantirib ko‘rish uchun suring',

  roomTitle: name => `${ning(name)} xonasi`,
  noteDefault: 'Xush kelibsiz! Menga xat yashirib keting.',
  readyTitle: 'Xonangiz tayyor!',
  readyText: 'Havolani do‘stlaringizga yuboring. Ular xonangizga kirib, xat yashiradi. Siz esa xatlarni qidirib topasiz.',
  noteLabel: 'Mehmonlarga so‘zingiz',
  share: 'Havolani ulashish', look: 'Xonani ko‘rish',
  shareText: name => `${ning(name)} yangi yil xonasiga kiring va menga xat yashiring!`,
  copied: 'Havola nusxalandi. Do‘stlaringizga yuboring.', copy: 'Nusxalash', copyFailed: 'Nusxalab bo‘lmadi. Havolani bosib turib, o‘zingiz nusxalang.',
  copyByHand: 'Havolani nusxalab, do‘stlaringizga yuboring:',
  localNote: 'Sinov rejimi: xona va xatlar faqat shu qurilmada saqlanadi.',

  hiddenCount: n => `Yashirilgan xatlar: ${n}`, menu: 'Menyu', places: 'Joylar', placesTitle: 'Qayerga o‘tamiz?',
  open: 'Ochish', read: 'O‘qish',
  temp: ['Sovuq', 'Salqin', 'Iliq', 'Issiq', 'Juda issiq'],
  tempLabel: 'Xatgacha',
  hintTouch: ['Joystik bilan yuring, ekranni surib atrofga qarang.', 'Istalgan narsa tomon yuring: o‘zi tirmashib chiqadi. O‘yinchoqqa sakrang: ushlab, tebranadi.'],
  hintKeys: ['W A S D: yurish  ·  strelkalar yoki sichqoncha: atrofga qarash  ·  probel: sakrash', 'Istalgan narsa tomon yuring: o‘zi tirmashib chiqadi.'],
  hintEye: 'Ko‘z tugmasini bosib suring: xonani aylantirib ko‘rasiz.', hintEyeKeys: 'Ko‘z tugmasini yoki V ni bosib turib suring: xonani aylantirib ko‘rasiz.',
  eye: 'Qarash', eyeLabel: 'Atrofga qarash', eyeBack: 'Qaytish', eyeHow: 'Qaytish uchun ko‘zni yana bosing',
  hintToy: 'Joystikni suring: tebranadi. Sakrash: qo‘yib yuboradi va uchadi.', hintToyKeys: 'W A S D: tebranadi. Probel: qo‘yib yuboradi va uchadi.',
  hintSearch: 'Shu atrofda bitta xat bor. Yulduz o‘ngga siljisa, yaqinlashyapsiz.',
  firstDone: 'Endi havolani ulashing: do‘stlaringiz xat yashirsin!',
  tryGuest: 'Mehmon bo‘lib sinash',
  allFound: 'Hamma xatlar topildi. Yangi xatlar uchun havolani ulashing.',

  menuItems: { letters: 'Xatlar', guests: 'Mehmonlar daftari', share: 'Havolani ulashish', places: 'Joylar', settings: 'Sozlamalar', resume: 'Davom etish', home: 'O‘z xonamga o‘tish', make: 'O‘z xonangizni yarating', hide: 'Xat yashirish' },
  back: 'Orqaga', close: 'Yopish',
  lettersTitle: 'Xatlar', found: 'Topilgan', notFound: 'Hali topilmagan', hiddenSomewhere: 'xonada yashirinib turibdi',
  lettersEmpty: 'Hozircha xat yo‘q. Havolani ulashing: do‘stlaringiz xat yashiradi.',
  openLetters: 'Ochiq xatlar', openEmpty: 'Hozircha hammaga ochiq xat yo‘q.', mine: 'Siz yashirgan',
  guestsTitle: 'Mehmonlar daftari', guestsEmpty: 'Hozircha mehmon kelmadi. Havolani ulashing, do‘stlaringizni kuting.',
  guestsEmptyGuest: 'Siz birinchi mehmonsiz!',

  from: name => `${name} yozgan`,
  keepSearching: 'Yana qidirish', backToRoom: 'Xonaga qaytish', more: 'Xat bilan nima qilamiz?',
  del: 'O‘chirish', block: 'Bloklash',
  delAsk: 'Xat butunlay o‘chirilsinmi?', delBothAsk: 'Xat ham, javobingiz ham butunlay o‘chirilsinmi? Do‘stingiz javobni hali o‘qimagan bo‘lishi mumkin.', delYes: 'Ha, o‘chirilsin', no: 'Yo‘q',
  blockAsk: name => `${name} bloklansinmi? Uning ismi bilan yozgan hamma xatlari ham o‘chadi va u xonangizga boshqa kira olmaydi.`, blockYes: 'Ha, bloklansin',
  delUnreadAsk: name => `${ning(name)} xati o‘qilmasdan o‘chirilsinmi? Uni qaytarib bo‘lmaydi.`,
  takeBack: 'Qaytarib olish', takeBackAsk: 'Xatingizni qaytarib olasizmi? U xonadan butunlay yo‘qoladi.', takeBackYes: 'Ha, qaytarib olaman',
  takenBack: 'Xatingizni qaytarib oldingiz.', foundFirst: 'Xatingiz allaqachon topilibdi. Endi uni qaytarib bo‘lmaydi.', isFound: 'topildi',
  reply: 'Javob yozish', replyTitle: 'Javobingiz', replyTo: name => `${ning(name)} xatiga javob`, replyToAnon: 'Anonim xatga javob', replyPlaceholder: 'Javobingizni yozing…', replyMissing: 'Avval javob yozing', send: 'Yuborish',
  replyAnonTold: 'Javobingiz xatni yozgan odamga boradi. Kimligi sizga ko‘rsatilmaydi.', replyAt: at => `yuborildi: ${at}`, replyOf: name => `${ning(name)} javobi`, hasReply: 'javob keldi',
  newsReply: name => `${name} xatingizga javob yozdi!`, replyWaits: 'Xatingizga javob keldi. Ruxsat bersangiz, bot uni sizga yuboradi.',
  deleted: 'Xat o‘chirildi.', blocked: name => `${name} bloklandi.`,

  settingsTitle: 'Sozlamalar', on: 'Yoqilgan', off: 'O‘chirilgan',
  quality: 'Tasvir sifati', qualities: { low: 'Yengil', mid: 'O‘rtacha', high: 'Yuqori' },
  camSpeed: 'Kamera tezligi', camSpeeds: ['Sekin', 'O‘rtacha', 'Tez'],
  notify: 'Yangi xat haqida xabar', notifyAsk: 'Ruxsat berish', notifyOn: 'Yoqilgan', notifyNo: 'Brauzer ruxsat bermadi',
  editMe: 'Ism va avatarni o‘zgartirish',
  onlyTelegram: 'Faqat Telegramdan mehmonlar', onlyTelegramHint: 'Brauzerdan kirganlar xat yashira olmaydi',
  seenBy: 'O‘yin egasi kimlar kirganini ko‘radi: ismi, Telegramdagi ismi, rasmi, @username’i, Telegram ID’si, qaysi kunlari kirgani, xonasi, undagi xatlar soni va nechtasi topilgani. Xatlar va javoblar matni, anonim xatni kim yozgani unga ko‘rsatilmaydi. Lekin kirganlarga va xatlar soniga qarab, kim kimga yozganini taxmin qilishi mumkin.',
  careful: 'Ehtiyot bo‘lib bosing',
  newLink: 'Yangi havola', newLinkHint: 'Eski havola ishlamay qoladi', newLinkAsk: 'Xonangizga yangi havola beraylikmi? Eski havola bilan hech kim kira olmaydi. Xatlar joyida qoladi.', newLinkYes: 'Ha, yangi havola',
  newLinkDone: 'Yangi havola tayyor. Uni do‘stlaringizga yuboring: eskisi endi ishlamaydi.',
  clean: 'Brauzer mehmonlarining topilmagan xatlarini o‘chirish', cleanHint: 'Notanishlar juda ko‘p xat yashirib tashlasa', cleanAsk: 'Telegramsiz kirgan mehmonlarning hali topilmagan hamma xatlari o‘chirilsinmi? Ularni qaytarib bo‘lmaydi. Anonim xatlar faqat juda ko‘p bo‘lsa o‘chadi.',
  cleaned: n => n ? `${n} ta xat o‘chirildi.` : 'Bunday xat yo‘q ekan. Hech narsa o‘chmadi.',
  forget: 'Hammasini o‘chirish', forgetHint: room => room ? 'Avatar, xona va hamma xatlar' : 'Avatar va yashirgan xatlaringiz',
  forgetAsk: room => room ? 'Avataringiz, xonangiz va undagi hamma xatlar, do‘stlaringizga yashirgan xatlaringiz ham butunlay o‘chadi. Anonim xatingiz ham yo‘qoladi, shundan uni kim yozgani bilinib qolishi mumkin. Ularni hech qachon qaytarib bo‘lmaydi. Hammasi o‘chirilsinmi?' : 'Avataringiz va siz yashirgan hamma xatlar butunlay o‘chadi. Anonim xatingiz ham yo‘qoladi, shundan uni kim yozgani bilinib qolishi mumkin. Ularni hech qachon qaytarib bo‘lmaydi. Hammasi o‘chirilsinmi?', forgetYes: 'Ha, hammasi o‘chsin',

  guestTitle: host => `Siz ${ning(host)} xonasidasiz`,
  guestCount: n => n ? `Bu yerda ${n} ta xat yashirilgan.` : 'Bu yerda hali xat yo‘q. Birinchi bo‘lib yashiring!',
  hide: 'Xat yashirish', walk: 'Xonani aylanish',
  aim: 'Belgini kerakli joyga to‘g‘rilang yoki o‘sha joyga bosing.', aimFar: 'Joy topilmadi. Biror narsaga yaqinroq boring.', here: 'Shu yerga',
  writeTitle: 'Xatingiz', writePlaceholder: 'Yangi yil tilaklaringizni yozing…', sign: 'Imzo', color: 'Konvert rangi',
  colors: ['Qizil', 'Yashil', 'Ko‘k', 'Tilla', 'Pushti', 'Oq'],
  everybody: 'Hammaga ochiq', everybodyHint: 'Topilgach, boshqa mehmonlar ham o‘qiy oladi', next: 'Davom etish', otherPlace: 'Boshqa joy',
  textMissing: 'Avval xat yozing', left: n => `Yana ${n} ta belgi`,
  confirmTitle: 'Shu yerga yashiramizmi?', confirmYes: 'Yashirish', sending: 'Yuborilmoqda…', editText: 'Xatni tuzatish',
  sentTitle: 'Yuborildi!', sentText: host => `${ga(host)} xabar ketdi. Endi u xatingizni qidiradi.`, sentLocal: 'Xat yashirildi.',
  makeOwn: 'O‘z xonangizni yarating', another: 'Yana bitta yashirish', stay: 'Xonada qolish',

  newsTitle: 'Sizga yangi xat yashirildi', newsFrom: name => `Mehmon: ${name}`, search: 'Qidirish', newsMany: n => n > 1 ? `Sizga ${n} ta yangi xat yashirildi` : 'Sizga yangi xat yashirildi',
  leaveAsk: 'Avval xatingizni yashirasizmi?', leaveText: 'Yozayotgan xatingiz hali yashirilmadi. O‘z xonangizga o‘tsangiz, u yo‘qoladi.', leaveNo: 'Xatga qaytish', leaveYes: 'Xonamga o‘tish',
  newsOpened: name => `${name} xatingizni topdi va o‘qidi!`,
  telegramTitle: 'Xat Telegram orqali yashiriladi', telegramText: host => `${ning(host)} xonasiga faqat Telegram orqali kirgan mehmonlar xat yashiradi. Bu yerda esa xonani bemalol aylanib ko‘ring.`,
  telegramAsk: 'Xona egasidan Telegram havolasini so‘rang.', openTelegram: 'Telegramda oching',
  cannotLeave: 'Bu xonaga xat yashirib bo‘lmaydi.', roomFull: 'Bu xona xatlarga to‘lib ketdi.', guestFull: 'Siz bu yerga yetarlicha xat yashirdingiz.', tooMany: 'Birozdan keyin yana yashirsangiz bo‘ladi.',
  momiq: 'Momiq',
  welcome: name => `Salom, ${name}!\n\nMen Momiqman, shu archadagi eski o‘yinchoqman. Birinchi xatni topdingiz!\n\nDo‘stlaringiz yashirgan xatlarni ham shunday topasiz: yulduz o‘ngga siljisa, xat yaqin.\n\nEndi xonangiz havolasini ulashing. Yangi yilingiz muborak!`,
  someone: 'Mehmon',
  // letters with a name and without
  byName: 'Ismim bilan', anon: 'Anonim', anonLetter: 'Anonim xat', anonMark: 'anonim', letterCount: n => `${n} ta xat`,
  whoAsk: 'Xat kimdan ekani ko‘rinsinmi?', whoMissing: 'Tanlang: ismingiz bilanmi yoki anonimmi?',
  nameTold: a => !a ? 'Xona egasi ismingiz va avataringizni ko‘radi.' : `Xona egasi ismingiz, avataringiz va Telegramingizni ko‘radi: ${a.username ? '@' + a.username : a.name}`,
  anonTold: 'Xona egasi ham, mehmonlar ham kim yozganini ko‘rmaydi.',
  accountOf: username => `Telegramda yozish: @${username}`, inTelegram: name => `Telegramda: ${name}`,
  sentBefore: anon => `Xat oldingi urinishdayoq yetib borgan ekan, ${anon ? 'anonim holda' : 'ismingiz bilan'}. Keyingi o‘zgarishlar unga kirmadi. Uni «Xatlar» ro‘yxatidan qaytarib olib, yangisini yozishingiz mumkin.`,
  sentAnon: host => `${ga(host)} anonim xat haqida xabar ketdi. Kim yozganini u ko‘rmaydi.`,
  delAnonAsk: 'Anonim xat o‘qilmasdan o‘chirilsinmi? Uni qaytarib bo‘lmaydi.',
  blockAnonAsk: 'Bu xatni yozgan odam bloklansinmi? Uning anonim xatlari o‘chadi va u xonangizga boshqa kira olmaydi. Kimligi ko‘rsatilmaydi.', blockedAnon: 'Xatni yozgan odam bloklandi.',
};
