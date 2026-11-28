# Экосистема shadcn/ui: чего у нас нет и откуда это брать

Дата проверки: 28.11.2026. Звёзды и лицензии сняты с GitHub API, лицензия проверена по `LICENSE*`
в репозитории, а не по бейджу. Все ссылки — на **исходники**, а не на npm-пакеты.

Контекст: у нас портирован весь реестр shadcn/ui v4 (63 семейства), включая `data-table`,
`chart`, `calendar`, `carousel`, `resizable`, `code-block`, `sidebar` и AI-элементы
(`message`, `bubble`, `attachment`, `trace`, `message-scroller`) — то есть базовый слой закрыт.
Ниже — только то, что лежит **поверх** shadcn/ui и чего у нас нет.

## 1. Библиотеки-источники

### 1.1 Dice UI — главный донор «недостающих примитивов»

`https://github.com/sadmann7/diceui` · MIT · ~2.1k★ · 48 `registry:ui` компонентов
(плюс 202 примера в `registry:example`).
Реестр отдаёт исходник целиком, включая код: `https://diceui.com/r/<name>.json`
(например `r/stepper.json`, `r/tour.json`) — это самый удобный способ забрать TSX.

Есть у нас / нет у нас:

| У них | У нас |
| --- | --- |
| `file-upload`, `cropper` | нет (только `Attachment`-чипы) |
| `stepper`, `timeline`, `tour` | нет |
| `color-picker`, `color-swatch`, `time-picker` | нет |
| `phone-input`, `mask-input`, `segmented-input`, `tags-input` | нет |
| `qr-code`, `rating`, `gauge`, `circular-progress` | нет |
| `kanban`, `sortable`, `masonry`, `compare-slider` | нет |
| `media-player`, `relative-time-card`, `stat`, `status` | нет |
| `query-builder`, `faceted`, `key-value`, `mention`, `listbox` | нет (есть `combobox`, `command`) |
| `command-stack`, `action-bar`, `selection-toolbar`, `speed-dial` | нет |
| `scroll-spy`, `editable`, `badge-overflow`, `swap`, `stack`, `banner` | нет |

### 1.2 ReUI — самый широкий набор «взрослых» компонентов

`https://github.com/keenthemes/reui` · MIT · ~4.3k★ · 27 in-house компонентов + все примитивы,
Radix **и** Base UI варианты, установка `npx shadcn@latest add @reui/<name>`.

Уникальное (и самое нужное нам):

* **Data Grid** на TanStack Table v9 + Virtual: сортировка, фильтры, pinning, resize/reorder
  колонок, DnD строк и колонок, row pinning, tree rows, detail rows, spreadsheet-выделение с
  copy/paste, виртуализация строк и колонок, infinite scroll, server-side.
* **Event Calendar**: month / week / day / N-day / agenda, drag-and-drop расписания,
  повторяющиеся события, таймзоны, внешний CRUD-контракт.
* **Gantt**: split tree + timeline, day-to-year, zoom, drag/resize, прогресс, summary rollup.
* **Kanban** (DnD Kit), **Sortable** (вертикальный/сетка/вложенный), **Tree** (headless-tree,
  клавиатура).
* **Stepper** (44 примера), **Timeline** (вертикальный/горизонтальный), **Cascader** (21),
  **Filters** (дерево условий + boolean query), **Date Selector** (пресеты диапазонов),
  **Time Picker**, **Number Field**, **Phone Input**, **Color Picker**, **Emoji Picker**,
  **Rating**, **Signature Pad**, **Scrollspy**, **File Upload**, **File Type** (99 расширений),
  **Frame**, **Icon Stack / Icon Tile**.

Оговорка: 648 «Pro blocks» — платные, у них своя лицензия. Бесплатны и MIT — компоненты.

### 1.3 Kibo UI — по одному сильному компоненту на каждую нашу дыру

`https://github.com/shadcnblocks/kibo` · MIT · ~4.0k★ · пакеты `packages/<name>`.
`npx shadcn@latest add @kibo-ui/<name>`.

