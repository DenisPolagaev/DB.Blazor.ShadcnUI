# Roadmap: реестр shadcn/ui v4

Статус на момент последнего цикла: **портировано всё** — 63 файла реестра из 63, включая
`code-block` и компоненты, которые в апстриме стоят на сторонних библиотеках (`react-day-picker`,
`embla-carousel`, `react-resizable-panels`, `recharts`, `@tanstack/react-table`,
`@shadcn/react/message-scroller`, `@shadcn/react/questionnaire`). Ни одна из них в порт не
перенесена: вместо библиотеки — C# и (где без этого нельзя) один собственный ES-модуль.
Подсветка в `code-block` — необязательный мост к shiki: без подключённого хайлайтера блок
рендерит исходный текст.

Каждое семейство проходит один и тот же цикл, ничего не пропускается:

1. исходник: `https://github.com/shadcn-ui/ui` → `apps/v4/registry/bases/radix/ui/<name>.tsx`
   и стиль `apps/v4/registry/styles/style-nova.css`;
2. порт с дословными семантическими классами (`Variants/*` + `Components/<Name>/*.razor`),
   `data-slot`/`data-state`; утилиты живут в `styles/style-nova.css`, а не в C#;
3. страница в демо-доке (`Docs/*Docs.razor` + запись в `DocCatalog`);
4. `scripts/check-parity.ps1 -ReferenceDir <tsx>` — ни одного пропущенного `cn-*`;
5. `dotnet build DB.Blazor.ShadcnUI.slnx` (net10 + net11) и `dotnet test`;
6. `npm run build` + `npm run build:demo` + `npm run build:highlight` — Tailwind сканирует
   `.razor`/`.cs`, поэтому новые утилиты из портированных классов попадают в закоммиченные
   CSS-бандлы, а shiki собирается в `dp-shiki-highlighter.js` для подсветки блоков кода в доке;
7. коммит в `main` + обновление сабмодуля в `DP.Geoportal`.

## Стили

Базовый стиль — **`nova`**: компоненты несут его семантические классы (`cn-button`, `cn-card-header`,
`cn-dialog-content`, …), а `styles/style-nova.css` под `.style-nova` задаёт размеры, цвета, отступы и
состояния. Контракт `cn-*` общий у всех восьми пресетов shadcn/ui (`nova`, `luma`, `lyra`, `maia`,
`mira`, `rhea`, `sera`, `vega`), поэтому новый пресет — это только его CSS-файл, без правок
компонентов. `new-york-v4` остаётся в реестре для legacy-проектов, но этот порт его больше не
использует. Хост обязан пометить корень: `<html class="style-nova">`.

## Готово (63 файла реестра + `data-table` и `typography`)

accordion, alert, alert-dialog, aspect-ratio, attachment, avatar, badge, breadcrumb, bubble, button,
button-group, calendar, card, carousel, chart, checkbox, code-block, collapsible, combobox, command,
context-menu, data-table, dialog, direction, drawer, dropdown-menu, empty, field, hover-card, input,
input-group, input-otp, item, kbd, label, marker, menubar, message, message-scroller, native-select,
navigation-menu, pagination, popover, progress, questionnaire, radio-group, resizable, scroll-area,
select, separator, sheet, sidebar, skeleton, slider, sonner (toaster), spinner, switch, table, tabs,
textarea, toggle, toggle-group, tooltip, trace, typography.

### Замены сторонних библиотек

