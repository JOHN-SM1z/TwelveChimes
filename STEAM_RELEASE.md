# How to release Twelve Chimes on Steam

Written for John and Abduraim. Facts checked on Steam's own pages on **December 24, 2026**; the links are at the end of each step. Rules change, so open the link again before you pay or sign anything. **(?)** means: I could not confirm this.

## What to do first

1. John chooses the legal publisher and the studio name, gathers ID and banking details, and creates a [Steam Direct](https://partner.steamgames.com/steamdirect) application. Budget **US$100 per game**. You recover the fee in a payout after **US$1,000 in Adjusted Gross Revenue**.
2. Prepare the Coming Soon page while the game is being tested. It needs approved descriptions, capsule and library art, at least five genuine 1920 × 1080 gameplay screenshots, a gameplay trailer, and the content survey. Only list platforms, controller support, languages and Steam features you can verify in the build. [Store review](https://partner.steamgames.com/doc/store/review_process) · [Steam graphical assets](https://partner.steamgames.com/doc/store/assets/standard)
3. Once Valve approves the store page, publish it as Coming Soon. For a first release, allow at least **21 days after paying the fee** and **14 days with the public Coming Soon page live**. Submit both page and build with at least seven business days of review buffer. [Steam Direct](https://partner.steamgames.com/steamdirect) · [Review process](https://partner.steamgames.com/doc/store/review_process)
4. Put the Windows release build on a private Steam branch. Verify a clean Steam install, a full keyboard/mouse and real-controller playthrough, and save and resume. Measure the 1080p target on a physical PC using the preview's isolated benchmark and check gameplay performance in the uploaded build. Verify advertised Steam features in that installation. Run the January Phase 1 playtest separately using its original build. [Benchmark command](Playtest/PHASE10_PREVIEW.md#repeatable-performance-test) · [Playtest kit](Playtest/PLAYTEST_KIT.md) · [SteamPipe](https://partner.steamgames.com/doc/sdk/uploading)
5. After the build passes testing, put that exact build on the default branch and submit it for Valve's build review. John sets price and release date, then releases the approved app in Steamworks. [Releasing](https://partner.steamgames.com/doc/store/releasing)

## Costs, timing and eligibility

1. **It works from Uzbekistan as far as Steam's public pages say.** They name no country rule against it. You need a bank account in your own name that can receive US dollars by SWIFT.
2. **It costs $100 per game.** You recover the fee at $1,000 Adjusted Gross Revenue. Budget $99 a year for the Apple Developer Program if you plan to sign and notarize the Mac release. [Steam Direct](https://partner.steamgames.com/steamdirect) · [Apple enrollment](https://developer.apple.com/help/account/membership/program-enrollment/)
3. **The shortest possible way takes about two months:** 15 to 30 days for the checks of your papers, at least 21 days between paying and releasing, and a "Coming soon" page that is up for at least 2 weeks. In real life plan 7 to 8 months, because a game sells through the people who wishlisted it before.
4. **Check the withholding rate in the Steamworks tax interview.** Valve reports a rate between 0% and 30% for U.S.-source income. Treaty eligibility depends on the publisher's circumstances. [Steam tax FAQ](https://partner.steamgames.com/doc/finance/taxfaq)
5. **You must tell Steam that content in the game was made with AI.** That is allowed. Hiding it is not.
6. **Think about a launch around November 16, 2027 instead of December 2.** Why: see "The date" below.

## Who does what

| Person | Tasks |
|---|---|
| **John** | Account, contract, $100, bank, tax form, identity check, every "Publish" and "Release" button |
| **Claude** | Game builds, upload files, screenshots, trailer cut, first drafts of all texts, checklists |
| **Abduraim** | Story texts, the look of the title picture, final word on the trailer and the descriptions |
| **The family** | Check the Uzbek and Russian texts |

Claude can't do John's part: signing, paying, tax and bank forms have to be done by the person whose name is on them.

## Step 1 · Prepare the papers (John, one afternoon, free)

1. Decide **who sells the game**: you as a person ("Sole Proprietorship") or a company. As a person, your full legal name goes into the field "company name". No nickname and no studio name there. The studio name for the store page is a separate field.
2. Ask your bank these three questions:
   - Can I open an account **in US dollars** in my name?
   - Can it receive a **SWIFT transfer from a US company**, and what does each transfer cost?
   - What are the bank's **SWIFT code, full name and address** in Latin letters?
3. Write your name in all places exactly as in your passport. Name on the bank account = name on Steam = name on the tax form.
4. Have ready: passport or ID card, your Uzbek tax number (STIR or PINFL), your address in Latin letters.
5. If the intended publisher cannot sign a distribution agreement, ask Steamworks Support what setup is available before paying.

Steam pays in US dollars only, and only by bank transfer. No cards, no PayPal, no Payme or Click.
Sources: [Onboarding](https://partner.steamgames.com/doc/gettingstarted/onboarding) · [Payments FAQ](https://partner.steamgames.com/doc/finance/payments_salesreporting/faq)

## Step 2 · Open the Steamworks account (John, 1 hour, then 15 to 30 days waiting, $100)

1. Use a Steam account that belongs to you alone. Switch on the **Steam Guard** phone app.
2. Go to <https://partner.steamgames.com/steamdirect> and start the sign-up.
3. Read and sign the two contracts (secrecy, and the Steam Distribution Agreement).
4. Pay the **$100**. Any payment method that Steam accepts in your country works, but not Steam Wallet money. The person who pays is the only one who can use the credit. It is not refundable.
5. Fill in the bank page and the tax questions (Step 3).
6. Send the photo of yourself holding your ID: whole face, all four corners of the card, everything readable, no glasses.
7. Wait. Steam says the checks take **15 to 30 days**.

From the day you pay, at least **21 days** must pass before the game can be released. (Our older notes said 30 days; Steam's pages say 21 now.)
Sources: [Steam Direct](https://partner.steamgames.com/steamdirect) · [Fee](https://partner.steamgames.com/doc/gettingstarted/appfee) · [ID photo](https://partner.steamgames.com/doc/gettingstarted/documents)

## Step 3 · Tax (John, 30 minutes, better with an accountant)

**US tax.** Steam asks a few questions, which fill in the US form **W-8BEN**.

- Without a tax number Steam keeps **30%** of what you earn from players **in the USA** (not from other countries).
- The USA still uses its old treaty of 1973 with the USSR for Uzbekistan. It says that payments for "computer programs" are taxed only in the seller's own country. The US tax table shows **0%** for it.
- Ask a qualified tax adviser whether the seller is eligible to claim the treaty benefit. Complete the Steam interview with the seller's actual details and review the resulting rate before distribution. Valve accepts a qualifying foreign tax identifier when claiming treaty benefits. [Steam tax FAQ](https://partner.steamgames.com/doc/finance/taxfaq)

**Uzbek tax.** People who live in Uzbekistan pay tax there on income from the whole world; the normal rate is **12%**. There are other forms (individual entrepreneur, a company, IT Park), and whether a game counts for IT Park's lower taxes I could not confirm **(?)**. Ask an accountant before the first payment arrives.

**What is left of one sale,** a rough example for a player in the USA: price $9.99 → Steam keeps 30% → $6.99 → US tax 0% → Uzbek tax 12% → about **$6.15**, minus the bank's fee per transfer. In countries with VAT, that is taken off first.

Sources: [Steam tax FAQ](https://partner.steamgames.com/doc/finance/taxfaq) · [IRS table, May 2023, row "Comm. of Independent States"](https://www.irs.gov/pub/irs-lbi/tax-treaty-table-1.pdf) · [Treaty, Article III](https://www.irs.gov/pub/irs-trty/ussr.pdf) · [IRS: Uzbekistan](https://www.irs.gov/businesses/international-businesses/uzbekistan-tax-treaty-documents) · [IRS: a foreign tax number is enough](https://www.irs.gov/individuals/international-taxpayers/claiming-tax-treaty-benefits) · [Uzbek income tax, PwC](https://taxsummaries.pwc.com/republic-of-uzbekistan/individual/taxes-on-personal-income) · The 30% share is not on Steam's public pages; it is [widely reported](https://www.pcgamer.com/uk/valves-new-revenue-sharing-favours-big-budget-games-and-indie-devs-arent-happy).

## Step 4 · Build the store page (Claude and Abduraim, 1 to 2 weeks, free)

**Texts:** a short description (one or two sentences, no dates), a long one, tags, supported languages, PC requirements. No links and no "buy now" in the text. English is required; Russian is a full Steam language with its own store page. **Uzbek** can be ticked as a language of the game, but the store itself does not exist in Uzbek.

All texts are drafted in English and Russian: [Store/STORE_PAGE.md](Store/STORE_PAGE.md). Abduraim decides about them.
Eleven screenshots and drafts of all capsules are ready too: [Store/SCREENSHOTS.md](Store/SCREENSHOTS.md).

**Pictures.** All of them are required unless it says otherwise.

| Picture | Size in pixels | What must be on it |
|---|---|---|
| Header capsule | 920 × 430 | Artwork and the game's name, no other words |
| Small capsule | 462 × 174 | The name, as big as possible (it is shown very small) |
| Main capsule | 1232 × 706 | Artwork and name |
| Vertical capsule | 748 × 896 | Artwork and name |
| Screenshots | at least 5, 1920 × 1080 or larger | Only real gameplay; mark at least 4 as fine for all ages |
| Page background (optional) | 1438 × 810 | Calm, not too bright |
| Library capsule | 600 × 900 | Artwork and name |
| Library header | 920 × 430 | Artwork and name |
| Library hero | 3840 × 1240 PNG | No words; the important part in the middle 860 × 380 |
| Library logo | 1280 wide or 720 tall, PNG | Only the name, see-through background |
| App icon | 184 × 184 JPG | Can be made from `Art/UI/AppIcon.png` |
| Shortcut icon | 256 × 256, ICO or PNG | |
| Mac icon | ICNS | Only for the Mac version |

The [Steam icon exports](Store/Icons/) are ready for review. The app icon is a 184 × 184 JPEG, the shortcut icon is a 256 × 256 PNG, and the Mac icon is a multi-resolution ICNS. They come from the Unity project’s existing app icon. [Steamworks icon requirements](https://partner.steamgames.com/doc/store/assets/community)

The first four are the most important pictures of the whole project: most people see only them. Drafts made from the game are in [Store/Capsules](Store/Capsules/). Good money to spend, if there is any, is an artist for this one picture.

**Trailer** (required): 1920 × 1080, 30 or 60 pictures per second, MP4. Show gameplay in the first seconds, because many people watch less than 10 seconds and without sound. 45 to 60 seconds is plenty. A draft of 44 seconds is ready: [Store/Trailer](Store/SCREENSHOTS.md#trailer-draft).

Sources: [Pictures](https://partner.steamgames.com/doc/store/assets/standard) · [Library](https://partner.steamgames.com/doc/store/assets/libraryassets) · [Icons](https://partner.steamgames.com/doc/store/assets/community) · [Rules](https://partner.steamgames.com/doc/store/assets/rules) · [Trailer](https://partner.steamgames.com/doc/store/trailer) · [Texts](https://partner.steamgames.com/doc/store/page/description) · [Languages](https://partner.steamgames.com/doc/store/localization/languages)

## Step 5 · Content survey, age rating and AI (John answers, Claude prepares, 1 hour, free)

Steam asks what is in the game and makes the age ratings from the answers. No separate rating has to be bought. **Without the survey the game is hidden in Germany.** Twelve Chimes has no blood, weapons, sex, gambling or online chat.

**AI.** Steam doesn't care about tools that only make work faster. It does ask about everything players see, hear or read that was made with the help of AI: pictures, sound, story, translations. Ours belongs under **"Pre-Generated"**. The game has no "Live-Generated" AI: nothing is sent anywhere while playing. Steam checks that nothing in it breaks the law or somebody's rights.

Draft of the answer, true as of today:

> AI assistants helped create procedural art, textures, audio, and music. The family photographs are scenes rendered in the game. AI assistants helped draft dialogue and translations. The game does not generate content with AI during play.

**Before sending it, answer two questions:**
1. **Where does Momiq's 3D model come from?** Our notes say Mixamo. The name of his texture file (`texture_pbr_20250901`) looks like a file from a 3D generator. If he was made with one, he belongs in the answer too, and that generator's rules must allow selling the game.
2. Have the family and Abduraim really **checked** the texts? Otherwise change the sentence.

Momiq's movements are from Adobe Mixamo. They are free to use in a game that is sold; the raw files must not be passed on, so they stay out of GitHub.

Sources: [Content survey](https://partner.steamgames.com/doc/gettingstarted/contentsurvey) · [Germany](https://partner.steamgames.com/doc/gettingstarted/contentsurvey/germany) · [Mixamo FAQ](https://community.adobe.com/questions-696/mixamo-faq-licensing-royalties-ownership-eula-and-tos-589400)

## Step 6 · Put the page online as "Coming soon" (John, 10 minutes, plus 3 to 5 working days for the check)

1. In Steamworks, tick everything in the list "Store Presence".
2. Press **Mark as ready for review**. Steam needs 3 to 5 working days. Send it at least **7 working days** before you want the page online.
3. When it is approved, press **Post as Coming Soon**.
4. From now on people can wishlist the game. The minimum is 2 weeks; every extra month helps.

On release day Steam writes to the people who wishlisted it. Send this link to friends, family, classmates, Telegram groups and Uzbek game groups.
Sources: [Coming soon](https://partner.steamgames.com/doc/store/coming_soon) · [Review](https://partner.steamgames.com/doc/store/review_process) · [Wishlists](https://partner.steamgames.com/doc/marketing/wishlist)

## Step 7 · Let strangers play before the launch (free)

| Way | What it is | For us |
|---|---|---|
| **Steam Playtest** | A free test version; people ask for access on the store page. Doesn't change wishlists | Summer 2027: find bugs on many different PCs |
| **Demo** | A free piece of the game with its own upload and check | 7 PM and 8 PM, 15 to 20 minutes |
| **Next Fest** | A week in which Steam shows upcoming games with demos. **Each game can join only once** | October 2027 |

- Next Fest February 2027 is **cancelled**. The next one is June 14 to 21, 2027 (sign up by April 25), and one is planned for October 2027 without a date yet.
- October fits better: it is close to the launch, and the demo will be better by then. The demo must be sent for review 3 to 5 weeks before.

Sources: [Playtest](https://partner.steamgames.com/doc/features/playtest) · [Demos](https://partner.steamgames.com/doc/store/application/demos) · [Next Fest](https://partner.steamgames.com/doc/marketing/upcoming_events/nextfest) · [June 2027](https://partner.steamgames.com/doc/marketing/upcoming_events/nextfest/june_2027)

## Step 8 · Price (John and Abduraim, 1 to 2 working days for Steam)

1. Choose a price in US dollars. Steam then suggests prices for all other currencies, and you can take them as they are.
2. My suggestion: **$4.99 for a one-hour evening, $9.99 if the game reaches 2 to 3 hours.** This is an opinion, not a Steam rule. Players get their money back if they ask within 14 days and played less than 2 hours, so a very short game at a high price gets returned.
3. A **launch discount** of 10 to 15% for 7 to 14 days is normal (40% at most). It must be set **before** the release.
4. After the release the price has to stay for 30 days.

Sources: [Price](https://partner.steamgames.com/doc/store/pricing) · [Refunds](https://store.steampowered.com/steam_refunds/) · [Discounts](https://partner.steamgames.com/doc/marketing/discounts)

## Step 9 · Upload the game (Claude prepares, John logs in, 1 to 2 hours the first time)

**Once, before the very first upload,** in Unity:

1. **Edit → Project Settings → Player.** Type the studio's name into **Company Name** and `Twelve Chimes` into **Product Name** (it is the window's title). The folder of the save file is named after both, so they can't change after the release. (Old saves from the test versions are copied over by themselves.)
2. On the same page, open **Other Settings** and type the **Bundle Identifier**, for example `com.studio.twelvechimes`: small letters, no spaces.
3. **Tools → Twelve Chimes → Build Steam → Check.** A window lists everything that is still missing. Messages about unsaved or uncommitted changes and about the disk are solved in step 1 of the list "Then, for every version" below. Everything else must be gone before you go on.

**Achievements: not ready yet (1 hour of typing, plus code from Claude).** The game notices and remembers eight of them, but it can't tell Steam: the piece of code that talks to Steam is missing. It needs Steam's own library and the game's app ID, and the ID exists only after the fee is paid. Then tell Claude: "Add the Steam code, the app ID is ...".
In Steamworks (**App Admin → Stats & Achievements**) type in exactly these IDs, plus a name, a sentence and one square colour picture each, 256 × 256 PNG. Steamworks makes the grey version itself (**Generate**). Press **Publish** at the end: achievements that aren't published don't work. The names below are drafts; Abduraim decides.

| ID | Draft of the name | For |
|---|---|---|
| `FIRST_BRANCH` | Off the floor | Reaching the first branch |
| `ACROSS_THE_ROOM` | The long way round | Crossing the room to the cabinet, over the carpet and back |
| `LIGHTS_ON` | Hot bulbs | Reaching 10 PM |
| `FIRST_MEMORY` | 1 of 12 | Finding a memory |
| `ALL_MEMORIES` | Grandma's album | Finding all twelve |
| `OUT_OF_REACH` | Out of reach | Reaching 11:55 PM without Mosh hitting him once during the chase |
| `TWELFTH_CHIME` | The twelfth chime | Touching the star |
| `NOBODY_SAW` | Just an ornament | A whole evening without being caught or skipping a climb |

**Then, for every version:**

1. Get ready: raise **Edit → Project Settings → Player → Version** (`1.0.0` for the release), choose **File → Save Project**, let Claude commit and push, and check that the disk has at least 2 GB free. Then choose **Tools → Twelve Chimes → Build Steam → Windows**. Use the entire `TwelveChimes/Builds/Steam_<version>/Windows` folder. In Steamworks, create or find the Windows depot and set the Windows launch option to `Twelve Chimes.exe`, relative to the installation folder.
2. From the Steamworks SDK, configure SteamPipe with the app ID, Windows depot ID, and that Windows build folder as its content root. Select every file recursively, including the executable, `UnityPlayer.dll`, and the contents of `Twelve Chimes_Data`. Run a **Preview** first and check its file manifest. John enters his Steam sign-in and Steam Guard code locally.
3. Upload the verified mapping. The first time, put the depot into the package that testers and buyers get: **App Admin → All Associated Packages & DLC → (the package) → Add/Remove Depots**, then press **Publish**. Without this the installed game is empty. In Steamworks, open **App Admin → SteamPipe → Builds**, find the resulting build ID, and assign it to a password-protected branch. In the Steam client, open **Twelve Chimes → Properties → Betas** and opt in. Install, launch, play, and check saves on Windows. Record the Steam build ID alongside the Unity version and Git commit so you can reproduce the submission.
4. After testing, set the verified Steam build live on `default`. Complete the Build Checklist and press **Mark as ready for review**. Allow at least seven business days to fix anything Valve flags, and verify each feature advertised on the store page using that Steam installation.

**Windows first.** Steam asks for Mac apps to be signed and checked ("notarized") by Apple. That needs the Apple Developer Program: $99 a year, and you must be of legal age. The Mac version can come later.
**Cloud saves (15 minutes, no code).** In Steamworks open **App Admin → Steam Cloud**. Steam's name for this way is "Auto-Cloud".

| Field | Value |
|---|---|
| Byte quota per user | 1048576 (1 MB; a save is about 1 KB) |
| Number of files allowed per user | 5 |
| Root | `WinAppDataLocalLow` |
| Subdirectory | `<studio name>/Twelve Chimes`, exactly as in Unity |
| Pattern | `save.json` |
| OS restriction | leave it at Cross-Platform |
| Root override for the Mac | Original Root `WinAppDataLocalLow`, OS `macOS`, New Root `MacAppSupport`, Add/Replace Path `unity.<studio name>.Twelve Chimes`, and tick **Replace Path** |

Unity uses another folder name on the Mac, that is why the path has to be replaced. Test it on a Mac that never had Unity: on John's Mac the game uses the Editor's folder.
Only `save.json`. The other small files (`settings.json`, `picture.json`) belong to one computer. Press **Save**, then **Publish**.

Sources: [Cloud](https://partner.steamgames.com/doc/features/cloud) · [Achievements](https://partner.steamgames.com/doc/features/achievements) · [Upload](https://partner.steamgames.com/doc/sdk/uploading) · [Mac](https://partner.steamgames.com/doc/store/application/platforms) · [Apple](https://developer.apple.com/help/account/membership/program-enrollment/)

## Step 10 · Launch day (John, one evening)

1. Check that both lists (store page and build) are green.
2. **The game does not release itself.** John presses **Release App**, then **Publish Now**, then **Release Now**.
3. Look at the store page yourself: can you see the price and the Buy button? The mails to wishlisters can take hours.
4. Stay reachable for three days: read reviews and the discussion page, note every bug, answer kindly.
5. Claude fixes what breaks. A small update can go out the same day; updates are not checked again by Steam **(?)**.

Source: [Releasing](https://partner.steamgames.com/doc/store/releasing)

## Step 11 · Afterwards

- Money: Steam pays a month's sales by the end of the next month, once at least $100 have come together.
- Bug-fix updates in the first two weeks matter most, because early reviews decide a lot.
- Steam's big sales are in spring, summer, autumn and winter. For this game the **Winter Sale is the most important week of every year**: a new free update each December (a new memory, a new ornament) gives people a reason to come back.
- Steam also tests games for its handheld, the Steam Deck. For the "Verified" mark the text must be readable on its small screen and the whole game must work with the gamepad.

Sources: [Payments](https://partner.steamgames.com/doc/finance/payments_salesreporting/faq) · [Sales](https://partner.steamgames.com/doc/marketing/upcoming_events) · [Steam Deck](https://partner.steamgames.com/doc/steamdeck/compat)

## The date

The plan says December 2, 2027. One rule speaks against it: **a game can't have a discount in the first 30 days after its release, except the launch discount.** The Winter Sale 2026 started on December 17. The date for 2027 is not published yet, but if it is the same, only games released by **November 17** can take part.

| | November 16, 2027 | December 2, 2027 |
|---|---|---|
| Launch discount | yes, until November 30 | yes, until December 16 |
| In the Winter Sale, over New Year | **yes** | no |
| Time to finish | two weeks less | |

For a New Year game, being on sale during the New Year weeks is worth more than two weeks of work. I suggest November 16.

## Calendar

| When | What | Who |
|---|---|---|
| Until January 31, 2027 | Five people play the Phase 1 version. If freezing isn't fun, fix that first | John |
| January | Ask the bank and an accountant. Choose the studio's name | John |
| February | Decide: small version in 2027 or everything in 2028. Open the Steamworks account, pay $100 | John, Abduraim |
| March | Account approved. Store pictures, texts, trailer | Claude, Abduraim |
| By April 19 | Send the store page for review | John |
| **April 30** | **Page online: "Coming soon"** | John |
| Summer | Steam Playtest with strangers, fixes, voices and translations checked | all |
| August to September | Demo, send it for review 5 weeks before Next Fest | Claude, John |
| October (date not published yet) | Next Fest | all |
| By November 1 | Final build in review | Claude, John |
| **November 16** (or December 2) | **Launch** | John |
| Next 2 weeks | Fixes, answers | all |

## What it costs

| What | Money | Needed? |
|---|---|---|
| Steam fee | $100, comes back after $1,000 of sales | yes |
| Unity | $0 while you earn less than $200,000 a year | yes |
| Apple Developer Program | $99 a year | only for the Mac version |
| Bank fees | per transfer, ask your bank | yes |
| Accountant | ask for a price | strongly advised |
| Artist for the title picture | ask for prices | the best optional money |
| Gamepad and an evening at a Windows PC | borrow | yes |

## What the game itself still needs before anyone pays for it

Kept up to date in [WHATS_LEFT.md](WHATS_LEFT.md). For Steam these count most:

1. Five strangers who had fun with it. Nobody outside the team has played it yet.
2. A full evening played by hand on a **Windows PC**, with the keyboard and with a real gamepad.
3. **You two:** the studio's name, and a look at the credits page (title → Credits): are both names written correctly? The icon, the picture settings and a version without cheat keys are done.
4. English, Uzbek and Russian, checked by people who speak them.
5. Achievements: the Steam code is still missing (Step 9). Cloud saves need no code, only the table in Step 9.
6. A decision about the length.
7. **This repository is public.** Everybody can read the code and build the game for free. Decide before the launch whether to make it private.
