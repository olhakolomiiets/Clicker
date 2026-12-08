# Gold Cards UI — ТЗ на сборку префабов в Unity

Пакет для Claude, который работает в Unity-проекте игры (idle clicker про подрядчика, который строит планеты).
Задача: **создать 9 префабов окон** (uGUI + TextMeshPro) в стиле «Gold Cards», визуально совпадающих с картинками в `reference/`.
Игровую логику не писать — только вёрстка, ссылки на элементы и простые view-скрипты для заполнения данными.

## Что в пакете

| Папка | Что внутри |
|---|---|
| `reference/` | Отрисованные образцы всех 9 окон (PNG @2x). **Главный ориентир.** Шрифт на них — замена (Fira Sans), в Unity должен быть Nunito. |
| `html/` | Исходная разметка каждого окна. Там точные размеры, отступы, цвета, размеры шрифтов в px — смотреть, если в этом README чего-то не хватает. |
| `sprites/` | 55 готовых спрайтов @2x (фоны, строки, кнопки, медали, рамки аватаров, маски). `sprites/sprites.json` — размеры, 9-slice границы, назначение каждого. |
| `glyphs/` | Белые векторные значки @2x (крестик, стрелки, галочка, ±, обмен, «i», часы, »). Красить через `Image.color`. |
| `icons/` | Иконки игры: battery, diamond, gear, 4 флага, sound, vibro, forsale (картинка апгрейда), prof_avatar (аватар-заглушка). |
| `tokens.json` | Все цвета и параметры стиля. |

## Окна (9 префабов)

| # | Префаб | Образец |
|---|---|---|
| 1 | `ExchangeWindow` | `reference/01_Exchange.png` |
| 2 | `SettingsWindow` | `reference/02_Settings.png` |
| 3 | `UpgradeWindow` | `reference/03_Upgrade.png` |
| 4 | `PlanetReadyWindow` | `reference/04_PlanetReady.png` |
| 5 | `TimeAwayWindow` | `reference/05_TimeAway.png` |
| 6 | `LeaderboardWindow` (без аватаров) | `reference/06_Leaderboard.png` |
| 7 | `LeaderboardPodiumWindow` | `reference/07_LeaderboardPodium.png` |
| 8 | `LeaderboardMedalsWindow` | `reference/08_LeaderboardMedals.png` |
| 9 | `LeaderboardFramesWindow` | `reference/09_LeaderboardFrames.png` |

Все размеры ниже — в «дизайн-пикселях» (1 px = 1 unit на Canvas). Ширина любого окна — **660**.

---

## Шаг 0. Осмотреться в проекте

1. Найти, где в проекте лежат UI-префабы и какой Canvas/CanvasScaler используется (Reference Resolution, Match). Положить всё рядом, в `Assets/UI/GoldCards/` (или в папку, которую укажет пользователь):
   ```
   Assets/UI/GoldCards/
     Sprites/  Glyphs/  Icons/  Fonts/  Materials/  Prefabs/  Prefabs/Parts/  Scripts/  Editor/
   ```
2. Окна строятся в дизайн-пикселях. Если в проекте CanvasScaler с другой опорной шириной, не перестраивать размеры, а выставить `localScale` корня окна так, чтобы окно занимало ~82% ширины экрана (660 / 800). Например, при Reference 1080×1920 — scale ≈ 1.34.
3. Если уже есть иконки battery/diamond/gear/флаги — использовать проектные, а не из `icons/`.

## Шаг 1. Импорт спрайтов

Все PNG — **@2x**. Настройки импорта (лучше Editor-скриптом, `Editor/GoldCardsImporter.cs`):

- Texture Type: `Sprite (2D and UI)`, Sprite Mode: `Single`, **Pixels Per Unit: 200** (при Canvas Reference PPU = 100), Mesh Type: `Full Rect`, Filter: Bilinear, Compression: None или High Quality, Generate Mip Maps: off.
- **9-slice границы** взять из `sprites/sprites.json` → поле `border_LBRT_texture_px` → `TextureImporter.spriteBorder = new Vector4(L, B, R, T)`.
- `glyphs/` и `icons/` — то же, PPU 200, без границ.
- В Image для спрайтов с границами ставить `Image Type = Sliced`, `Fill Center = on`.

