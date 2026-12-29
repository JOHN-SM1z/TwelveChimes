# Xonalar serveri

Bu papkada uchta narsa bor:

- `server.py`: o‘yin sahifasini beradi, xonalar va xatlarni saqlaydi;
- `bot.py`: Telegram bot. Yangi xat va xatga yozilgan javob haqida xabar yuboradi va `/start` ga javob beradi;
- `test_server.py`: hammasini tekshiradigan sinovlar.

Faqat Python 3.9 yoki undan yangisi kerak. Boshqa hech narsa o‘rnatilmaydi.

## 1. Shu kompyuterda sinab ko‘rish

Loyiha papkasida (`xona-3d`) yozing:

```
python3 server/server.py
```

Keyin brauzerda <http://127.0.0.1:8124> ni oching. To‘xtatish: `Ctrl+C`.

Do‘stingiz bo‘lib kirib ko‘rish uchun: o‘z xonangiz havolasini oching va oxiriga `&as=guest` qo‘shing. Shunda o‘sha kompyuterning o‘zida ikkinchi odam bo‘lasiz. Xat yashiring, birinchi oynada esa darhol yangi xat haqida xabar chiqadi.

Telegram kaliti bo‘lmasa ham o‘yin brauzerda to‘liq ishlaydi, faqat Telegram qismi o‘chiq turadi.

Tekshirish: `python3 server/test_server.py` (oxirida `OK` chiqishi kerak). Sinovlar haqiqiy Telegramga ulanmaydi.

Diqqat: `127.0.0.1` manzili faqat shu kompyuterda ochiladi. Do‘stlaringiz telefondan kirishi uchun 2-bo‘lim kerak.

## 2. Internetga qo‘yish

Kerak bo‘ladi:

- kichik server (VPS): 1–2 vCPU, 2 GB xotira, Ubuntu yoki Debian;
- domen, masalan `xona.example.uz`, va u serverning IP manziliga yo‘naltirilgan bo‘lsin;
- HTTPS. Telegram faqat `https://` manzilni ochadi. Quyidagi Caddy uni o‘zi sozlaydi.

Quyidagi qadamlarni tartib bilan bajaring. `xona.example.uz`, `USER` va `IP` o‘rniga o‘zingiznikini yozing.

