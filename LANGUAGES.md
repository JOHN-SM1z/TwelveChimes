# How to correct the Uzbek and Russian texts

The game speaks English, Uzbek and Russian. Claude wrote the Uzbek and Russian texts, and **no native reader has checked them yet**.
Somebody in the family should read every line. No Unity and no code is needed.

## The table

All texts are in one table: `TwelveChimes/Assets/StreamingAssets/Languages/texts.csv` (272 lines).

| Column | What it is |
|---|---|
| where | Where the text appears and who says it |
| english | The original. **Never change this column.** |
| uzbek | The Uzbek text |
| russian | The Russian text |
| uzbek checked by / russian checked by | Write your name here when the line is right |

## Step by step

1. Open Google Sheets, make a new empty sheet, then **File > Import > Upload** and choose `texts.csv`.
2. Read each line. Correct what sounds wrong, and write your name in the "checked by" column.
3. When you are done: **File > Download > Comma-separated values (.csv)**.
4. Rename the file to `texts.csv` and put it back in the same folder, in place of the old one.
5. In Unity: **Tools > Twelve Chimes > Check Translations**. It says what is missing or too long.
6. Commit and push, as always.

To try your texts in a finished game without Unity, put `texts.csv` into the folder where the game keeps its save (`save.json`). The game then uses your file.
Delete it there afterwards.

## Three rules

- `{0}`, `{1}` and so on are places the game fills in (a key, a name, a number). Keep them. Their order may change.
- `\n` means "new line". Keep it.
- Lines at the bottom of the screen and messages must stay short. The check in step 5 tells you when one is too long.

## What to look at first

- **Names:** Momiq is Момик, Laylo is Лайло, Qorbobo is Корбобо, Yaltiroq is Ялтирок, Mosh is Мош. Is that how you would write them?
- **Who says "siz" and who says "sen":** the game says *siz* / *вы* to the player. Kosmonavt and Yaltiroq say *sen* / *ты* to Momiq, Soat says *siz* / *вы*. Mom says *siz* to Rustam in Uzbek and *ты* in Russian.
- **"little cotton one", "cotton man", "Mister Cotton":** now *paxtavoy* and *janob Paxta*, in Russian *ватный малыш*, *ватный* and *господин Ватный*.
- **Mom and Dad** are *Oyi* and *Dada*. Does the family in Tashkent say it like that?