**Важно про «борт» снизу.** У `panel`, `btn_*`, `row_own`, `tag_orange`, `imgframe`, `medal_*` в спрайт запечён тёмный борт снизу (`bottom_lip_px` в sprites.json: 12 / 7 / 5 / 4 / 7 / 3 px). Высота RectTransform = высота элемента + борт. Содержимое (текст, иконка) центрировать по «лицевой» части, т.е. смещать вверх на половину борта.

## Шаг 2. Шрифт и материалы TMP

- Шрифт: **Nunito** (Google Fonts, лицензия OFL). Нужны начертания **Black (900)**, **ExtraBold (800)**, **Bold (700)**, **SemiBold (600)**. Если сеть есть — скачать с fonts.google.com/specimen/Nunito; если нет — попросить пользователя положить TTF в `Fonts/`.
- TMP Font Asset: SDF, Atlas 2048, **Padding 10+** (нужны толстые обводки), Character Set: ASCII + кириллица (включая украинские Є І Ї Ґ є і ї ґ) + `₽€$…·»«—–` + цифры.
- Обводки и тени в макете сделаны как «stroke + сдвинутая копия без размытия». В TMP это **Outline + Underlay (Softness 0)**. Создать material presets:

| Preset | Применение | Face | Outline (цвет / толщина) | Underlay (цвет / OffsetY) |
|---|---|---|---|---|
| `Nunito_Title` | Заголовки окон, «Level 1/3», «Your Passive Income» | белый (акцент #FFD23A через `<color>`) | #06123A, ~4 px | #06123A, −4 px |
| `Nunito_Value` | Цифры, суммы, очки | белый | #06123A, ~2.5 px | #06123A, −2 px |
| `Nunito_BtnGold` | Текст на золотых кнопках | белый | #9C5A0B, ~2.5 px | #9C5A0B, −3 px |
| `Nunito_BtnBlue` | Текст на синих кнопках | белый | #0C3A80, ~2.5 px | #0C3A80, −3 px |
| `Nunito_Tag` | Ярлыки AD / 10 | белый | #5A2206, ~2 px | #5A2206, −2 px |
| `Nunito_MedalGold/Silver/Bronze` | Цифры на медалях | белый | #5C340A / #2A3550 / #4A2008, ~2 px | тот же, −2 px |
| `Nunito_Plain` | Подписи, примечания | — | нет | нет |

Толщину Outline подобрать визуально по `reference/` (TMP считает её в долях SDF, а не в px).

**Цвета обычных подписей:** label `#D6E6FF` (ExtraBold), сноски `#9FB8E8` (SemiBold), акцент `#FFD23A`.

## Шаг 3. Общие части (Prefabs/Parts) — собрать один раз

### WindowShell (основа всех окон)
```
WindowShell (RectTransform 660 × auto, Image panel [Sliced], VerticalLayoutGroup, ContentSizeFitter vertical=Preferred)
  padding: L32 R32 T30 B36 (+12 за борт → B48); spacing 18; ChildControl Width ✓, ChildForceExpand Width ✓
  ├─ Header (HorizontalLayoutGroup, spacing 16, padding R60 B14, childAlign MiddleLeft)
  │    ├─ Icon (Image diamond, 58×58, preserveAspect)
  │    └─ Title (TMP, Nunito Black 36, Nunito_Title, rich text: "Interplanetary <color=#FFD23A>Exchange</color>",
  │              line spacing ~−8, переносить на 2 строки при нехватке ширины)
  ├─ HeaderDivider (Image без спрайта, цвет #4CBCFF, высота 3, LayoutElement)
  └─ Content … (элементы окна)
CloseButton (IgnoreLayout, anchor top-right, pivot (0.5,0.5), anchoredPosition (−7, −7), размер 62×69)
  Image btn_red_r18 [Sliced] + Button; child Gloss; child Glyph close_x 26×26 белый (центр с учётом борта)
```
Заголовок двухцветный: последнее слово — `#FFD23A`, остальное белое. В макете HeaderDivider — нижняя граница Header шириной во всю строку.
Окно `UpgradeWindow` — без Header (padding-top 36).

### GlossyButton
```
GlossyButton (Image btn_{gold|blue|red|grey}_r{16|18|24|28} [Sliced], Button, высота = H + 7)
  ├─ Gloss (Image gloss_r{R}, белый, alpha 0.30; anchors top-stretch, left 9, right 9, top 4, height 42% лицевой высоты)
  └─ Content (HorizontalLayoutGroup, spacing 12, центр; смещение вверх 3.5)
       ├─ Glyph (опционально)
       └─ Label (TMP Nunito Black, UPPERCASE, preset BtnGold/BtnBlue)
```
Нажатие: масштаб 0.95 или сдвиг Content вниз на 3 px (на выбор), без смены цвета.
Квадратные/иконочные кнопки (−, +, ✓, тумблеры) — та же структура.

### Row (строка)
```
Row (Image row [Sliced], HorizontalLayoutGroup padding L8 R16 T6 B6, spacing 14, childAlign MiddleLeft, min height 64)
  ├─ Chip (опц.: Image circle_white цвет #0F2466, 52×52; внутри иконка 36)
  ├─ Label (TMP ExtraBold 23, #D6E6FF, flexibleWidth 1)
  └─ Value group (HorizontalLayoutGroup spacing 10) — TMP Black + иконка
```

### Прочее
- **Plate** — Image `plate` [Sliced], внутренние отступы 16–22.
- **Dropdown** — Image `dropdown`, высота 64, текст ExtraBold 26 белый слева (padding 24), глиф `chevron_down` 28 справа. Можно на базе `TMP_Dropdown`.
- **Field** — Image `field`, высота 58.
- **InputCapsule** — Image `input_capsule`, высота 56, `TMP_InputField`, placeholder «Enter Code» Bold 20, белый 50%.
- **CapsuleDark** — Image `capsule_dark` (очки в лидерборде, строка курса).
- **Medal** — Image `medal_gold|silver|bronze` 44×47 (+3 борт) с цифрой TMP Black (размер = 50% диаметра) и пресетом MedalX. Для мест 4+ — Image `circle_white` цвета #081745, цифра Black `#D6E6FF` без обводки.
- **Avatar (круг)** — Mask(`circle_white`) → Image аватара; поверх Image `ring_{gold|silver|bronze|blue}` (рамка со спрайтом шире на 5 px внешней тёмной обводки).
- **Avatar (квадрат, LB3)** — Mask(`mask_r18`) + `ring_sq_*`.
- **ScrollList** — `ScrollRect` (vertical, без горизонтали, Movement Elastic), Viewport с `RectMask2D`, Content с VerticalLayoutGroup + ContentSizeFitter. Вертикальный `Scrollbar` справа шириной 8: фон `capsule_dark`, ручка `capsule_white` цвета #4CBCFF; между списком и скроллбаром 12 px.

## Шаг 4. Окна

Тексты — ровно как на образцах (это плейсхолдеры, их будут менять из кода). Иконки валют: battery = текущая валюта планеты, gear = монеты, diamond = алмазы.

### 1. ExchangeWindow
Header: diamond + «Interplanetary **Exchange**».
1. Dropdown «Option A».
2. Cards (3 колонки: карточка | глиф `double_chevron` 44 цвет #FFD23A | карточка; spacing 10; отступ сверху 30, потому что большие иконки торчат над карточками):
   - Card (Image `card`): большая иконка 72 по центру, выступает над верхом карточки на 34; padding T46 L12 R12 B16; подпись ExtraBold 21 #D6E6FF («Planet Balance» / «Diamonds»); строка значения: иконка 34 + число Black 32 Value («265 00» / «1»).
3. Plate (padding 16/18), по центру столбиком, spacing 12:
   - «Total Cost» ExtraBold 22 #D6E6FF;
   - строка spacing 10: кнопка − (btn_blue_r16, 58) | Field (flex, 58: battery 36 + «458 087» Black 30) | кнопка + (btn_blue_r16, 58) | кнопка «MAX» (btn_gold_r16, высота 58, padding 18, Black 22);
   - CapsuleDark (padding 8/20, spacing 10): глиф swap 24 #7CDCFF, «Exchange Rate:» Bold 18 #D6E6FF, «256 000» Black 22, battery 28, «=» Black 22, «1» Black 22, diamond 28.
4. Кнопка «EXCHANGE» — btn_gold_r24, высота 82, отступы по бокам 30 (ширина ~530), глиф swap 36 + текст Black 34.
5. Сноска: глиф info 22 + «Every planet has its own exchange rate. Economics is a strange science.» SemiBold 19 #9FB8E8, по центру.

### 2. SettingsWindow
Header: diamond + «**Settings**» (одно слово — целиком жёлтое).
1. Row: «Display Name» + кнопка «EDIT» (btn_gold_r18, высота 54, padding 26, Black 22).
2. Два тумблера по центру, spacing 56, отступы T8 B6: 110×110, `btn_blue_r28` = включено / `btn_grey_r28` = выключено; внутри sound / vibro 58×54. Свой скрипт `SpriteToggle`: при переключении меняет спрайт.
3. Plate (padding 12/14): 4 флага (UK, ES, RU, UA) по 76×50, распределены по ширине; у выбранного — рамка `flag_select` (100×74, флаг по центру). Группа — ToggleGroup.
4. Две кнопки по центру, spacing 16: «PRIVACY POLICY», «TERMS OF USE» — btn_blue_r18, высота 54, padding 20, Black 18.
5. Строка spacing 12: InputCapsule (flex) + кнопка ✓ (btn_gold_r18, 60×60, глиф check 28).

### 3. UpgradeWindow (без Header, padding-top 36)
1. Блок по центру, spacing 12: картинка forsale 220×220 под маской `mask_r29` + рамка `imgframe` поверх; «Level 1/3» Black 40 Title; 3 деления 60×18 (spacing 8): `pip_on` / `pip_off` ×2.
2. Rows (spacing 10): «Current bonus» — «New Text» (Black 26); «Next bonus» — «New Text»; «Cost» (с Chip diamond) — «20» Black 30 + diamond 38.
3. Кнопка «UPGRADE» — btn_gold_r24, высота 78, отступы по бокам 30, Black 32.

### 4. PlanetReadyWindow
Header: diamond + «The planet is **ready!**».
1. Текст по центру: «Оставьте резерв, чтобы цивилизация могла существовать самостоятельно после сдачи заказчику.» Bold 23, белый, межстрочный 1.35.
2. Plate (padding 16/22), по центру: «Security Deposit» Bold 22 #D6E6FF; «40 000 000» Black 56 Value + gear 62.
3. Кнопка «PAY DEPOSIT AND HAND OVER THE PLANET» — btn_gold_r24, высота 96, отступы по бокам 10, padding 26, Black 24, 2 строки.
4. «Гарантийный депозит» SemiBold 19 #9FB8E8 по центру.

### 5. TimeAwayWindow
Header: diamond + «Time **Away**».
1. «Get Coins» ExtraBold 26 #D6E6FF по центру.
2. Row: Chip с глифом clock 30 (#FFD23A) + «Offline Income Time Limit:» + «60 minutes» (Black 26).
3. Plate (padding 18/20), по центру, spacing 10: «Your Passive Income» Black 26 Title; строка: «1000» Black 54 + gear 56 + «+» Black 44 #FFD23A + «2» Black 54 + diamond 56.
4. Две кнопки в ряд (spacing 22, отступ сверху 16, каждая flex), высота 112, r24:
   - «INCOME X2» — btn_blue_r24; внутри столбиком: «INCOME X2» Black 22 и «1000» Black 34 + gear 40. Ярлык `tag_orange` (высота 36+4, padding 12) в правом верхнем углу со смещением (top −18, right −10) с текстом «AD» Black 18.
   - «INCOME X3» — btn_gold_r24, то же; ярлык «10» + diamond 22.

### 6. LeaderboardWindow (без аватаров)
Header: diamond + «**Leaderboard**».
ScrollList, строки (prefab `LeaderboardRowPlain`): Image `row`, высота 58, padding L12 R18, spacing 14: «100.» Black 24 #D6E6FF (min width 66) | «Username» ExtraBold 24 белый (flex, ellipsis) | «1000000» Black 26 Value. Между строками 8. В образце 10 строк видно целиком.

### 7. LeaderboardPodiumWindow
Header как в №6.
1. Podium (HorizontalLayoutGroup, 3 колонки равной ширины в порядке **2 – 1 – 3**, spacing 10, padding T8 L6 R6, выравнивание по низу; снизу линия 4 px #06123A). Колонка (столбиком, spacing 6):
   - Avatar круглый: 84 (2-е и 3-е) / 110 (1-е), кольцо цвета медали; Medal 38 по центру внизу, выступает на 16;
   - «Username» ExtraBold 21 (отступ сверху 14); «1000000» Black 22 Value;
   - Пьедестал `podium_{silver|gold|bronze}` на всю ширину колонки, высота 62 / 92 / 44.
2. ScrollList, места 4–10 (prefab `LeaderboardRowSmall`): `row`, высота 58: Medal-plain 38 | Avatar 44 (ring_blue) | Username ExtraBold 22 | очки Black 22.

### 8. LeaderboardMedalsWindow
Header как в №6.
1. ScrollList, строки 1–9 (prefab `LeaderboardRowMedal`), высота 66, spacing 8: Medal 44 | Avatar 52 | Username ExtraBold 24 (flex) | CapsuleDark (padding 6/16) с очками Black 24.
   Места 1/2/3: спрайт строки `row_gold/row_silver/row_bronze`, кольцо `ring_gold/silver/bronze`, медаль цветная. С 4-го: `row`, `ring_blue`, медаль-круг.
2. «···» Black 28 #4CBCFF по центру.
3. Строка игрока **вне скролла** (закреплена): `row_own`, высота 70+5, medal-plain «100» (Black 18), Avatar с `ring_gold`, имя цвета #FFE27A, CapsuleDark с очками.

### 9. LeaderboardFramesWindow
Header как в №6.
ScrollList, строки (prefab `LeaderboardRowFrame`), высота 86, spacing 10: квадратный Avatar 66 (маска `mask_r18` + `ring_sq_*`), Medal 32 в левом верхнем углу аватара со смещением (−10, −10), цифра Black 17 | Username ExtraBold 26 (flex) | очки Black 28 Value. Цвета 1/2/3 — как в №8. В образце видно 8 строк.

## Шаг 5. Скрипты (минимум, без логики игры)

- `WindowView` (база): ссылка на CloseButton, событие `OnClose`, методы `Show()` / `Hide()` (SetActive или CanvasGroup).
- Для каждого окна — свой View с `[SerializeField]` ссылками на тексты/кнопки и методом заполнения, например `ExchangeWindowView.SetData(balance, diamonds, totalCost, rate)`, `TimeAwayWindowView.SetIncome(coins, diamonds, x2, x3)`.
- `LeaderboardRowView.Set(int rank, string name, long score, Sprite avatar)`: сама выбирает медаль, кольцо и фон строки по `rank` (1/2/3 → золото/серебро/бронза, иначе обычные).
- `LeaderboardView.Populate(IList<Entry>)` создаёт строки из префаба в Content ScrollRect; у Podium-варианта первые 3 идут в подиум, остальные в список; у Medals-варианта отдельный `SetPlayer(Entry)` для закреплённой строки.
- `SpriteToggle` для тумблеров звука/вибрации и выбора языка.
- Числа форматировать с пробелом между тысячами («40 000 000»).

## Шаг 6. Проверка

1. Создать тестовую сцену `GoldCardsPreview` с Canvas и всеми 9 окнами, заполнить плейсхолдерами, как на образцах.
2. Сравнить каждое окно с `reference/*.png`: размеры, порядок элементов, цвета, обводки текста, борт снизу у кнопок и панели, крестик за правым верхним углом.
3. Проверить, что кнопки и тумблеры нажимаются, лидерборды прокручиваются, длинное имя обрезается многоточием, а заголовок переносится на 2 строки без наложений.
4. Отчитаться пользователю: список созданных префабов и путь к ним, плюс что отличается от образцов и почему.
