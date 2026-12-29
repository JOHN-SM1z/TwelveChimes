// Uzbek, Latin. o‘ g‘ = U+2018, tutuq belgisi ’ = U+2019. The same keys as in ru.js and en.js.

const cyr = s => /[\u0400-\u04FF]$/.test(s);
const last = s => s.slice(-1).toLowerCase();
/** Alining, Дилшоднинг */
const ning = n => n + (cyr(n) ? 'нинг' : 'ning');
/** Aliga, Malikka, Shafiqqa, Дилшодга */
const ga = n => { const l = last(n); return cyr(n) ? n + (l === 'к' ? 'ка' : l === 'қ' ? 'қа' : 'га') : n + (l === 'k' ? 'ka' : l === 'q' ? 'qa' : 'ga'); };

const MONTHS = ['yanvar', 'fevral', 'mart', 'aprel', 'may', 'iyun', 'iyul', 'avgust', 'sentabr', 'oktabr', 'noyabr', 'dekabr'];

export default {
  when: (ago, time, day, month) => ago === 0 ? `bugun, ${time}` : ago === 1 ? `kecha, ${time}` : `${day}-${MONTHS[month]}, ${time}`,
  language: 'Til',
  game: 'Yangi yil xonasi',
  // the story: three pictures in the time he waits anyway
  storyGuest: host => ['Siz xat yashirasiz', `${[...host].length > 14 ? 'Do‘stingiz' : host} xatni qidiradi`, 'Topib, o‘qiydi'],
  storyOwner: ['Do‘stingiz xat yashiradi', 'Siz xatni qidirasiz', 'Topib, o‘qiysiz'],
  begin: 'Boshlash',
  loadingLabel: 'Xona yuklanmoqda',
  turnPhone: 'Telefonni yonboshlating',
  widen: 'Oynani kengaytiring: xona kattaroq ko‘rinadi.',
  errorTitle: 'Xona ochilmadi',
  errorNet: 'Internet aloqasini tekshirib, yana bir marta urinib ko‘ring.',
  error3d: 'Bu qurilma 3D xonani ko‘rsata olmadi. Boshqa brauzerda ochib ko‘ring.', error3dLost: 'Qurilma xonani ko‘rsatishdan to‘xtadi. Qayta urinib ko‘ring.', goneTitle: 'Xona ko‘rinmay qoldi',
  errorRoom: 'Bu havola endi ishlamaydi. Do‘stingizdan yangisini so‘rang.', linkGone: 'Bu havola endi ishlamaydi.',
  errorBlocked: 'Bu xonaga kirib bo‘lmaydi.',
  retry: 'Qayta urinish',
  ownRoomInstead: 'O‘z xonamga o‘tish',
  failed: 'Hozircha bo‘lmadi. Yana bir marta urinib ko‘ring.',

  makerTitle: 'Qahramoningizni yasang',
  dress: 'Kiyintirish',
  makerEdit: 'Ism va qahramon',
  name: 'Ismingiz', namePlaceholder: 'Ismingizni yozing', nameMissing: 'Avval ismingizni yozing',
  random: 'Tasodifiy', done: 'Tayyor', save: 'Saqlash', cancel: 'Bekor qilish',
  turn: 'Aylantirib ko‘rish uchun suring',

  roomTitle: name => `${ning(name)} xonasi`,
  noteDefault: 'Xush kelibsiz! Aytolmagan gapingizni shu yerga yashiring.', noteBrief: 'Xush kelibsiz! Aytolmagan gapingizni shu yerga yozing.', noteOld: 'Xush kelibsiz! Menga xat yashirib keting.', // the usual one until December 29: rooms that still have it say the new one
  readyTitle: 'Endi do‘stlaringizni chaqiring', invite: 'Do‘stlarni chaqirish',
  readyText: 'Do‘stlaringiz yuzingizga aytolmagan gapini yashiradi, siz qidirib topasiz.',
  waitTitle: 'Endi kutamiz!', wait: bot => bot ? 'Kimdir xat yashirsa, bot sizga yozadi.' : 'Kimdir xat yashirsa, shu yerda aytamiz.',
  noteLabel: 'Mehmonlarga so‘zingiz',
  share: 'Havolani ulashish', look: 'Xonani ko‘rish',
  copied: 'Havola nusxalandi. Do‘stlaringizga yuboring.', copy: 'Nusxalash', copyFailed: 'Nusxalab bo‘lmadi. Havolani bosib turib, o‘zingiz nusxalang.',
  copyByHand: 'Havolani nusxalab, do‘stlaringizga yuboring:',
  localNote: 'Sinov rejimi: xona va xatlar faqat shu qurilmada saqlanadi.',

  hiddenCount: n => `Yashirilgan xatlar: ${n}`, menu: 'Menyu', places: 'Joylar', placesTitle: 'Qayerga o‘tamiz?',
  open: 'Ochish', read: 'O‘qish',
  temp: ['Sovuq', 'Salqin', 'Iliq', 'Issiq', 'Juda issiq'],
  tempLabel: 'Xatgacha',
  // what there is to do now: one line (app.js, toDo())
  walkHow: 'Yurish uchun suring', walkKeys: 'W A S D: yurish  ·  sichqoncha: qarash  ·  probel: sakrash',
  first: 'Ana xat! Unga boring.', firstAway: 'Shu atrofda bitta xat bor. Toping!', firstTap: 'Xatga bosing',
  goal: (n, name) => n > 1 ? `Xonangizda ${n} ta xat bor. Toping!` : name ? `${name} xat yashirdi. Toping!` : 'Sizga xat yashirildi. Toping!',
  climbHow: 'Istalgan narsa tomon yuring: tirmashib chiqasiz',
  placesHow: 'Boshqa joydan qidiring',
  eye: 'Qarash', jump: 'Sakrash', eyeLabel: 'Atrofga qarash', eyeBack: 'Qaytish', eyeHow: 'Qaytish uchun ko‘zni yana bosing',
  hintToy: 'Joystikni suring: tebranasiz. Sakrash: qo‘yib yuborib, uchasiz.', hintToyKeys: 'W A S D: tebranasiz. Probel: qo‘yib yuborib, uchasiz.',
  tryGuest: 'Mehmon bo‘lib sinash',
  allFound: 'Hamma xatlar topildi!',

  menuItems: { letters: 'Xatlar', guests: 'Mehmonlar daftari', share: 'Havolani ulashish', places: 'Joylar', settings: 'Sozlamalar', resume: 'Davom etish', home: 'O‘z xonamga o‘tish', make: 'O‘z xonangizni yarating', hide: 'Xat yashirish', how: 'Qanday o‘ynaladi?', full: 'To‘liq ekran', window: 'To‘liq ekrandan chiqish' },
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
  visit: 'Unga xat yashirish', visiting: 'Kirilyapti…', visitShut: 'Hozir uning xonasiga kirib bo‘lmaydi.',
  reply: 'Javob yozish', replyTitle: 'Javobingiz', replyTo: name => `${ning(name)} xatiga javob`, replyToAnon: 'Anonim xatga javob', replyPlaceholder: 'Javobingizni yozing…', replyMissing: 'Avval javob yozing', send: 'Yuborish',
  replyAnonTold: 'Javobingiz xatni yozgan odamga boradi. Kimligi sizga ko‘rsatilmaydi.', replyAt: at => `yuborildi: ${at}`, replyOf: name => `${ning(name)} javobi`, hasReply: 'javob keldi',
  newsReply: name => `${name} xatingizga javob yozdi!`, replyWaits: 'Xatingizga javob keldi. Ruxsat bersangiz, bot uni sizga yuboradi.',
  deleted: 'Xat o‘chirildi.', blocked: name => `${name} bloklandi.`,

  settingsTitle: 'Sozlamalar', on: 'Yoqilgan', off: 'O‘chirilgan',
  quality: 'Tasvir sifati', qualities: { low: 'Yengil', mid: 'O‘rtacha', high: 'Yuqori' },
  camSpeed: 'Kamera tezligi', camSpeeds: ['Sekin', 'O‘rtacha', 'Tez'],
  notify: 'Yangi xat haqida xabar', notifyAsk: 'Ruxsat berish', notifyOn: 'Yoqilgan', notifyNo: 'Brauzer ruxsat bermadi',
  editMe: 'Ism va qahramonni o‘zgartirish',
  onlyTelegram: 'Faqat Telegramdan mehmonlar', onlyTelegramHint: 'Brauzerdan kirganlar xat yashira olmaydi',
  seenBy: 'O‘yin egasi kimlar kirganini ko‘radi: ismi, Telegramdagi ismi, rasmi, @username’i, Telegram ID’si, qaysi kunlari kirgani, xonasi, undagi xatlar soni va nechtasi topilgani. Xatlar va javoblar matni, anonim xatni kim yozgani unga ko‘rsatilmaydi. Lekin kirganlarga va xatlar soniga qarab, kim kimga yozganini taxmin qilishi mumkin.',
  careful: 'Ehtiyot bo‘lib bosing',
  newLink: 'Yangi havola', newLinkHint: 'Eski havola ishlamay qoladi', newLinkAsk: 'Xonangizga yangi havola beraylikmi? Eski havola bilan hech kim kira olmaydi. Xatlar joyida qoladi.', newLinkYes: 'Ha, yangi havola',
  newLinkDone: 'Yangi havola tayyor. Uni do‘stlaringizga yuboring: eskisi endi ishlamaydi.',
  clean: 'Brauzer mehmonlarining topilmagan xatlarini o‘chirish', cleanHint: 'Notanishlar juda ko‘p xat yashirib tashlasa', cleanAsk: 'Telegramsiz kirgan mehmonlarning hali topilmagan hamma xatlari o‘chirilsinmi? Ularni qaytarib bo‘lmaydi. Anonim xatlar faqat juda ko‘p bo‘lsa o‘chadi.',
  cleaned: n => n ? `${n} ta xat o‘chirildi.` : 'Bunday xat yo‘q ekan. Hech narsa o‘chmadi.',
  forget: 'Hammasini o‘chirish', forgetHint: room => room ? 'Qahramon, xona va hamma xatlar' : 'Qahramon va yashirgan xatlaringiz',
  forgetAsk: room => room ? 'Qahramoningiz, xonangiz va undagi hamma xatlar, do‘stlaringizga yashirgan xatlaringiz ham butunlay o‘chadi. Anonim xatingiz ham yo‘qoladi, shundan uni kim yozgani bilinib qolishi mumkin. Ularni hech qachon qaytarib bo‘lmaydi. Hammasi o‘chirilsinmi?' : 'Qahramoningiz va siz yashirgan hamma xatlar butunlay o‘chadi. Anonim xatingiz ham yo‘qoladi, shundan uni kim yozgani bilinib qolishi mumkin. Ularni hech qachon qaytarib bo‘lmaydi. Hammasi o‘chirilsinmi?', forgetYes: 'Ha, hammasi o‘chsin',

  hide: 'Xat yashirish', guestHint: 'Ismingizni ko‘rsatmasangiz ham bo‘ladi', walk: 'Xonani aylanish',
  aim: 'Qayerga yashiramiz? O‘sha joyga bosing.', aimFar: 'Juda uzoq. Yaqinroq boring.', aimNot: 'Bu yerda turmaydi. Yoniga bosing.',
  writeTitle: 'Xatingiz', writePlaceholder: 'Yangi yil tilaklaringizni yozing…', writeHook: 'Ko‘pdan beri aytmoqchi edimki…', sign: 'Imzo', color: 'Konvert rangi',
  colors: ['Qizil', 'Yashil', 'Ko‘k', 'Tilla', 'Pushti', 'Oq'],
  everybody: 'Boshqalar ham o‘qisin', next: 'Endi yashiramiz', otherPlace: 'Boshqa joy',
  textMissing: 'Avval xat yozing', left: n => `Yana ${n} ta belgi`,
  confirmTitle: 'Shu yerga yashiramizmi?', confirmYes: 'Yashirish', sending: 'Yuborilmoqda…', editText: 'Xatni tuzatish',
  sentTitle: 'Yuborildi!', sentText: (host, bot) => `Endi ${host} xatingizni qidiradi.` + (bot ? ' Javob yozsa, bot sizga yetkazadi.' : ''), sentLocal: 'Xat yashirildi.',
  another: 'Yana bitta yashirish', stay: 'Xonada qolish',

  newsTitle: 'Sizga yangi xat yashirildi', newsFrom: name => `Mehmon: ${name}`, search: 'Qidirish', newsMany: n => n > 1 ? `Sizga ${n} ta yangi xat yashirildi` : 'Sizga yangi xat yashirildi',
  leaveAsk: 'Avval xatingizni yashirasizmi?', leaveText: 'Yozayotgan xatingiz hali yashirilmadi. O‘z xonangizga o‘tsangiz, u yo‘qoladi.', leaveNo: 'Xatga qaytish', leaveYes: 'Xonamga o‘tish',
  newsOpened: name => `${name} xatingizni topdi va o‘qidi!`,
  telegramTitle: 'Xat Telegram orqali yashiriladi', telegramText: host => `${ning(host)} xonasiga faqat Telegram orqali kirgan mehmonlar xat yashiradi. Bu yerda esa xonani bemalol aylanib ko‘ring.`,
  telegramAsk: 'Xona egasidan Telegram havolasini so‘rang.', openTelegram: 'Telegramda oching',
  cannotLeave: 'Bu xonaga xat yashirib bo‘lmaydi.', roomFull: 'Bu xona xatlarga to‘lib ketdi', fullText: 'Hozircha yangi xat sig‘maydi. Keyinroq yana kirib ko‘ring.', fullKept: 'Hozircha yangi xat sig‘maydi. Xatingiz shu qurilmada saqlanadi: keyinroq kirib yuboring.', myRoomFull: 'Xonangizga yangi xat sig‘maydi. Xatlarni toping yoki eskilarini o‘chiring.', guestFull: 'Siz bu yerga yetarlicha xat yashirdingiz', tooMany: 'Birozdan keyin yana yashirsangiz bo‘ladi.',
  momiq: 'Momiq',
  welcome: name => `Salom, ${name}!\nMen Momiqman, shu archadagi eski o‘yinchoqman. Birinchi xatni topdingiz!\n\nDo‘stlaringiz yashirgan xatlarni ham shunday topasiz: ekran tepasidagi yulduz o‘ngga siljisa, xatga yaqinlashyapsiz.\n\nYangi yilingiz muborak!`,
  someone: 'Mehmon',
  // the short way of a guest (app.js, writeHere): write, send, his own room
  sendAnon: 'Anonim yuborish', sendAnonHint: host => `${host} kim yozganini ko‘rmaydi`, sendNamed: 'Ismim bilan yuborish', sendNamedHint: me => `Ko‘rinadi: ${me}`, sendNamedAsk: 'Ismingizni yozasiz',
  briefHow: host => `Xatni xonaga o‘zimiz yashiramiz. ${host} uni qidirib topadi va do‘stlariga ko‘rsatishi mumkin.`, guessTold: 'Kimligingizni taxmin qilishi ham mumkin: siz uning xatidan keldingiz.', hideSelf: 'Joyini o‘zim tanlayman',
  waitsTitle: 'Xatingiz hali topilmadi', ownWhy: 'Endi navbat sizniki: do‘stlaringiz sizga ham yozsin.', openOwn: 'O‘z xonamni ochish', opening: 'Ochilyapti…', anotherLetter: 'Yana xat yozish',
  mineTitle: 'Xonangiz tayyor!', enterOwn: 'Xonamga kirish', mineText: 'Havolani do‘stlaringizga yuboring: ular xat yashiradi, siz qidirib topasiz.', whoText: 'Uni xonangizga kirgan do‘stlaringiz ko‘radi.', whoNotSent: 'Yuborgan xatingizga qo‘shilmaydi.', yours: 'Bu sizning xonangiz.',
  // letters with a name and without
  byName: 'Ismim bilan', anon: 'Anonim', anonLetter: 'Anonim xat', anonMark: 'anonim', letterCount: n => `${n} ta xat`,
  whoAsk: 'Xat kimdan ekani ko‘rinsinmi?', whoMissing: 'Tanlang: ismingiz bilanmi yoki anonimmi?',
  nameTold: a => !a ? 'Xona egasi ismingiz va qahramoningizni ko‘radi, xatni do‘stlariga ko‘rsata oladi, xonangizga xat yashira oladi.' : `Xona egasi ismingiz, qahramoningiz va Telegramingizni (${a.username ? '@' + a.username : a.name}) ko‘radi, xatni do‘stlariga ko‘rsata oladi, xonangizga xat yashira oladi.`,
  anonTold: via => 'Xona egasi ham, mehmonlar ham kim yozganini ko‘rmaydi. Xatning o‘zini esa egasi do‘stlariga ko‘rsata oladi.' + (via ? ' Lekin egasi taxmin qilishi mumkin: siz uning xatidan keldingiz.' : ''),
  accountOf: username => `Telegramda yozish: @${username}`, inTelegram: name => `Telegramda: ${name}`,
  sentBefore: (anon, page) => `Xat oldingi urinishdayoq yetib borgan ekan, ${anon ? 'anonim holda' : 'ismingiz bilan'}. Keyingi o‘zgarishlar unga kirmadi. ${page ? 'Uni qaytarib olish uchun «Xonani aylanish»ni bosing, keyin menyudan «Xatlar»ni oching.' : 'Uni «Xatlar» ro‘yxatidan qaytarib olib, yangisini yozishingiz mumkin.'}`,
  sentAnon: (host, bot) => `Endi ${host} xatingizni qidiradi. Kim yozganini u ko‘rmaydi.` + (bot ? ' Javob yozsa, bot sizga yetkazadi.' : ''),
  delAnonAsk: 'Anonim xat o‘qilmasdan o‘chirilsinmi? Uni qaytarib bo‘lmaydi.',
  blockAnonAsk: 'Bu xatni yozgan odam bloklansinmi? Uning anonim xatlari o‘chadi va u xonangizga boshqa kira olmaydi. Kimligi ko‘rsatilmaydi.', blockedAnon: 'Xatni yozgan odam bloklandi.',

  // avatar.js: what can be chosen
  parts: {
    kind: ['Kim', { bobo: 'Qorbobo', qiz: 'Qorqiz' }],
    coat: ['To‘n', { red: 'Qizil', blue: 'Moviy', emerald: 'Zumrad', violet: 'Binafsha', gold: 'Oq-oltin', ikat: 'Atlas' }],
    hat: ['Bosh kiyim', { classic: 'Qorbobo qalpog‘i', fur: 'Cho‘girma', doppi: 'Do‘ppi', knit: 'To‘qilgan qalpoq', crown: 'Toj' }],
    beard: ['Soqol', { long: 'Uzun', curly: 'Kalta jingalak', braid: 'O‘rilgan', stache: 'Faqat mo‘ylov' }],
    hair: ['Soch rangi', { white: 'Oq', silver: 'Kumush', copper: 'Mallarang', brown: 'Jigarrang', black: 'Qora' }],
    skin: ['Yuz rangi', { s1: 'Oqish', s2: 'Shaftoli', s3: 'Bug‘doyrang', s4: 'Qoramag‘iz', s5: 'To‘q' }],
    eyes: ['Ko‘z rangi', { blue: 'Moviy', brown: 'Jigarrang', green: 'Yashil', grey: 'Kulrang', honey: 'Asalrang' }],
    extra: ['Qo‘shimcha', { none: 'Yo‘q', glasses: 'Ko‘zoynak', scarf: 'Sharf', sack: 'Sovg‘a qopi', star: 'Yulduz nishon' }],
  },
  // data/places.json, by id
  placeNames: { archa: 'Archa tagi', sovga: 'Katta sovg‘a', javon: 'Shisha javon', stol: 'Bayram dasturxoni', deraza: 'Deraza oldi', kreslo: 'Kreslo', televizor: 'Televizor yoni', uchi: 'Archa uchi' },
  // api.js: what may go wrong, by its code
  // the picture of a letter, for a story or a channel
  show: 'Ulashish', showTitle: 'Do‘stlaringizga ko‘rsating', showAlt: 'Xat rasmi',
  // the way into his room: a picture for a story, a chat in Telegram, the bare link
  inviteAlt: 'Taklif rasmi', inviteText: 'Xatga yozib, xonamga yashiring. Ismsiz ham mayli.', inviteTell: 'Xatga yozib, Yangi yil xonamga yashiring, qidirib topaman. Ismsiz ham mayli.', ourChannel: name => `Momiq kanali: @${name}`, inviteCall: 'Xatni shu yerga yashiring', otherHook: 'Boshqa savol',
  hooks: ['Yuzimga aytolmagan gapingiz bormi?', 'Menga bitta sir aytib keting…', 'Menga aytolmagan rahmat yoki uzringiz bormi?', 'Men qanaqaman? Rostini ayting!'], // the first is the idea itself; the dice on the picture turns to the others
 
  friendsHint: 'do‘st, guruh yoki kanal', copyLink: 'Havolani nusxalash', copyHint: 'boshqa ilovalar uchun',
  showText: 'Story’ga «Ссылка» (Link) stikerini ham qo‘ying: havolangiz o‘zi nusxalanadi.', showMaking: 'tayyorlanmoqda…', showReady: 'Rasm tayyor, tugmani yana bir marta bosing.',
  showNow: 'yana bir marta bosing', showLater: m => `Ko‘p rasm yubordingiz. ${m} daqiqadan keyin yana urinib ko‘ring.`,
  showSafe: 'Rasm faqat siz tanlagan joyga ketadi.', storyReady: 'tayyor rasm bilan', storyHint: 'Instagram’ni, keyin Story’ni tanlang', toChannel: 'Telegram kanali',
  channelHint: 'yoki guruh, do‘stlar', openBot: 'Botni ochish', storyOpened: 'Brauzerda «Instagram’ga joylash»ni bosing. Ochilmasa, rasmni botdan oling.', toBot: 'Botdan olish', linkCopied: 'Havola nusxalandi, uni «Ссылка» (Link) stikeriga qo‘ying.', addLink: link => `Story’ga havolani ham qo‘shing: ${link}`,
  storySaved: 'Rasm saqlandi, Instagram’da story qiling.', storyInChat: 'Rasm va havola botdagi chatingizda. Rasmni saqlab, story qiling.', postSent: 'Yuborildi! Do‘stlaringiz tugma orqali xonangizga kira oladi.', postSentBot: 'Yuborildi! Do‘stlaringiz tugma orqali o‘yinni ochadi.',
  postInChat: 'Rasm botdagi chatingizda turibdi. Uni xohlagan kanalingizga uzatishingiz mumkin.', cardFound: 'Xonamga mana buni yashirishibdi!', cardMine: 'Xatimni topishdi!',
  cardCall: 'Siz ham o‘ynab ko‘ring!',

  errors: {
    no_chat: 'Bot sizga yoza olmayapti. Botda «Start»ni bosing, keyin yana urinib ko‘ring.', telegram: 'Telegram javob bermadi. Birozdan keyin urinib ko‘ring.',
    offline: 'Internet aloqasi uzildi. Yana bir marta urinib ko‘ring.',
    server: 'Serverda nosozlik bor. Birozdan keyin urinib ko‘ring.', busy: 'Hozir juda gavjum. Birozdan keyin urinib ko‘ring.', too_fast: 'Biroz sekinroq: bir necha soniyadan keyin urinib ko‘ring.',
    who: 'Sahifani yangilab, qaytadan kiring.', telegram_off: 'Bu yerda Telegram orqali kirish hali yoqilmagan.', telegram_bad: 'Telegram sizni tanitmadi. O‘yinni yopib, qaytadan oching.', telegram_old: 'O‘yin uzoq ochiq turibdi. Yopib, qaytadan oching.',
    no_room: 'Bu havola endi ishlamaydi. Do‘stingizdan yangisini so‘rang.', no_letter: 'Bu xat topilmadi. Balki u o‘chirilgandir.', no_guest: 'Bunday mehmon topilmadi.', not_owner: 'Buni faqat xona egasi qila oladi.',
    blocked: 'Bu xonaga kirib bo‘lmaydi.', room_full: 'Bu xona xatlarga to‘lib ketdi. Yangi xat sig‘maydi.', guest_full: 'Bu xonaga 10 ta xat yashirdingiz, shunisi yetarli.', too_many_letters: 'Bir soatda 20 tadan ko‘p xat yashirib bo‘lmaydi. Keyinroq davom eting.',
    name_empty: 'Avval ismingizni yozing.', name_long: 'Ism 24 ta belgidan oshmasin.', title_long: 'Xona nomi 40 ta belgidan oshmasin.', note_long: 'So‘zingiz 60 ta belgidan oshmasin.', text_empty: 'Avval xat yozing.', text_long: 'Xat 300 ta belgidan oshmasin.', sign_long: 'Imzo 24 ta belgidan oshmasin.',
    replied: 'Bu xatga avvalroq javob yozgan ekansiz.', only_telegram: 'Bu xonaga faqat Telegram orqali xat yashirsa bo‘ladi.', room_busy: 'Hozir bu xonaga juda ko‘p xat kelyapti. Birozdan keyin urinib ko‘ring.',
    bad_place: 'Bu yerga yashirib bo‘lmaydi. Boshqa joy tanlang.', bad_avatar: 'Qahramonni saqlab bo‘lmadi. Qaytadan yasab ko‘ring.', storage: 'Bu qurilmada saqlash uchun joy qolmadi.',
  },
};