`gantt`, `kanban`, `dropzone`, `editor` (Plate/Tiptap), `image-crop`, `image-zoom`, `tree`,
`calendar` + `mini-calendar` (события), `qr-code`, `color-picker`, `credit-card`,
`relative-time`, `tags`, `ticker`, `marquee`, `contribution-graph`, `video-player`,
`dialog-stack`, `choicebox`, `comparison`, `deck`, `glimpse`, `list`, `pill`, `snippet`,
`status`, `stories`, `theme-switcher`, `avatar-stack`, `announcement`, `banner`.
`code-block` и `typography` у нас уже есть — дубли.

### 1.4 coss.com/ui (бывший Origin UI) — 500+ готовых вариантов примитивов

`https://github.com/cosscom/ui` · MIT · ~11.2k★. Origin UI куплен Cal.com; старые компоненты
живут в `apps/origin` (те самые `comp-1 … comp-5xx`), новые — в `apps/ui`.
Это не «новые компоненты», а **полировка того, что у нас есть**: телефоны, валютные и
маскированные поля, пароли со стойкостью, мультиселекты, дата/время, файлы, пустые состояния,
таблицы, фильтры — по 5–15 вариантов на каждый примитив. Полезно как эталон разметки и состояний.

Отдельно, из той же команды:

* `https://github.com/origin-space/event-calendar` · MIT — календарь событий (month/week/day, DnD).
* `https://github.com/origin-space/image-cropper` · MIT — headless-кроппер изображений.

### 1.5 tablecn — если DataTable нужен «как в Excel»

`https://github.com/sadmann7/tablecn` · MIT · ~6.4k★. Data grid на shadcn/ui: сортировка,
фильтры, пагинация, infinite scroll, виртуализация, server-side, DnD, группировка.
У нашего `DataTable<TItem>` уже есть группировка, pinning и selection — нет виртуализации,
resize/reorder колонок, DnD строк и редактирования ячеек.

### 1.6 Точечные репозитории (один компонент — один репозиторий)

| Компонент | Исходник | Лицензия |
| --- | --- | --- |
| Rich text editor (Lexical) | `https://github.com/htmujahid/shadcn-editor` (~1.4k★) | MIT |
| File uploader / dropzone | `https://github.com/sadmann7/file-uploader` (~1.4k★) | MIT |
| Phone input | `https://github.com/omeralpi/shadcn-phone-input` (~970★) | MIT |
| Kanban (DnD Kit) | `https://github.com/Georgegriff/react-dnd-kit-tailwind-shadcn-ui` (~820★) | MIT |
| Tree view (multi-select, DnD) | `https://github.com/neigebaie/shadcn-ui-tree-view` (~450★) | MIT |
| Tree view (простой) | `https://github.com/MrLightful/shadcn-tree-view` (~400★) | MIT |
| Timeline | `https://github.com/timDeHof/shadcn-timeline` (~320★) | MIT |
| PDF-компоненты (счета, отчёты) | `https://github.com/shadcn-labs/pdfcn` (~3.2k★) | MIT |
| Доковые компоненты (callout, steps, terminal) | `https://github.com/shadcn-labs/mdxcn` (~720★) | MIT |
| Блоки и шаблоны (auth, settings, billing) | `https://github.com/shadcnstudio/shadcn-studio` (~2.0k★) | MIT |
| Расширения примитивов (multiple-selector, datetime, dual-range, infinite scroll, autosize textarea) | `https://github.com/hsuanyi-chou/shadcn-ui-expansions` (~1.9k★) | MIT |
| Media/audio UI (knobs, faders, waveform) | `https://github.com/ouestlabs/audio-ui` (~220★) | MIT |
| File upload engine + блоки | `https://github.com/uploadcn/uploadcn` | MIT |

### 1.7 Маркетинг и анимации

| Библиотека | Исходник | Что брать |
| --- | --- | --- |
| Magic UI (~23.6k★, MIT) | `https://github.com/magicuidesign/magicui` (79 `registry:ui`) | `marquee`, `number-ticker`, `dock`, `file-tree`, `avatar-circles`, `animated-list`, `scroll-progress`, `terminal`, `code-comparison`, `tweet-card`, `confetti`, `bento-grid`, `globe`, `icon-cloud`, паттерны фона |
| Cult UI (~7.7k★, MIT) | `https://github.com/nolly-studio/cult-ui` | hero/pricing/testimonial/feature-блоки, AI-блоки, фоны |
| Kokonut UI (~2.4k★, MIT) | `https://github.com/kokonut-labs/kokonutui` | AI-chat и агентские карточки; много пересечений с нашими AI-элементами |
| beUI (~2.0k★, MIT) | `https://github.com/starc007/ui-components` | анимированные кнопки/карточки на Motion |
| Spectrum UI (~1.6k★, Apache-2.0) | `https://github.com/arihantcodes/spectrum-ui` | сборка из Aceternity + Magic UI |
| tweakcn (~10.6k★, Apache-2.0) | `https://github.com/jnsahaj/tweakcn` | не компоненты, а темы: пресеты OKLCH-токенов (можно возить как готовые темы) |