**1. Serverda: dasturlar va papkalar.** (Ubuntu 24.04 yoki Debian 12 va undan yangisi. Eskiroq tizimda Caddy’ni [caddyserver.com/docs/install](https://caddyserver.com/docs/install) dagi yo‘l bilan o‘rnating.)

```
sudo apt update && sudo apt install caddy rsync
sudo useradd --system --home /srv/xona --shell /usr/sbin/nologin xona
sudo mkdir -p /srv/xona/server/data /srv/xona-nusxa
sudo chown root:xona /srv/xona /srv/xona/server
sudo chown xona:xona /srv/xona/server/data /srv/xona-nusxa
sudo chmod 700 /srv/xona/server/data /srv/xona-nusxa
```

**2. O‘z kompyuteringizda: fayllarni serverga yuborish.** `xona-3d` papkasida turib:

```
rsync -av --exclude /server/data --exclude /server/.env --exclude /web/test --exclude __pycache__ --exclude .DS_Store web server USER@IP:xona-new/
```

`--exclude` so‘zlarini aynan shunday, boshidagi `/` bilan yozing. Ular sizning kompyuteringizdagi sinov xatlari va sozlamalar serverdagi haqiqiylarini bosib ketmasligi uchun kerak. `/` siz yozilsa, o‘yinning o‘z modellari (`web/data`) ham ko‘chmay qoladi.

**3. Serverda: fayllarni joyiga qo‘yish va sozlash.**

```
sudo rsync -a --chown=root:xona --chmod=D755,F644 ~/xona-new/ /srv/xona/
sudo install -o root -g xona -m 640 /srv/xona/server/.env.example /srv/xona/server/.env
sudo nano /srv/xona/server/.env
```

Ichida `TRUST_PROXY=1` va `APP_URL=https://xona.example.uz/` deb yozing. (nano: `Ctrl+O`, `Enter` saqlaydi, `Ctrl+X` yopadi.)

**4. Doim ishlab turishi (systemd).** `sudo nano /etc/systemd/system/xona.service`:

```
[Unit]
Description=Yangi yil xonasi
After=network-online.target

[Service]
User=xona
WorkingDirectory=/srv/xona
ExecStart=/usr/bin/python3 server/server.py
Restart=always
RestartSec=2
LimitNOFILE=20000
NoNewPrivileges=yes
ProtectSystem=strict
ProtectHome=yes
PrivateTmp=yes
ReadWritePaths=/srv/xona/server/data

[Install]
WantedBy=multi-user.target
```

Bot uchun nusxa oling, unda faqat ikki qator boshqacha:

```
sudo sed 's#server/server.py#server/bot.py#; s/RestartSec=2/RestartSec=30/' /etc/systemd/system/xona.service | sudo tee /etc/systemd/system/xona-bot.service
sudo systemctl daemon-reload
sudo systemctl enable --now xona          # bot keyinroq, 3-bo‘limda yoqiladi
systemctl status xona
```

**5. HTTPS (Caddy).** `sudo nano /etc/caddy/Caddyfile`, ichidagini o‘chirib, shuni yozing:

```
{
    servers {
        timeouts {
            read_header 10s
        }
    }
    log {
        format filter {
            wrap json
            fields {
                request>uri delete
                request>headers>X-Guest delete
                request>headers>Referer delete
            }
        }
    }
}

xona.example.uz {
    reverse_proxy 127.0.0.1:8124 {
        lb_try_duration 10s
    }
}
```

`log` qismi xona havolalari va mehmonlarning maxfiy kalitlari Caddy jurnaliga tushmasligi uchun kerak: busiz Caddy xato bo‘lganda butun so‘rovni yozib qo‘yadi. `lb_try_duration` tufayli server qayta ishga tushayotganda o‘yinchilar xato ko‘rmaydi, bir necha soniya kutadi.

```
caddy validate --config /etc/caddy/Caddyfile
sudo systemctl reload caddy
```

**6. Portlar.** Internetga faqat 80 va 443 ochiq bo‘lsin (va o‘zingiz kiradigan SSH). Ubuntu’da:

```
sudo ufw allow OpenSSH && sudo ufw allow 80,443/tcp && sudo ufw enable
```

Hosting panelida alohida firewall bo‘lsa, u yerda ham 80 va 443 ni oching. 8124-portni ochmang: unga faqat Caddy murojaat qiladi.

**7. Tekshirish.** Telefonda `https://xona.example.uz/` ni oching, xona yarating, ikkinchi telefondan xat yashiring.

### Har kunlik nusxa

`sudo crontab -u xona -e` ga bitta qator qo‘shing:

```
15 4 * * * cd /srv/xona && /usr/bin/python3 server/server.py --backup /srv/xona-nusxa
```

Hafta kunlari bo‘yicha yettita nusxa saqlanadi (`rooms-1.db` dushanba, `rooms-7.db` yakshanba). Vaqti-vaqti bilan ularni boshqa joyga ham ko‘chirib qo‘ying.

### Yangilash

Avval nusxa oling (serverda; xizmatlar ishlab tursa ham, to‘xtagan bo‘lsa ham bo‘laveradi), keyin 2-qadamdagi `rsync` ni o‘z kompyuteringizda, so‘ng buni serverda bajaring:

```
sudo -u xona /usr/bin/python3 /srv/xona/server/server.py --backup /srv/xona-nusxa
sudo rsync -a --chown=root:xona --chmod=D755,F644 ~/xona-new/ /srv/xona/
sudo systemctl restart xona xona-bot
```

Oldingi versiyaning bazasini server yoki bot ishga tushganda o‘zi yangi ko‘rinishga o‘tkazadi: yo hammasi o‘tadi, yo hech narsa o‘zgarmaydi. Oldin olingan nusxalar ham shunday ochiladi.

Fayllarni `/srv/xona` ga boshqa yo‘l bilan (`scp`, `cp`) to‘g‘ridan-to‘g‘ri ko‘chirmang: `rsync` har faylni tayyor bo‘lgach almashtiradi, boshqalari esa yarmi ko‘chgan modelni ham o‘yinchiga berib yuborishi mumkin.

### Nusxadan tiklash

Masalan, juma kungi nusxadan (`rooms-5.db`):

```
sudo ls -l /srv/xona-nusxa
sudo systemctl stop xona xona-bot
sudo mkdir -p -m 700 /srv/xona-eski
sudo sh -c 'mv /srv/xona/server/data/rooms.db* /srv/xona-eski/'
sudo install -o xona -g xona -m 600 /srv/xona-nusxa/rooms-5.db /srv/xona/server/data/rooms.db
sudo systemctl start xona xona-bot
systemctl status xona
```

`cp` emas, aynan `install`: aks holda fayl `root` niki bo‘lib qoladi va server uni ocholmaydi. Hammasi joyida bo‘lsa, `/srv/xona-eski` ni o‘chirib tashlang: unda ham xatlar bor. **Buni do‘stlarni chaqirishdan oldin bir marta mashq qilib ko‘ring.**

### Keyingi bayram

Bot va server yil bo‘yi bitta, xonalar esa har bayramga alohida: bir odam har bir bayram uchun bittadan xona ocha oladi. Hozirgi bayram `.env` dagi `THEME` da turadi, u bo‘sh bo‘lsa, `yangi-yil-2027`. Yozilishi: kichik lotin harflari va raqamlar, so‘zlar orasida `-`, oxirida yil, hammasi ko‘pi bilan 32 belgi, masalan `navroz-2028`. Har yili yangi nom: eski nomni qayta yozsangiz, hamma o‘sha eski xonasiga qaytadi.

```
sudo nano /srv/xona/server/.env          # THEME=navroz-2028
sudo systemctl restart xona xona-bot
sudo journalctl -u xona -n 5             # oxirgi qatorda ko‘rinadi: theme: navroz-2028
```

Odamlarni chaqirishdan oldin shu qatorda bayram nomi va yili to‘g‘ri ekanini tekshiring: nomni keyin tuzatsangiz, hammaga yana yangi, bo‘sh xona ochiladi.

Shundan keyin o‘yinni ochgan odamga yangi xona ochiladi, ismi va avatari o‘zida qoladi. Oldingi xonalar va xatlar ham joyida: ular o‘z havolasi bilan ochiladi, ularga xat yashirsa bo‘ladi, bot ular haqida ham xabar beradi.

**Hozircha almashtirmang:** o‘yin sahifasi hali faqat yangi yil uchun tayyor. Avval `DESIGN.md` dagi «A ROOM FOR EVERY HOLIDAY» bo‘limidagi ishlar qilinishi kerak.

## 3. Telegram bot

Buni bot egasi o‘zi qiladi:

1. Telegramda **@BotFather** ni oching, `/newbot` yuboring, nom va username tanlang.
2. BotFather uzun kalit (token) beradi. **Bu kalit parol bilan teng: uni hech kimga, hech qaysi chatga yozmang.** Uni faqat `server/.env` fayliga qo‘ying: `BOT_TOKEN=...`
3. `BOT_USERNAME=` ga bot username’ini yozing, `@` belgisisiz.
4. Ilovani ulang. Ikki yo‘ldan biri yetarli:
   - `/newapp`: botni tanlang, manzilga `https://xona.example.uz/` ni bering. Oxirida so‘ralgan qisqa nomni `BOT_APP=` ga yozing;
   - yoki Bot Settings → Configure Mini App orqali asosiy ilovani yoqing. Unda `BOT_APP=` bo‘sh qoladi.
5. O‘yinning Telegram kanali bo‘lsa, nomini `CHANNEL=` ga yozing, `@` belgisisiz. U o‘yindan Telegram’ga ulashilgan har bir xabarga qo‘shiladi.
6. Xohlasangiz: Bot Settings → Menu Button ga ham shu manzilni bering.
7. `sudo systemctl restart xona && sudo systemctl enable --now xona-bot`

Tekshirish: botga `/start` yuboring, tugma chiqishi va o‘yin ochilishi kerak.

Kalit begona qo‘lga tushib qolsa: @BotFather → `/revoke`, yangi kalitni `.env` ga yozing (`sudo nano /srv/xona/server/.env`) va `sudo systemctl restart xona xona-bot`. Orada kelgan xatlar haqidagi xabarlar yo‘qolmaydi: bot ularni yangi kalit bilan yuboradi.

Xabarlar qanday boradi:

- faqat ruxsat bergan xona egasiga. Kimdir botni to‘xtatsa, unga boshqa yozilmaydi;
- xat yashirilgach, 3 soniyada boradi, shu orada kelgan xatlar bitta xabarga jamlanadi. Egasi kirib ko‘rmasa, keyingi xabarlar orasida kamida bir daqiqa, beshinchisidan boshlab 10 daqiqa bo‘ladi. Bir kunda 30 tadan oshsa (odamning hamma xonalari birga), soatiga bitta;
- har bir xabar bitta xona haqida, tugmasi ham o‘sha xonani ochadi. Bir nechta xonasi bor odamga qaysi xona ekani ham yoziladi;
- kechasi, 02:00 dan 08:00 gacha, ovozsiz keladi. Vaqtini `.env` da `QUIET_HOURS` va `UTC_OFFSET` o‘zgartiradi;
- mehmonning ismi faqat u Telegram orqali kirgan bo‘lsa yoziladi. Brauzerdan kirgan odam xohlagan so‘zini ism qilib yozishi mumkin, shuning uchun u «Bir mehmon» deb ataladi. Anonim xatda hech qanday ism yozilmaydi: xabar faqat «kimdir» deydi;
- Telegram yoki internet uzilib qolsa, bot taxminan bir kun davomida qayta-qayta urinadi.

Xatga javob: egasi topgan xatiga bir marta javob yozadi. Bot uni xat yozgan odamga yuboradi: o‘z xati, uning tagida javob. Odam botga ruxsat bermagan bo‘lsa, o‘yin undan ruxsat so‘raydi, javob esa 14 kun kutadi. Brauzerdan yozgan odam javobni o‘yinning o‘zida, xatining tagida o‘qiydi. Javobni egasi va xat yozgan odamdan boshqa hech kim ko‘rmaydi. Anonim xatga ham javob yozsa bo‘ladi: egasiga xatni kim yozgani ham, bot unga yoza olgan-olmagani ham aytilmaydi.

### Yangilash

Yangi versiya bazani o‘zi yangi ko‘rinishga o‘tkazadi. **Anonim xatlar qo‘shilgan versiya bir marta ishga tushgach, undan oldingisiga qaytmang**: eski versiya anonimlikni bilmaydi va xatni kim yozganini egasiga ko‘rsatib qo‘yadi, bloklash ham ishlamay qoladi. Xato chiqsa, yangi versiyaning o‘zida tuzating. Faqat `web` papkasining eskisini qo‘yish xavfsiz.

### Admin panel

Panel o‘yindan alohida sayt: sahifasi `panel/` papkasida, dasturi `server/panel.py`, o‘z porti (8001) va o‘z manzili bor. O‘yinning manzilidan unga kirib bo‘lmaydi, bazani faqat o‘qiydi.

1. Panel uchun alohida nom oling (masalan `admin.example.uz`), uning DNS A yozuvini shu serverga qarating va Caddyfile’ga qo‘shing: `admin.example.uz { reverse_proxy 127.0.0.1:8001 }`.
2. `.env` da `ADMIN_IDS=` ga o‘zingizning raqamli Telegram ID’ingizni (bir nechta bo‘lsa, vergul bilan), `PANEL_URL=` ga `https://admin.example.uz/` ni yozing.
3. Server bilan botni qayta ishga tushiring. `both.py` panelni ham o‘zi yoqadi, alohida yoqish uchun: `python3 server/panel.py`.

Botga `/start` yozing: ikkita tugma chiqadi, **O‘yinga kirish** va **Admin panel**. ID ro‘yxatda bo‘lmagan odam ikkinchi tugmani ko‘rmaydi, manzilni bilsa ham hech narsa ololmaydi: har bir so‘rovda Telegram imzosi va ID tekshiriladi. Panel oddiy brauzerda ochilmaydi, faqat botdan. Bir ochilgani 12 soat ishlaydi.

- Bir odam bir kunda bir marta sanaladi. Kirgan soati saqlanmaydi.
- Panel hozirgi holatni ko‘rsatadi: kim `/start` bossa yoki o‘yinga kirsa, darrov ro‘yxatda chiqadi (rasmi, ismi, Telegramdagi ismi, @username, Telegram ID, necha kun kirgani, xonalari va ulardagi xatlar soni). Bot kimga yoza olishi odam bo‘yicha ko‘rsatilmaydi, faqat umumiy soni bor: bu belgi xat yashirgandan yoki javob kelgandan keyin o‘zgaradi va anonim xatni kim yozganini bildirib qo‘yardi. To‘rtta bo‘lim bor: **Umumiy**, **Odamlar**, **Xonalar**, **Kunlar**. Odamning ustiga bossangiz, u haqidagi hamma ma’lumot ochiladi. Brauzerdan kirib, ismini aytmagan mehmon faqat sanaladi (xona ochgan bo‘lsa, xonasi ko‘rinadi). Telefon raqamini Telegram bermaydi.
- Panel egasi kirganlarga va xonalardagi xatlar soniga qarab, kim kimga (anonim ham) yozganini taxmin qilishi mumkin. Shuning uchun kirgan soat saqlanmaydi, kunlik ro‘yxat alifbo bo‘yicha turadi, o‘yin sozlamalarida esa bu ochiq yozilgan.
- Profil rasmini bot Telegramdan o‘zi oladi va bazada kichik nusxasini saqlaydi (haftada bir yangilanadi, rasmi yo‘qlar har kuni qayta so‘raladi). Odam rasmini yashirgan bo‘lsa, o‘rnida ismining birinchi harfi turadi. Rasmlarni faqat panel beradi, o‘yin ularni hech kimga ko‘rsatmaydi.
- Hamma kirishlar shu versiya ishga tushgan kundan sanaladi. Undan oldingi kunlarda faqat yangi kelganlar va xat yozganlar ko‘rinadi.
- Panelda xat va javob matni, anonim xatni kim yozgani va kim kimning xonasiga kirgani yo‘q.
- `ADMIN_IDS` to‘ldirilgan bo‘lsa, Telegramdan kirgan har bir odamning Telegramdagi ismi, @username’i va profil rasmi ham saqlanadi. Undan oldin kirganlarnikini bot Telegramdan o‘zi so‘rab oladi, Telegram aytmasa, odam qayta kirganda yoziladi. O‘yin sozlamalarida bu haqda yozilgan. Bo‘sh bo‘lsa, ular faqat ismi bilan xat yozganlarniki saqlanadi.

## 4. Nimalar saqlanadi

- Hammasi bitta faylda: `server/data/rooms.db`. Unda ism, avatar, xona, xat matni va joyi, xatlarga yozilgan javoblar, Telegram foydalanuvchisining raqami bor. Xatlar shifrlanmagan, shuning uchun bu fayl va nusxalarini hech kimga bermang.
- Brauzerdan kirgan odamning maxfiy kaliti o‘z brauzerida turadi, bazada faqat uning izi (hash) bor. Brauzer xotirasi tozalansa, u o‘z xonasiga qaytib kira olmaydi. Telegramda bunday muammo yo‘q.
- Server va bot jurnalga (log) ism, xat, havola va kalitlarni yozmaydi. Caddy ham yozmasligi uchun 2-bo‘lim 5-qadamdagi `log` qismi kerak. Boshqa veb-server (masalan nginx) qo‘ysangiz, uning jurnalini o‘zingiz o‘chiring: u odatda har bir manzilni, ya’ni xona havolalarini ham yozadi.
- O‘chirilgan xat o‘yindan darhol yo‘qoladi, lekin izi yana bir soatgacha bazaning yordamchi faylida (`rooms.db-wal`) va 7 kungacha kunlik nusxalarda turadi. Odam «hammasini o‘chirish» ni so‘rasa, nusxalar bilan ham shunday.
- Kimdir bloklangan bo‘lsa va o‘zini o‘chirsa, uning ichki raqami (ismsiz) qoladi, aks holda blok bekor bo‘lib qolardi.
- Ismini aytmagan va xati yo‘q brauzer mehmonlari 14 kundan, xatsiz va avatarsiz brauzer xonalari 30 kundan keyin o‘chiriladi. Ismini yozgan odam bazada qoladi.
- Kim qaysi kuni kirgani (soatisiz) saqlanadi, kunlik hisob uchun. Hammasini o‘chirgan odamniki ham, profil rasmi ham o‘chadi.
- Ismi bilan yozilgan xatda xona egasi yozuvchining Telegram akkauntini ham ko‘radi, buni yozuvchiga xat yashirishdan oldin aytamiz. Anonim xatni kim yozganini egasi ham, mehmonlar ham, bot ham aytmaydi, lekin bazaning o‘zida bu bor.
- Xonada kim xat qoldirganini faqat egasi ko‘radi. Boshqa mehmonlar faqat topilgan «hammaga ochiq» xatlarning egalarini ko‘radi.
- Xat matnini faqat xona egasi (topgandan keyin) va yozgan odamning o‘zi ko‘radi. «Hammaga ochiq» xat topilgach, boshqa mehmonlar ham o‘qiydi.

Chegaralar: xat 300 belgi, bir xonada 200 ta xat, bir mehmondan bir xonaga 10 ta, bir odamdan soatiga 20 ta.

Brauzerdan kirgan odam o‘ziga istagancha yangi «kimlik» ochishi mumkin, shuning uchun ular manzil (IP) bo‘yicha ham sanaladi. `.env` da o‘zgartirsa bo‘ladi, `0` chegarani olib tashlaydi:

| Sozlama | Odatda | Nima |
|---|---|---|
| `IP_ROOM_LETTERS_HOUR` | 30 | bitta manzildan bitta xonaga bir soatda, brauzer mehmonlari |
| `ROOM_LETTERS_HOUR` | 60 | bitta xonaga bir soatda, hamma brauzer mehmonlari birga |
| `IP_PEOPLE_HOUR` | 300 | bitta manzildan bir soatda yangi brauzer odamlari |
| `MAX_OPEN_IP` | 1200 | bitta manzildan bir vaqtda ochiq so‘rovlar |
| `MAX_API_IP` | 100 | shulardan bir vaqtda javob berilayotganlari (yangilik kutayotganlar hisobga kirmaydi) |

Mobil operatorlar yuzlab telefonni bitta manzil orqali chiqaradi, shuning uchun sonlarni juda kichraytirmang. Telegram orqali kirganlarga birinchi uchtasi tegishli emas.

## 5. Muammo bo‘lsa

| Nima bo‘ldi | Nima qilish kerak |
|---|---|
| `cannot open the database ...: unable to open database file` yoki `readonly database` | Fayl `xona` foydalanuvchisiniki emas. `sudo chown -R xona:xona /srv/xona/server/data`, keyin `sudo systemctl restart xona xona-bot` |
| `THEME looks wrong` | `.env` dagi `THEME` noto‘g‘ri yozilgan. 2-bo‘limdagi «Keyingi bayram» ga qarang yoki uni bo‘sh qoldiring |
| `CHANNEL looks wrong` | `.env` dagi `CHANNEL` noto‘g‘ri yozilgan. Faqat ochiq kanal nomini yozing, masalan `momiq_games`, yoki bo‘sh qoldiring. Keyin `sudo systemctl restart xona xona-bot` |
| `database: database or disk is full` | Diskda joy tugagan. `df -h` bilan ko‘ring, joy bo‘shating. Server o‘zi davom etadi |
| `database: database is locked` yoki `cannot open the database ...: database is locked` | Bazani boshqa dastur band qilgan (masalan, `sqlite3` oynasi ochiq qolgan). Uni yoping |
| `cannot listen on 127.0.0.1:8124` | Server allaqachon ishlab turibdi yoki port band. Boshqa port: `PORT=8125 python3 server/server.py` |
| Telegramda «sizni tanitmadi» | `.env` dagi `BOT_TOKEN` aynan shu botnikimi? Tuzatgach `xona` ni qayta ishga tushiring |
| Bot: `Telegram does not know this BOT_TOKEN` | Kalit noto‘g‘ri ko‘chirilgan yoki bekor qilingan |
| Bot: `message refused, status 400: ...` | Odatda `APP_URL`, `BOT_USERNAME` yoki `BOT_APP` noto‘g‘ri yozilgan. Tuzatib, `xona-bot` ni qayta ishga tushiring: xabarlar kutib turadi |
| Bot: `status 409` | Botning ikkinchi nusxasi boshqa joyda ishlayapti yoki webhook o‘rnatilgan |
| Do‘stlar «juda gavjum» degan yozuvni ko‘ryapti | `.env` da `TRUST_PROXY=1` borligini tekshiring: busiz hamma bitta manzildan kelgandek ko‘rinadi. Keyin jurnalga qarang |
| Jurnalni ko‘rish | `sudo journalctl -u xona -n 50`, `sudo journalctl -u xona-bot -n 50`, `sudo journalctl -u caddy -n 50` |
