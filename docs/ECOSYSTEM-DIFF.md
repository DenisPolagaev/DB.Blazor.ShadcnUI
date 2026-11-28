# Диф экосистемы: пересечения, уникальное, блоки и выбор лучшей реализации

Дополнение к `docs/ECOSYSTEM.md`. Здесь: что дублируется между библиотеками, что есть только
в одной, какие есть готовые блоки и **какую реализацию брать**, если компонент есть в нескольких.

Данные: GitHub API + `registry.json` каждой библиотеки на 28.11.2026. «Примеров» — число
`registry:example` у компонента (мера проработанности и вариативности).

## 0. Кто с кем сравнивается

| Библиотека | Лицензия | Компонентов | Примеров | Блоков | Обновлён | База |
| --- | --- | --- | --- | --- | --- | --- |
| Dice UI | MIT | 48 | 202 | — | 28.11.2026 | Base UI |
| ReUI | MIT | 87 (27 своих + 60 обёрток) | 169 строк-примеров | 648 Pro (платно) | 16.10.2026 | Radix + Base UI |
| Kibo UI | MIT | ~41 | — | — | **04.05.2026** | Radix |
| coss.com/ui (ex-Origin) | MIT | 59 + 40 legacy | 532 `p-*` + 600 `comp-*` | 532 примера-блока | 26.11.2026 | Base UI (legacy — Radix) |
| Magic UI | MIT | 79 | 177 | — | 27.11.2026 | Radix / CSS |
| Cult UI | MIT | 150+ | — | 1 | 29.10.2026 | Radix |
| Kokonut UI | MIT | 121 | — | — | 28.11.2026 | Radix |
| ElevenLabs UI | MIT | 17 | 17 | 10 | 16.11.2026 | Radix |
| prompt-kit | MIT | 22 | — | 11 | 28.09.2026 | Radix |
| mdxcn | MIT | ~48 | — | — | 11.11.2026 | свои примитивы |
| pdfcn | MIT | ~28 | — | 24 | 11.11.2026 | Takumi / Forme |
| shadcn-studio | MIT | 697 вариантов в 32 семействах | — | 33 | 20.08.2026 | Radix |
| Vercel AI Elements | **Apache-2.0** | 48 | — | — | 14.10.2026 | Radix |
| tablecn | MIT | data grid | — | — | 28.11.2026 | TanStack |

Kibo — единственный, кто не обновлялся полгода: часть компонентов отстаёт от shadcn v4 (Base UI,
новые `data-slot`). Это учитывается в выборе ниже.

## 1. Пересечения → какую реализацию брать