| Семейство | Было в апстриме | В порте |
|---|---|---|
| `calendar` / `date-picker` | `react-day-picker` | сетка месяцев на `DateOnly` + `CultureInfo`: single/multiple/range, swap и restart диапазона, hover-превью, caption `label`/`dropdown`, номера недель ISO, `DisabledDays`, `FromDate`/`ToDate`, клавиатура (стрелки/Home/End/PageUp/PageDown, Shift+стрелка для диапазона). Точки расширения DayPicker — параметры: `Modifiers`, форматтеры `Format*`, рендер-фрагменты `DayButton`/`DayContent`/`MonthCaption`/`Chevron`/`WeekNumber`. `date-picker` собирается в доке из `Popover` + `Calendar`, как в апстрим-примерах |
| `carousel` | `embla-carousel` | CSS scroll-snap + `wwwroot/dp-carousel.js`: prev/next/scrollTo, `Align`, `SlidesToScroll`, активный снап, `canScroll*`, RTL и опции embla — `Loop` (наборы клонов с двух сторон и перецентровка на шве), `DragFree`, `Duration`, `SkipSnaps`, `ContainScroll` — плюс плагин autoplay (`AutoPlay`, `AutoPlayDelay`, `StopAutoPlayOnInteraction`, `StopAutoPlayOnMouseEnter`) |
| `resizable` | `react-resizable-panels` | `flex-grow`-панели + `wwwroot/dp-resizable.js`: pointer-drag с `setPointerCapture`, min/max, collapsible, double-click сброса, клавиатура ±1 %/±10 %, `aria-valuenow` |
| `chart` | `recharts` | собственный SVG-движок: band scale, nice-ticks, grouped/stacked bars, line/area, pie/donut, radar и radial, hover-полосы, курсор, tooltip/legend по разметке `chart.tsx`; `ChartConfig` → `--color-*` (light/dark), контейнер измеряется и график масштабируется под его коробку |
| `graph` | mdxcn (соседний реестр, не часть shadcn/ui) | текстовые фигуры без SVG: `Graph`, `GraphSpark`, `GraphHeatmap`, `GraphWaterfall`, `GraphFunnel`, `GraphWaffle`, `GraphSlope`, `GraphUptime`, `GraphDiff`, `GraphInvoice`, `GraphBars`, `GraphStack`, `GraphCompare`, `GraphMatrix`, `GraphPlot`, `GraphRank`, `GraphScore`, `GraphKpi`, `GraphStat`, `GraphMeter`, `GraphBullet`, `GraphCells`, `GraphCheck`, `GraphActivity`, `GraphCalendar`, `GraphTimeline`, `GraphGantt`, `GraphTree`, `GraphFlow`, `GraphTable`, `GraphSheet`, `GraphSpec`, `GraphBoard`, `GraphCountdown`, `GraphTimer`; глиф-рампы (`Shade`/`Ascii`/`Hash`/`Bar`/`Spark`/`Stack`), палитры `Mono`/`Duo`/`Multi`, пунктирная рамка на `repeating-linear-gradient`, токены `--graph-*`; данные — типизированные параметры, анимация — CSS, поэтому фигуры рендерятся в первом HTML-ответе. Не портированы только MDX/YAML-адаптеры `graph-comark` и `graph-knap` — они не нужны вне MDX |
| `data-table` | `@tanstack/react-table` | generic `DataTable<TItem>` на компонентах `Table`: многоуровневая сортировка, глобальный фильтр, текстовые и фасетные фильтры колонок, пагинация, выбор строк с tri-state чекбоксом, видимость/закрепление/перетаскивание колонок, группировка, раскрытие строк и ручные (server-side) режимы |
| `message-scroller` | `@shadcn/react/message-scroller` | C# + `wwwroot/dp-message-scroller.js`: открытие на конце/anchor/начале, автопрокрутка только пока читатель внизу, release-on-scroll-up, tail spacer под якорный прыжок, сохранение первой видимой строки при prepend, очередь `scrollToMessage` до монтирования строки, visibility store (`CurrentAnchorId`/`VisibleMessageIds`), `data-active` кнопки, `data-autoscrolling`/`data-pending-scroll` |
| `questionnaire` | `@shadcn/react/questionnaire` | форма-машина состояний в C#: декларативные дочерние элементы или коллекция `Items`, реестр пунктов, current/first/last, answered/skipped/invalid, выбор radio/checkbox, freeform, shortcuts, validation, progress «Question N of M», roving focus стрелками между действиями, `Submitted` с ответами |
| `typography` | только классы | `TypographyVariants` с дословными строками из `typography-*.tsx` (компонентов в реестре нет) |
| `direction` | `radix-ui` | `DirectionProvider`: cascading `ShadcnDirection` + `dir` на renderless-обёртке |

## Осталось (0)

Все семейства реестра портированы. Оставшиеся ограничения — осознанная граница объёма, а не
незакрытый пункт: подсветка `code-block` требует подключённого моста к shiki, drag в `carousel`
остаётся нативным scroll-snap (без физики embla), `calendar` ограничен григорианским календарём,
`chart` не повторяет Recharts API, а `data-table` — собственная реализация вместо рецепта на
TanStack Table. Подробности — в `docs/PARITY.md`, раздел «Known gaps».

## Анимации

Общие: `animate-in`/`animate-out`, `fade-in-0`/`fade-out-0`, `zoom-in-95`/`zoom-out-95`,
`slide-in-from-*`/`slide-out-to-*`, `animate-accordion-down/up`, `animate-caret-blink`,
`animate-spin`, `animate-pulse`, guard `prefers-reduced-motion`. Новые компоненты подключены к
двухфазному закрытию (`IsVisible` → `data-state="closed"` → удаление через 150–300 мс):
`Collapsible` (200 мс, высота через `syncAccordion`), `NavigationMenu` (100 мс + `data-motion`
`from-*`/`to-*`), `Carousel`/`Resizable`/`MessageScroller` — через свои JS-модули, `Chart` — без
анимаций (статический SVG).
