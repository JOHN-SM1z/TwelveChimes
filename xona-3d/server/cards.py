"""The picture of a letter, or the invitation into a room, on its way out: into a chat or a channel of whoever shows it, or onto his phone for a story. Used by server.py; Python 3.9+, standard library only.

The picture is drawn in the page (web/js/card.js). Here it is never looked into and never written to the disk or the database: Telegram gets it for the person who sent it, nobody else;
and a picture for his phone lies in memory for some minutes under an address that nobody can guess."""
import concurrent.futures, hashlib, json, secrets, threading, time
from urllib.parse import urljoin
from bot import Failed, Telegram, words

# Russian: nothing that would need to know whether it is a man or a woman
WORDS = {
    'uz': {'found': '🎄 Xonamdan xat topdim!', 'mine': '🎄 Yashirgan xatimni topishdi!', 'too': 'Menga aytolmagan gapingiz bormi? Xatga yozib, xonamga yashiring.', 'play': 'Siz ham o‘ynab ko‘ring.', 'hide': 'Xat yashirish', 'channel': 'Momiq kanali', 'story': 'Story uchun rasm. Uni galereyaga saqlab, Instagram’da story qiling.', 'link': 'Story’ga qo‘yish uchun havola:'},
    'ru': {'found': '🎄 В моей комнате нашлось письмо!', 'mine': '🎄 Моё письмо нашли!', 'too': 'Не решались мне что-то сказать? Напишите письмо и спрячьте у меня.', 'play': 'Сыграйте и вы.', 'hide': 'Спрятать письмо', 'channel': 'Канал Momiq', 'story': 'Картинка для сторис. Сохраните её в галерею и выложите в Instagram.', 'link': 'Ссылка для сторис:'},
    'en': {'found': '🎄 I found a letter in my room!', 'mine': '🎄 They found my letter!', 'too': 'Something you could never say to me? Put it in a letter and hide it in my room.', 'play': 'Come and play too.', 'hide': 'Hide a letter', 'channel': 'Momiq channel', 'story': 'A picture for your story. Save it to your gallery and post it on Instagram.', 'link': 'A link for your story:'},
}
MOST, BYTES, EACH = 400, 160 << 20, 3                  # how many pictures for phones lie here at most, and how much in all; of one person only the newest (every new room on Android sends its invitation ahead)
AGAIN = 600                                 # so long the same picture is not sent into his chat a second time

class Cards:
    KEEP = 900                               # seconds a picture for the phone lies here
    def __init__(self, config):
        self.c = config; self.tg = Telegram(config.telegram_api, config.bot_token); self.lock = threading.Lock(); self.files = {}; self.sent = {}
    def link(self, room):
        """The way to his room, as api.js makes it; without one to the game."""
        return f"https://t.me/{self.c.bot_username}{'/' + self.c.bot_app if self.c.bot_app else ''}" + (f'?startapp=r_{room}' if room else '')
    def door(self, room, lang):
        """The same way for the "Link" sticker of a story: our own page (web/t.html), which opens Telegram out of Instagram's browser. As api.js makes it."""
        if not self.c.app_url.startswith('https://'): return self.link(room)
        return urljoin(self.c.app_url, '/t' + (f'/{room}' if room else '')) + (f'?l={lang}' if lang in ('ru', 'en') else '')
    def send(self, who, data, caption, markup):
        """Into his own chat with the bot, without a sound. -> the picture's name at Telegram"""
        now = time.monotonic(); key = (who, hashlib.sha256(data + json.dumps([caption, markup]).encode()).digest())
        with self.lock:
            self.sent = {k: v for k, v in self.sent.items() if now - v[1] < AGAIN}; was = self.sent.get(key); name = concurrent.futures.Future()
            if not was and len(self.sent) < 5000: self.sent[key] = name, now
        if was:                                                                 # pressed twice: the second one waits for the first
            try: return was[0].result(40)
            except concurrent.futures.TimeoutError: raise Failed(0)
        try: name.set_result(self.photo(who, data, caption, markup)); return name.result()
        except Exception as e:
            with self.lock: self.sent.pop(key, None)
            name.set_exception(e); raise
    def photo(self, who, data, caption, markup):
        edge = secrets.token_hex(16); fields = {'chat_id': str(who), 'caption': caption, 'disable_notification': 'true', **({'reply_markup': json.dumps(markup)} if markup else {})}
        body = b''.join(f'--{edge}\r\nContent-Disposition: form-data; name="{k}"\r\n\r\n{v}\r\n'.encode() for k, v in fields.items()) + f'--{edge}\r\nContent-Disposition: form-data; name="photo"; filename="momiq.jpg"\r\nContent-Type: image/jpeg\r\n\r\n'.encode() + data + f'\r\n--{edge}--\r\n'.encode()
        out = self.tg.upload('sendPhoto', body, f'multipart/form-data; boundary={edge}'); return max(out['photo'], key=lambda p: p.get('width', 0) * p.get('height', 0))['file_id']
    def post(self, who, lang, room, mine, data):
        """For a chat or a channel. sent: it lies in his chat with the bot, from where he can pass it on in any Telegram. id: Telegram will let him choose where (WebApp.shareMessage); None when it will not."""
        W = WORDS.get(lang) or WORDS['uz']; caption = W['mine' if mine else 'found'] + '\n' + W['too' if room else 'play']; markup = {'inline_keyboard': [[{'text': W['hide'] if room else words(lang)['open'], 'url': self.link(room)}], *([[{'text': W['channel'], 'url': 'https://t.me/' + self.c.channel}]] if self.c.channel else [])]}      # only links: any other button would be lost when he passes it on
        name = self.send(who, data, caption, markup)
        try: got = self.tg.call('savePreparedInlineMessage', {'user_id': who, 'result': {'type': 'photo', 'id': secrets.token_hex(8), 'photo_file_id': name, 'caption': caption, 'reply_markup': markup}, 'allow_user_chats': True, 'allow_group_chats': True, 'allow_channel_chats': True}); return {'sent': True, 'id': got['id']}
        except (Failed, KeyError, TypeError) as e: return {'sent': True, 'id': None, 'why': getattr(e, 'about', '')}
    def story(self, who, lang, room, data):
        """For a Telegram that cannot save files: into his chat, from where he keeps it himself."""
        W = WORDS.get(lang) or WORDS['uz']; self.send(who, data, f"{W['story']}\n\n{W['link']}\n{self.door(room, lang)}", None); return {'sent': True}
    def keep(self, who, data):
        """For his phone. -> the address, good for a quarter of an hour and for more than one request: phones ask twice."""
        self.tidy(); now = time.monotonic(); name = secrets.token_urlsafe(24)
        with self.lock:
            for old in [k for k, v in self.files.items() if v[2] == who][:-(EACH - 1)]: del self.files[old]
            while self.files and (len(self.files) >= MOST or sum(len(v[0]) for v in self.files.values()) + len(data) > BYTES): del self.files[next(iter(self.files))]
            self.files[name] = data, now + self.KEEP, who
        return {'url': f'/card/{name}.jpg'}
    def tidy(self):
        now = time.monotonic()
        with self.lock: self.files = {k: v for k, v in self.files.items() if now < v[1]}
    def forget(self, who):
        """He has deleted himself."""
        with self.lock: self.files = {k: v for k, v in self.files.items() if v[2] != who}; self.sent = {k: v for k, v in self.sent.items() if k[0] != who}
    def get(self, name):
        with self.lock: f = self.files.get(name)
        return f[0] if f and time.monotonic() < f[1] else None