| Возможность | Где есть | Берём | Почему |
| --- | --- | --- | --- |
| Data grid: виртуализация, pinning, resize/reorder, DnD, inline-edit, copy/paste | ReUI (34), tablecn, coss | **ReUI** | 34 примера + 12 отдельных разделов фич, TanStack v9 + Virtual, Radix **и** Base UI, свежий |
| Календарь событий (week/day/agenda, DnD, TZ, recurring) | ReUI (5), origin-space/event-calendar | **ReUI** | больше видов, внешний CRUD-контракт; у origin-space последний коммит 12.2025 |
| Gantt | ReUI (7), Kibo | **ReUI** | split tree + zoom + drag/resize + summary rollup; Kibo не обновлялся с 05.2026 |
| Kanban | ReUI (6), Dice (2), Kibo, Cult, Georgegriff | **ReUI** | DnD Kit, динамический overlay, композируемые карточки, 6 примеров |
| Tree view | ReUI (7), Kibo, coss, neigebaie, MrLightful | **ReUI** | headless-tree: полная клавиатура и ARIA, 7 примеров. Если нужен DnD + multi-select — `neigebaie` (но 04.2025) |
| Загрузка файлов | ReUI (10), Dice (8), Kibo, Kokonut, Cult, prompt-kit | **ReUI** | 10 примеров, прогресс/валидация/превью; Dice — ближайшая альтернатива |
| Кроп изображения | Dice (5), Kibo, coss, origin-space | **Dice** | zoom + rotate + aspect + output, 5 примеров, свежий; origin-space — headless-минимум |
| Rich text editor | Kibo (Plate), shadcn-editor (Lexical) | **Kibo** | единственный полный (slash-меню, тулбар, таблицы, упоминания); свежесть — у shadcn-editor |
| Stepper / wizard | ReUI (44), Dice (4), coss | **ReUI** | 44 примера, валидация на шаг, горизонтальный/вертикальный |
| Timeline | ReUI (12), Dice (6), coss, timDeHof | **ReUI** | вертикальный + горизонтальный, статусы, rich content |
| Color picker | ReUI (15), Dice (4), Kibo, Cult | **ReUI** | HEX/RGB/HSL/HSB/**OKLCH** + eyedropper + пресеты — совпадает с нашими oklch-токенами |
| Time picker | ReUI (13), Dice (8) | **ReUI** | часы/минуты/секунды/AM-PM, ввод текстом, шаг |
| Дата-диапазон с пресетами | ReUI (4), coss (9), expansions | **ReUI** | пресеты диапазонов + календарь — то, чего нет в нашем `Calendar` |
| Phone input | ReUI (8), Dice (3), omeralpi | **ReUI** | селектор страны + форматирование + 8 примеров; omeralpi — если нужен один лёгкий компонент |
| Tags / multi-select с чипами | Dice (4), Kibo, coss, expansions, sersavan | **Dice** | вставка из буфера, валидация, клавиатура; Kibo — проще |
| Маскированный / сегментный ввод | Dice (mask 5, segmented 4), coss (input-mask 6) | **Dice** | два разных компонента с примерами |
| QR-код | Dice (4), Kibo | **Dice** | логотип, цвета, скачивание; Kibo устарел |
| Rating | ReUI (9), Dice (4), Kibo, Kokonut | **ReUI** | половина звезды, read-only, свои иконки |
| Signature pad | ReUI (12), Kokonut | **ReUI** | давление/скорость штриха, undo/redo, touch |
| Emoji picker | ReUI (8) | **ReUI** | единственный с поиском, shortcode, тоном кожи, виртуализацией |
| Sortable / DnD-списки | ReUI (8), Dice (4), Cult | **ReUI** | вертикальный, сетка, вложенный |
| Медиаплеер / видео | Dice (6), Kibo, Cult | **Dice** | 6 примеров, media-chrome (меню качества/скорости/субтитры) |
| Аудио, waveform, голос | ElevenLabs UI (17 + 10 блоков), Kokonut, Cult | **ElevenLabs UI** | единственный полный набор: waveform, live-waveform, orb, voice-picker, mic, transcript, conversation |
| Prompt composer (вложения, модель, действия) | prompt-kit, ElevenLabs, coss (13), Kokonut | **prompt-kit** | `prompt-input` + suggestions + actions + file-upload — эталон для ИИ-чата |
| Markdown + стриминг ответа | prompt-kit | **prompt-kit** | `markdown`, `response-stream`, `thinking-bar` — других нет |
| Reasoning / CoT / tool / sources | prompt-kit, Vercel AI Elements | **AI Elements** | upstream под наше уже портированное семейство; **Apache-2.0**, нужен NOTICE |
| Tour / онбординг по элементам | Dice (2) | **Dice** | единственный компонент (у остальных — только блоки онбординга) |
| Scroll spy | Dice (3), ReUI (2), Kokonut | **Dice** | 3 примера, синхронизация с hash/фокусом |
| Masonry | Dice (3) | **Dice** | единственный |
| Сравнение «до/после» слайдером | Dice (4), Kibo (таблица — другое) | **Dice** | клавиатура + pointer, 4 примера |
| Credit card input | Kibo, Kokonut | **Kibo** | маска, определение бренда, срок/CVC |
| Relative time | Kibo, Dice | **Kibo** | тултип с полной датой, авто-обновление; Dice — вариант «карточка» |
| Gauge / circular progress | Dice (4 + 3), Kokonut, Magic UI | **Dice** | SVG-дуга + `aria-valuenow`, 7 примеров суммарно |
| Stat / status | Dice (4 + 4) | **Dice** | единственные как компоненты |
| Marquee | Magic UI (4), Dice (4), Kibo | **Magic UI** | канон, чистый CSS, без JS-зависимостей |
| Number ticker / rolling number | Magic UI (3), Kibo, Cult | **Magic UI** | пружинная анимация цифр, 3 примера |
| Dock (macOS) | Magic UI, Cult | **Magic UI** | канон, magnification на transform |
| Bento grid | Magic UI, Kokonut | **Magic UI** | простая сетка без анимаций-зависимостей |
| Фоны и паттерны | Magic UI (12+), Cult (bg-/shader-), Kokonut (caustics/halftone/ink/topo) | **Magic UI** | все CSS/SVG; Kokonut — если нужен canvas/shader-эффект |
| Текстовые анимации | Magic UI (16), Cult, Kokonut | **Magic UI** | самый большой набор: typing, word-rotate, morphing, kinetic, comic, glyph, 3d-flip |
| Confetti | Magic UI (8) | **Magic UI** | 8 примеров, canvas |
| Tweet / social embed | Magic UI, Cult | **Magic UI** | `tweet-card` + `client-tweet-card` |
| Contribution graph | Kibo | **Kibo** | единственный |
| File tree (декоративный) | Magic UI, Kibo, Cult | **Magic UI** | чистый CSS-вариант; функциональное дерево — ReUI `tree` |
| Terminal | Magic UI, Cult, mdxcn, Kokonut | **mdxcn** для доков, **Magic UI** для hero | разные задачи, не конкурируют |
| Callout / steps / quote / keys / changelog | mdxcn | **mdxcn** | единственные |
| Glyph-графики: spark, heatmap, waterfall, funnel, waffle, slope, tree, uptime, diff, invoice | mdxcn | **mdxcn** | текстовая отрисовка, без SVG — идеально переносится в Razor |
| PDF-документы | pdfcn | **pdfcn** | единственный: счета, отчёты, накладные, пропуска |
| Cascader (многоуровневый выбор) | ReUI (21) | **ReUI** | единственный, 21 пример |
| Конструктор фильтров | ReUI `filters` (12), Dice `query-builder` (5) | **ReUI** для chip-UI, **Dice** для boolean-дерева | разные UX, оба нужны при разных задачах |
| Faceted-фильтры | Dice (5), coss, **у нас уже есть** | — | в `DataTable` уже `DataTableColumnFilterKind.Faceted` |
| Action bar / selection toolbar | Dice (2 + 2) | **Dice** | единственные |
| Mention / key-value / listbox / speed-dial / swap / stack / banner / editable / query builder / mask / angle-slider / badge-overflow / command-stack / presentation (pptx) / fps / scroller / responsive-dialog | Dice | **Dice** | всё это есть только у Dice |

## 2. Уникальное по библиотекам

### Dice UI — «недостающие примитивы» (48)
`action-bar`, `angle-slider`, `badge-overflow`, `banner`, `color-swatch`, `command-stack`,
`compare-slider`, `cropper`, `editable`, `file-upload`, `fps`, `gauge`, `circular-progress`,
`key-value`, `listbox`, `marquee`, `mask-input`, `masonry`, `media-player`, `mention`,
`presentation` (рендер pptx), `qr-code`, `query-builder`, `rating`, `relative-time-card`,
`responsive-dialog`, `scroll-spy`, `scroller`, `segmented-input`, `selection-toolbar`,
`sortable`, `speed-dial`, `stack`, `stat`, `status`, `stepper`, `swap`, `tags-input`,
`time-picker`, `timeline`, `tour`, `cascader`-а нет, но `listbox`/`combobox` есть.

### ReUI — «взрослые» дашборд-компоненты (27 своих)
`data-grid`, `event-calendar`, `gantt`, `kanban`, `tree`, `cascader`, `filters`, `stepper`,
`timeline`, `sortable`, `color-picker`, `time-picker`, `date-selector`, `emoji-picker`,
`file-upload`, `file-type` (99 расширений), `signature-pad`, `scrollspy`, `number-field`,
`phone-input`, `rating`, `frame`, `icon-stack`, `icon-tile`, `autocomplete`, `code-block`,
`alert`/`badge` (расширенные варианты).
Плюс 60 обёрток shadcn-компонентов с примерами (Button 61, Input Group 40, Avatar 35, Select 33…).

### Kibo UI — точечные «тяжёлые» компоненты (~41)
`gantt`, `kanban`, `dropzone`, `editor`, `image-crop`, `image-zoom`, `tree`, `calendar`,
`mini-calendar`, `qr-code`, `color-picker`, `credit-card`, `relative-time`, `tags`, `ticker`,
`marquee`, `contribution-graph`, `video-player`, `dialog-stack`, `choicebox`, `comparison`,
`deck`, `glimpse`, `list`, `pill`, `sandbox`, `snippet`, `status`, `stories`, `theme-switcher`,
`avatar-stack`, `announcement`, `banner`, `patterns`, `spinner`, `table`.

### coss.com/ui (ex-Origin UI) — вариативность, а не новые компоненты
`comp-01…comp-600` (legacy Origin) + 532 блока-примера `p-*` по 56 семействам
(button 40, input-group 28, calendar 25, select 24, slider 23, group 22, avatar 21, …).
Новые собственные: `composer`, `fieldset`, `frame`, `group`, `meter`, `number-field`,
`otp-field`, `preview-card`, `segmented-control`, `toolbar`, `menu`, `checkbox-group`,
`autocomplete`, `chat`.

### Magic UI — маркетинг и motion (79)
`marquee`, `dock`, `number-ticker`, `file-tree`, `avatar-circles`, `animated-list`,
`scroll-progress`, `terminal`, `bento-grid`, `globe`, `icon-cloud`, `orbiting-circles`,
`tweet-card`, `confetti`, `hero-video-dialog`, `safari`/`iphone`, `code-comparison`,
`magic-card`, `neon-gradient-card`, `shine-border`, `border-beam`, `animated-beam`, `lens`,
`pointer`, `smooth-cursor`, `progressive-blur`, `meteors`, `particles`, `retro-grid`,
`light-rays`, `dotted-map`, `warp-background`, `dither`, `backlight`, `pixel-image`,
`video-text`, `highlighter`, паттерны (grid/dot/striped/hexagon/flickering) и 16 текстовых
анимаций (`text-animate`, `word-rotate`, `typing-animation`, `morphing-text`, `kinetic-text`…).

### Cult UI — дизайн-эксперименты и «железо» (150+)
Семейства `halo-*` (14: dropzone/field/input/select/tabs/toast/toggle-group…),
`family-*`, `texture-*`, `neumorph-*`, `organic-*`, `bg-*`/`shader-*`/`canvas-fractal-grid`,
мокапы устройств (`apple-iphone-17-pro`, `apple-keyboard`, `apple-watch-ultra`,
`apple-pro-display-xdr`, `mac-screen`, `mock-browser-window`),
голосования (`choice-poll`, `feature-poll`, `vote-tally`, `poll-widget`),
`dynamic-island`, `intro-disclosure`, `expandable-screen`, `floating-panel`, `morph-surface`,
`distorted-glass`, `fluted-glass`, `lightboard`, `timer`, `rolling-number`, `three-d-carousel`,
`logo-carousel`, `kanban-board`, `sortable-list`, `file-icons`, `prompt-composer`, `prompt-library`.
Плюс вендорит **весь** набор Vercel AI Elements (47 файлов) — как источник не нужен, upstream лучше.

### Kokonut UI — ИИ-чат + «игрушечные» инпуты (121)
30 `ai-*` (tool-approval, diff-review, context-meter, memory, message-queue, citations,
handoff, redact, model-selector, voice, synced-transcript…),
`amount-pad`, `wheel-picker`, `slot-picker`, `seat-map`, `timezone-planner`, `location-picker`,
`lightbox-grid`, `focal-point-picker`, `photo-straighten`, `clip-trimmer`, `contact-sheet`,
`receipt-printer`, `boarding-pass`, `card-field`, `card-flip`, `card-stack`, `currency-transfer`,
`detent-dial`, `liquid-gauge`, `liquid-glass-card`, `signature-pad`, `slide-to-confirm`,
`split-flap-text`, `status-island`, `team-selector`, `tip-selector`, `undo-button`, `uptime-card`,
`action-search-bar`, `notification-stack`, `pull-cord`, `save-button`, `scroll-index`.

### ElevenLabs UI — звук и голос (17 + 10 блоков)
`audio-player`, `waveform`, `live-waveform`, `bar-visualizer`, `orb`, `voice-picker`,
`voice-button`, `mic-selector`, `speech-input`, `transcript-viewer`, `conversation`,
`conversation-bar`, `scrub-bar`, `matrix`, `message`, `response`, `shimmering-text`.
Блоки: `voice-chat-01/02/03`, `voice-form-01`, `voice-nav-01`, `transcriber-01`,
`realtime-transcriber-01`, `speaker-01`, `music-player-01/02`, `pong-01`.

### prompt-kit — ИИ-композер и стриминг (22 + 11 блоков)
`prompt-input`, `prompt-suggestion`, `chat-container`, `message`, `markdown`, `code-block`,
`reasoning`, `chain-of-thought`, `tool`, `source`, `steps`, `system-message`, `thinking-bar`,
`response-stream`, `text-shimmer`, `loader`, `scroll-button`, `feedback-bar`, `file-upload`,
`image`, `jsx-preview`, `chatbot`.
Блоки: `full-chat-app`, `full-conversation`, `conversation-prompt-input`,
`conversation-actions`, `conversation-avatars`, `conversation-scroll-bottom`,
`prompt-input-actions`, `prompt-input-suggestions`, `prompt-autocomplete-highlight`,
`sidebar-chat-history`, `tool-calling`.

### mdxcn — текстовая графика и доки (~48)
`graph-spark`, `graph-heatmap`, `graph-waterfall`, `graph-funnel`, `graph-waffle`,
`graph-slope`, `graph-tree`, `graph-timeline`, `graph-gantt`, `graph-uptime`, `graph-diff`,
`graph-compare`, `graph-matrix`, `graph-flow`, `graph-invoice`, `graph-rank`, `graph-score`,
`graph-kpi`, `graph-stat`, `graph-meter`, `graph-bullet`, `graph-cells`, `graph-check`,
`graph-countdown`, `graph-timer`, `graph-plot`, `graph-spec`, `graph-stack`, `graph-table`,
`graph-sheet`, `graph-board`, `graph-bars`, `graph-activity`, `graph-calendar`, `graph-frame`,
`graph-comark` + `callout`, `steps`, `terminal`, `keys`, `quote`, `changelog`, `faq`,
`decision`, `endpoint`, `env`, `annotate`, `chat`, `mdx`.

### pdfcn — PDF-документы (~28 + 24 блока)
Примитивы: `page-header`, `page-footer`, `page-number`, `page-break`, `keep-together`,
`section`, `stack`, `divider`, `text`, `heading`, `list`, `table`, `data-table`, `key-value`,
`graph`, `signature`, `qrcode`, `watermark`, `pdf-image`, `link`, `form`, `card`, `badge`,
`alert`.
Блоки: 6 вариантов invoice, 4 отчёта (financial/marketing/operations/security),
`packing-slip`, `shipping-label`, `work-order`, `gift-certificate`, `event-ticket`,
`event-agenda`, `medical-intake-form`, `meeting-minutes`, `lesson-plan`, `press-release`.

### shadcn-studio — 697 вариантов + 33 блока
Варианты: `button` 47, `input` 46, `select` 38, `alert` 30, `tabs` 29, `dialog` 26,
`calendar` 25, `badge` 24, `avatar` 21, `textarea` 21, `sonner` 20, `switch` 20,
`checkbox` 19, `card` 17, `tooltip` 17, `accordion` 16, `button-group` 16,
`dropdown-menu` 16, `table` 16, `pagination` 15, `input-otp` 10, `input-mask` 6, `form` 10.

### Vercel AI Elements — 48 (Apache-2.0)
У нас портировано 6 (`attachment`, `bubble`, `marker`, `message`, `message-scroller`, `trace`).
Не портировано ~42: `prompt-input`, `conversation`, `reasoning`, `chain-of-thought`, `tool`,
`task`, `plan`, `queue`, `checkpoint`, `artifact`, `canvas`, `web-preview`, `jsx-preview`,
`sources`, `inline-citation`, `suggestion`, `code-block`, `terminal`, `stack-trace`,
`test-results`, `schema-display`, `package-info`, `model-selector`, `speech-input`,
`mic-selector`, `voice-selector`, `transcription`, `audio-player`, `video-player`, `image`,
`open-in-chat`, `environment-variables`, `commit`, `confirmation`, `persona`, `agent`,
`toolbar`, `shimmer`, `snippet`, `file-tree`, `context`, `controls`/`edge`/`node`/`panel`
(React Flow).

## 3. Готовые блоки

| Источник | Блоков | Что есть | Лицензия |
| --- | --- | --- | --- |
| **shadcn-studio** | 33 | auth: `login-page-01`, `register-01`, `forgot-password-01`, `reset-password-01`, `two-factor-authentication-01`, `verify-email-01`; лендинг: `hero-section-01`, `features-section-01`, `cta-section-01`, `faq-component-01`, `footer-component-01`, `navbar-component-01`, `logo-cloud-01`, `testimonials-component-01`, `social-proof-01`, `team-section-01`, `gallery-component-01`, `blog-component-01`, `about-us-page-01`, `contact-us-page-01`, `error-page-01`, `portfolio-01`, `pricing-component-01`, `product-list-01`, `app-integration-01`; дашборд: `datatable-transaction`, `chart-sales-metrics`, `statistics-card-01`, `widget-product-insights`, `widget-total-earning`, `dashboard-dialog-01`, `dropdown-profile`, `dropdown-language` | MIT, бесплатно |
| **coss.com/ui** | 532 | не «страницы», а варианты каждого примитива (`p-button-1…40`, `p-calendar-1…25`, `p-composer-1…13`, `p-otp-field-1…9`) | MIT |
| **ReUI** | 648 | 77 категорий: App Shell, Auth, Dashboard, Settings, Onboarding, Wizard, Profile, Billing, CRM, Inventory, Users, AI Chat, Agent Activity, eCommerce (cart/checkout/wishlist/receipt), маркетинг (Hero/CTA/Pricing/FAQ/Blog) | **Pro, платно** |
| **pdfcn** | 24 | счета, отчёты, накладные, пропуска, work order, event ticket | MIT |
| **prompt-kit** | 11 | полный чат, conversation-* , prompt-input-*, sidebar-chat-history, tool-calling | MIT |
| **ElevenLabs UI** | 10 | voice-chat-01/02/03, voice-form, voice-nav, transcriber, realtime-transcriber, speaker, music-player-01/02, pong | MIT |
| **Cult UI** | 1 | `authentication-01` | MIT |
| **shadcn/ui (upstream)** | ~24 | `dashboard-01` **уже портирован**; `sidebar-01…16`, `login-01…05`, `signup-01`, `otp-01/02` — ещё нет; 70 chart-примеров — нет | MIT |
| Dice / Kibo / Magic / Kokonut | 0 | только компоненты, блоков нет | MIT |

Итог по блокам: бесплатно и по делу — **shadcn-studio** (auth + лендинг + виджеты),
**pdfcn** (документы), **prompt-kit** (чат), **ElevenLabs** (голос). ReUI-блоки не берём:
платные. Культовский «authentication-01» смысла не имеет — он один.

## 4. Best-of: что брать и откуда

| # | Компонент | Источник | Альтернатива |
| --- | --- | --- | --- |
| 1 | Data grid (виртуализация, pinning, DnD, edit) | ReUI `data-grid` | tablecn |
| 2 | Event calendar | ReUI | origin-space/event-calendar |
| 3 | Gantt | ReUI | Kibo |
| 4 | Kanban | ReUI | Dice |
| 5 | Tree | ReUI | neigebaie (DnD/multi-select) |
| 6 | File upload | ReUI | Dice |
| 7 | Cropper | Dice | Kibo |
| 8 | Rich text editor | Kibo | shadcn-editor |
| 9 | Stepper | ReUI (44) | Dice |
| 10 | Timeline | ReUI | Dice |
| 11 | Color picker (OKLCH) | ReUI | Dice |
| 12 | Time picker | ReUI | Dice |
| 13 | Date range + пресеты | ReUI | coss |
| 14 | Phone | ReUI | omeralpi |
| 15 | Tags input | Dice | Kibo |
| 16 | Mask / segmented input | Dice | coss |
| 17 | QR | Dice | Kibo |
| 18 | Rating | ReUI | Dice |
| 19 | Signature | ReUI | Kokonut |
| 20 | Emoji picker | ReUI | — |
| 21 | Sortable | ReUI | Dice |
| 22 | Медиаплеер | Dice | Kibo |
| 23 | Аудио / голос | ElevenLabs UI | — |
| 24 | Prompt composer | prompt-kit | coss `composer` |
| 25 | Markdown / стриминг | prompt-kit | — |
| 26 | Reasoning / tool / sources | AI Elements (Apache-2.0) | prompt-kit |
| 27 | Tour | Dice | — |
| 28 | Scroll spy | Dice | ReUI |
| 29 | Masonry | Dice | — |
| 30 | Compare slider | Dice | — |
| 31 | Credit card | Kibo | Kokonut |
| 32 | Relative time | Kibo | Dice |
| 33 | Gauge / circular | Dice | Kokonut |
| 34 | Stat / status | Dice | — |
| 35 | Marquee | Magic UI | Dice |
| 36 | Number ticker | Magic UI | Kibo |
| 37 | Dock | Magic UI | Cult |
| 38 | Bento / фоны / паттерны | Magic UI | Kokonut (shader) |
| 39 | Текстовые анимации | Magic UI | Cult |
| 40 | Confetti | Magic UI | — |
| 41 | Tweet card | Magic UI | Cult |
| 42 | Contribution graph | Kibo | — |
| 43 | Terminal (доки) | mdxcn | Magic UI |
| 44 | Callout / steps / keys | mdxcn | — |
| 45 | Текстовые графики | mdxcn | — |
| 46 | PDF | pdfcn | — |
| 47 | Cascader | ReUI | — |
| 48 | Фильтры | ReUI `filters` + Dice `query-builder` | — |
| 49 | Блоки auth / лендинга | shadcn-studio | shadcn upstream |
| 50 | Chore-компоненты (action-bar, mention, key-value, listbox, speed-dial…) | Dice | — |

## 5. Что не берём (дубли того, что у нас уже есть)

`avatar-group` / `avatar-stack` / `avatar-circles` → наш `AvatarGroup`;
`code-block` (Kibo/ReUI/Magic/prompt-kit) → наш `CodeBlock` с shiki;
`message` / `bubble` / `conversation` / `chat` / `message-scroller` → наши AI-элементы;
`command`, `combobox`, `table`, `sidebar`, `carousel`, `resizable`, `chart`, `calendar`
(базовый) → уже портированы; `faceted` → уже есть в `DataTable`;
анимированные кнопки BeUI/Magic → это варианты `Button`, а не компоненты;
`tremor` → Apache-2.0, но у нас уже свой `Chart`.

Отдельно: **AI Elements — Apache-2.0**, не MIT. Использовать можно, но при переносе
сохранять уведомление (в `THIRD-PARTY-NOTICES.md` строки про Vercel сейчас нет — добавить
при следующем переносе AI-компонентов).