### 1.8 ИИ и медиа

| Библиотека | Исходник | Что брать |
| --- | --- | --- |
| ElevenLabs UI (~2.5k★, MIT) | `https://github.com/elevenlabs/ui` | audio player, waveform, voice picker, orb, transcript, conversation bar, agent-чат — у нас нет ничего аудио/голосового |
| prompt-kit (~3.2k★, MIT) | `https://github.com/ibelick/prompt-kit` | prompt input с вложениями, reasoning, tool, response-stream, chain-of-thought — частично пересекается с нашими AI-элементами |
| Vercel AI Elements (~2.5k★) | `https://github.com/vercel/ai-elements` | **уже портирован** (`attachment`, `bubble`, `message`, `marker`, `trace`, `message-scroller`) |

### 1.9 Прочее, что стоит знать

* `https://github.com/serafimcloud/21st` (MIT, ~5.6k★) — маркетплейс компонентов; лицензия у
  каждого компонента своя, брать поштучно.
* `https://github.com/jnsahaj/tweakcn` — редактор тем (см. выше).
* Официальные `shadcn/ui` blocks (`dashboard-01` уже портирован) — источник остальных блоков
  (login, signup, otp, sidebar-07…) лежит в `shadcn-ui/ui`, `apps/v4/registry/new-york-v4/blocks`.

## 2. Матрица «потребность → откуда брать»

| Потребность | У нас | Лучший исходник |
| --- | --- | --- |
| Загрузка файлов (DnD, прогресс, превью, ошибки) | нет | Kibo `dropzone`; Dice `file-upload`; sadmann7/file-uploader |
| Кроп / зум изображения | нет | Dice `cropper`; Kibo `image-crop`, `image-zoom`; origin-space/image-cropper |
| Rich text editor | нет | Kibo `editor`; shadcn-editor; ReUI rich-text block |
| Stepper / wizard | нет | Dice `stepper`; ReUI `stepper` |
| Timeline (верт./гориз.) | нет | Dice `timeline`; ReUI `timeline` |
| Tree view | нет | ReUI `tree`; Kibo `tree`; neigebaie; Magic UI `file-tree` |
| Kanban | нет | ReUI / Kibo / Dice / Georgegriff |
| Gantt | нет | ReUI / Kibo |
| Event calendar (week/day/agenda + DnD) | `Calendar` — только месяцы | origin-space/event-calendar; ReUI `event-calendar` |
| Data grid: виртуализация, server-side, resize/reorder, DnD, inline-edit | `DataTable` без этого | ReUI `data-grid`; tablecn |
| Фильтры-конструктор, faceted-фильтры | нет | ReUI `filters`, Dice `faceted` |
| Cascader | нет | ReUI `cascader` |
| Color picker / swatch | нет | Dice; Kibo; ReUI |
| Time picker | нет | Dice; ReUI |
| Дата-диапазон с пресетами | `Calendar` без пресетов | ReUI `date-selector`; expansions `datetime-picker` |
| Phone input | нет | Dice; ReUI; omeralpi |
| Tags input / multi-select с чипами | `Combobox` без чипов | Dice `tags-input`; Kibo `tags`; expansions `multiple-selector` |
| Mask / number / segmented input | нет | Dice `mask-input`, `segmented-input`; ReUI `number-field` |
| QR-код | нет | Dice; Kibo |
| Rating | нет | Dice; Kibo; ReUI |
| Emoji picker | нет | ReUI `emoji-picker` |
| Signature pad | нет | ReUI `signature-pad` |
| Tour / onboarding | нет | Dice `tour` |
| Scroll spy | нет | Dice `scroll-spy`; ReUI |
| Sortable / DnD-списки | нет (только `resizable`) | Dice `sortable`; ReUI `sortable` |
| Masonry, compare-slider, badge-overflow, editable, key-value, mention, action-bar, selection-toolbar, speed-dial, swap, stack, banner, query-builder | нет | Dice UI (всё) |
| Gauge / circular progress / stat / status | `Progress` линейный | Dice (`gauge`, `circular-progress`, `stat`, `status`) |
| Relative time | нет | Kibo `relative-time`; Dice `relative-time-card` |
| Media player / video player | нет | Kibo `video-player`; Dice `media-player` |
| Audio: waveform, voice picker, orb, transcript | нет | ElevenLabs UI; ouestlabs/audio-ui |
| Credit card input | нет | Kibo `credit-card` |
| Contribution graph, ticker, marquee, dock, number ticker, avatar circles | нет | Kibo; Magic UI |
| Sankey / slope / sparkline / gauge графики | `Chart` — bar/line/area/pie/radar/radial | ReUI chart-блоки (часть платная) |
| PDF: счёт, отчёт, печать | нет | pdfcn |
| Доковые callout/steps/terminal/timeline | нет | mdxcn |
| Блоки auth/settings/billing/CRM | только `dashboard-01` | shadcn-studio; ReUI Pro (платно) |

## 3. Порядок портирования

**Волна 1 — нужно любому продукту, дешевле всего переносится:**
`file-upload`/`dropzone`, `stepper`, `timeline`, `tree`, `color-picker`, `time-picker`,
`date-selector`, `phone-input`, `tags-input`, `mask-input`, `qr-code`, `rating`, `sortable`,
`tour`, `relative-time`.

**Волна 2 — дашборды и админки (наш основной сценарий, DP.Geoportal):**
виртуализация + server-side + resize/reorder в `DataTable`, `event-calendar`, `kanban`, `gantt`,
`filters`, `cascader`, `stat`/`status`/`gauge`, `scroll-spy`, `cropper`.

**Волна 3 — контент и ИИ:**
rich text editor, `media-player`/`video-player`, audio/waveform (ElevenLabs UI), `pdfcn`,
`mdxcn`, `marquee`/`dock`/`number-ticker`/`bento-grid`.

**Волна 4 — нишевое:**
`signature-pad`, `emoji-picker`, `compare-slider`, `masonry`, `credit-card`,
`contribution-graph`, `query-builder`.

## 4. Лицензии: что брать нельзя

| Репозиторий | Причина |
| --- | --- |
| `imskyleen/animate-ui` (~5.1k★) | **MIT + Commons Clause** — запрет продажи; в MIT-пакет нельзя |
| Aceternity UI | публичного репозитория с исходниками нет; лицензия не open-source — только переписывать идеи, не код |
| Franken UI | построен на UIkit, а не на shadcn/ui — другая модель разметки |
| ReUI «Pro blocks», Cult UI Pro, Kokonut Pro | платные части, отдельная лицензия |

`shadcn-studio` отдаёт `NOASSERTION` в API, но `LICENSE.md` в репозитории — MIT (проверено).
`ai-elements` — `NOASSERTION` в API; мы уже портировали его ранее, при обновлении сверять `LICENSE`.

## 5. Как забирать исходники

```bash
# Dice UI: исходник целиком внутри JSON (включая content)
curl https://diceui.com/r/stepper.json

# Kibo UI и ReUI: через shadcn CLI, дальше — в node_modules/@…/<name>
npx shadcn@latest add @kibo-ui/tree
npx shadcn@latest add @reui/data-grid

# Официальный реестр (blocks, charts, примеры)
npx shadcn@latest add https://ui.shadcn.com/r/styles/nova/button.json
```

Важно: это React/TSX. Для нас ценность — **контракт разметки, CSS-классы, состояния
`data-*` и спецификация поведения**, а не код. Перенос делается как обычно:
`Variants/*` + `Components/<Name>/*.razor`, стили — в `styles/style-nova.css`, поведение —
C# + маленький ES-модуль в `wwwroot` (как `dp-carousel.js`, `dp-resizable.js`).
Внешние зависимости React-мира (`dnd-kit`, TanStack Virtual, Embla, Tiptap) не тянем —
заменяем pointer-events/scroll-механикой и SVG.

Пересечения библиотек, список уникальных компонентов, готовые блоки и выбор лучшей
реализации для каждого дубля — в `docs/ECOSYSTEM-DIFF.md`.
