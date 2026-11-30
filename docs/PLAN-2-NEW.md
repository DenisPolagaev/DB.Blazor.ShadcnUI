# План 2 — новые компоненты (ревизия 3, после аудита)

Пересмотрел исходный список (`docs/ECOSYSTEM.md`, §2 «Матрица потребность → источник» и
`docs/ECOSYSTEM-DIFF.md`) построчно и проверил каждую строку по коду: библиотека, демо, план 1.
Нашлось **18 позиций, которые были срезаны слишком агрессивно** — в основном там, где «покрыто»
означало «есть текстовая фигура» или «нативный input». Они возвращены.

Итог: **43 компонента + 2 опциональных**, из них 18 восстановленных.

Критерий «покрыто» теперь строгий: покрыто только если существующий компонент даёт **ту же
функцию и тот же уровень API** (форматирование, клампинг, ARIA, клавиатура, данные). Иначе — новый.

---

## 1. Аудит исходного списка

### Формы и ввод

| Предлагалось | Вердикт | Чем закрыто / почему |
| --- | --- | --- |
| Загрузка файлов (DnD, прогресс, превью) | **в плане** | `FileUpload` (ReUI) |
| Кроп/зум | **в плане** | `Cropper` (Dice) |
| Rich text editor | **в плане** | `RichTextEditor` (Kibo) |
| Stepper / wizard | **в плане** | `Stepper` (ReUI) |
| Mask input | сделано (U1) | `Input.Mask` |
| Segmented input | сделано (U2) | `InputOTP.Pattern` |
| Tags / multi-select с чипами | сделано (U3 + Combobox chips) | `Combobox.Creatable` |
| **Number field (Min/Max/Step/Format)** | **восстановлено** | нативный `type=number` даёт только валидацию: нет `Format`/`Decimals`, не клампит, нет внешних stepper'ов → `NumberField` |
| **Phone input** | **восстановлено** | маска (U1) не даёт страну, per-country формат и валидацию → `PhoneInput` |
| **Time picker** | **восстановлено** | нативный `type=time` не даёт колонок час/мин/AM-PM, шага, текстового ввода → `TimePicker` |
| **Emoji picker** | **восстановлено** | `Popover`+`Command` не дают базу эмодзи, поиск, shortcode, тон кожи, виртуализацию → `EmojiPicker` |
| Дата-диапазон с пресетами | сделано | `CalendarDocs` («Date Picker», «With Presets») |
| Color picker | **в плане** | `ColorPicker` (ReUI, OKLCH) |
| Rating | **в плане** | `Rating` (ReUI) |
| QR-код | **в плане** | `QrCode` (Dice) |
| Signature pad | **в плане** | `SignaturePad` (ReUI) |
| Tour / onboarding | **в плане** | `Tour` (Dice) |
| **Credit card input** | **восстановлено** | U1-маска не даёт бренд, Luhn, срок/CVC-группы → `CreditCardInput` (Kibo) |
| Cascader | **восстановлено** | режим `Combobox` не даёт колонки, drill-down, breadcrumb, async-уровни → `Cascader` (ReUI) |
| `Editable` | не нужно | `Input` + inline-edit в `DataTable` (U9) |
| `Listbox` | не нужно | `Select` / `Combobox` |
| `KeyValue` | не нужно | `Table` / `Item` |

### Структура и навигация

| Предлагалось | Вердикт | Чем закрыто / почему |
| --- | --- | --- |
| Tree view | **в плане** | `Tree` (ReUI, ARIA/клавиатура) |
| Sortable / DnD-списки | **в плане** | `Sortable` (ReUI) |
| Scroll spy | **в плане** | `ScrollSpy` (Dice) |
| Action bar / selection toolbar | **в плане** | `ActionBar` |
| **Timeline (верт./гориз.)** | **восстановлено** | `GraphTimeline` — текстовая фигура, не интерактивный фид → `Timeline` (ReUI) |
| **Query builder (вложенные AND/OR)** | **восстановлено** | `DataTableFilterBar` — плоские фильтры, не дерево правил → `QueryBuilder` (Dice) |
| **Mention** | **восстановлено** | `Textarea`+`Combobox` не дают caret-триггер, навигацию по списку и вставку → `Mention` (Dice) |
| **Compare slider (до/после)** | **восстановлено** | `Slider` не даёт pointer/keyboard-разделитель → `CompareSlider` (Dice) |
| Filters (facets) | сделано (U9) | `DataTableFilterBar` |
| `Masonry` | не нужно | CSS columns |
| `SpeedDial` | не нужно | `DropdownMenu` |
| `Swap`, `Stack` | не нужно | утилитарные обёртки |
| `SelectionToolbar` | не нужно | режим `ActionBar` |

### Данные и дашборд

| Предлагалось | Вердикт | Чем закрыто / почему |
| --- | --- | --- |
| Data grid: virtual/server-side/resize/reorder/DnD/edit | сделано | виртуализация была; resize/reorder/DnD/inline-edit/FilterBar — U9 |
| Event calendar (week/day/agenda, DnD) | **в плане** | `EventCalendar` (ReUI) |
| Kanban | **в плане** | `Kanban` (ReUI) |
| **Gantt (интерактивный)** | **восстановлено (P2)** | `GraphGantt` — статичная фигура; drag/resize/zoom/rollup нет → `Gantt` (ReUI) |
| **Contribution graph** | **восстановлено** | `GraphActivity` — текстовая фигура → `ContributionGraph` (Kibo) |
| **Relative time** | **восстановлено** | `GraphTimer` — текстовая фигура, не компонент с авто-обновлением и tooltip → `RelativeTime` (Kibo) |
| `Stat` | не нужно | `Card` + `Badge` (status — U5) |
| Gauge / circular progress | сделано (U6) | `Progress.Shape` |
| Sankey / slope / sparkline | не нужно | `GraphSlope` / `GraphSpark` / `GraphFlow` |
| File type icon | не нужно | иконки в `Icons` |
| `WebPreview` | не нужно | `Card` + iframe |

### Медиа, аудио, ИИ

| Предлагалось | Вердикт | Чем закрыто / почему |
| --- | --- | --- |
| Media player / video player | **в плане** | `MediaPlayer` (Dice, аудио+видео) |
| Live-waveform (запись) | **в плане** | `LiveWaveform` (ElevenLabs) |
| Voice button + mic selector + speech input | **в плане** | слиты в `VoiceInput` |
| **Voice picker (с превью голоса)** | **восстановлено** | `Combobox` не даёт метаданные, превью и группы голосов → `VoicePicker` |
| **Transcript viewer (таймкоды, seek)** | **восстановлено (P2)** | `Item`/`Timeline` не дают синхронизацию с аудио → `TranscriptViewer` |
| AudioPlayer / Waveform | не нужно | покрыты `MediaPlayer` (дорожка — часть плеера) |
| Orb | не нужно | декоративный |
| ConversationBar | не нужно | композиция `MediaPlayer` + `VoiceInput` + `Message` |
| **PromptInput (композер с вложениями)** | **восстановлено** | демо-пример недоступен потребителям библиотеки → `PromptInput` (prompt-kit) |
| **Markdown (рендер + стриминг)** | **восстановлено** | `Typography`/`Typeset` — только CSS → `Markdown` на Markdig |
| **ResponseStream (появление текста)** | **восстановлено** | ни `Trace`, ни `Message` этого не дают → `ResponseStream` |
| Reasoning / CoT / Tool / Task / Plan / Queue / Checkpoint / Subagent / StackTrace / TestResults / Context / Confirmation / Sources / InlineCitation / Suggestion / ModelSelector / FileTree / Conversation | не нужно | `Trace` (+ `AlertDialog`, `Item`, `HoverCard`, `ButtonGroup`, `Combobox`, `Tree`, `MessageScroller`) |
| Artifact, Canvas | **опционально (P3)** | `Sheet`/`Card`/`RichTextEditor` почти покрывают; брать по запросу |

### Документы и маркетинг

| Предлагалось | Вердикт | Чем закрыто / почему |
| --- | --- | --- |
| PDF: счёт, отчёт, печать | **в плане** | `PdfDocument` + примитивы (pdfcn) |
| Docs: callout / steps / terminal / timeline | покрыто | Callout — `Alert` (+ icon), Steps — вариант `Stepper`, Terminal — `CodeBlock.Terminal` (U10), Timeline — `Timeline` |
| Marquee / dock / number ticker / confetti / текстовые анимации / фоны | **в плане** | Magic UI |
| BentoGrid / AnimatedList / TweetCard | не нужно | композиции `Card` / `Item` |
| Ticker/dock/… (Kibo) | не нужно | дубли Magic UI |

---

## 2. Состав плана

### P0 — нужно любому продукту (12)

| # | Компонент | Источник | Прототип | JS | Сложн. |
| --- | --- | --- | --- | --- | --- |
| 1 | `NumberField` (Min/Max/Step/Decimals/Format/Clamp/Steppers) | ReUI `number-field/src/` | — | `dp-number-field` | S/M |
| 2 | `PhoneInput` (страна, формат, валидация) | ReUI `phone-input/src/` | — | — | M |
| 3 | `TimePicker` (час/мин/сек, AM-PM, шаг, ввод) | ReUI `time-picker/src/` | — | — | S |
| 4 | `FileUpload` (`Dropzone`, `Queue`, `Item`, `Progress`) | ReUI `file-upload/src/` | `Preview01FileUpload` | `dp-file-upload` | M |
| 5 | `Stepper` (+ `Steps`) | ReUI `stepper/src/` | — | — | S |
| 6 | `ColorPicker` (OKLCH, eyedropper) | ReUI `color-picker/src/` | — | `dp-color-picker` | M |
| 7 | `Rating` | ReUI `rating/src/` | — | — | S |
| 8 | `QrCode` | Dice `ui/qr-code.tsx` | `Preview02QrConnect` | `dp-qr` | M |
| 9 | `Tree` | ReUI `tree/src/` | `Block11Tree` | `dp-tree` | M |
| 10 | `Sortable` | ReUI `sortable/src/` | — | `dp-sortable` | M |
| 11 | `ScrollSpy` | Dice `ui/scroll-spy.tsx` | — | `dp-scroll-spy` | S |
| 12 | `ActionBar` (+ selection mode) | Dice `ui/action-bar.tsx` | — | `dp-text-selection` | M |

### P1 — продукт «взрослеет» (16)

> Инфраструктура (не компонент): **`DialogService`** — `ShowAsync<TDialog, TResult>()` + `DialogHost` +
> `DialogInstance<T>` + `ConfirmAsync()`, поверх `ResponsiveDialog`; результат закрытия
> (Save/Cancel/Escape/оверлей), подтверждения с `Destructive`-кнопкой. **Сделано**: 14 bUnit + 3 e2e.

| # | Компонент | Источник | Прототип | JS | Сложн. |
| --- | --- | --- | --- | --- | --- |
| 13 | `Cropper` | Dice `ui/cropper.tsx` | — | `dp-cropper` | M |
| 14 | `SignaturePad` | ReUI `signature-pad/src/` | — | `dp-signature` | M |
| 15 | `RichTextEditor` | Kibo `packages/editor/index.tsx` | — | `dp-editor` | L |
| 16 | `Tour` | Dice `ui/tour.tsx` | — | `dp-tour` | M |
| 17 | `EmojiPicker` | ReUI `emoji-picker/src/` | — | `dp-emoji` | M |
| 18 | `Timeline` | ReUI `timeline/src/` | — | — | S |
| 19 | `EventCalendar` | ReUI `event-calendar/src/` | — | `dp-event-calendar` | L |
| 20 | `Kanban` | ReUI `kanban/src/` | — | `dp-kanban` | M |
| 21 | `MediaPlayer` | Dice `ui/media-player.tsx` | — | `dp-media` | M |
| 22 | `LiveWaveform` | ElevenLabs `ui/live-waveform.tsx` | `Preview01LiveWaveform` | `dp-live-waveform` | M |
| 23 | `VoiceInput` (кнопка + микрофон + распознавание) | ElevenLabs `ui/voice-button.tsx`, `mic-selector.tsx`, `speech-input.tsx` | — | `dp-voice` | M |
| 24 | `VoicePicker` | ElevenLabs `ui/voice-picker.tsx` | — | — | S |
| 25 | `RelativeTime` | Kibo `packages/relative-time/index.tsx` | — | — | S |
| 26 | `PromptInput` | prompt-kit `components/prompt-kit/prompt-input.tsx` | `Docs/AiElements/PromptInputElement` | `dp-prompt-input` | L |
| 27 | `Markdown` (+ стриминг) | prompt-kit `markdown.tsx` | — | — (Markdig) | M |
| 28 | `PdfDocument` + примитивы | pdfcn `forme/components/<name>/` | `Preview01Invoice` | — | L |

### P2 — дашборды, контент, документы (15)

| # | Компонент | Источник | Сложн. |
| --- | --- | --- | --- |
| 29 | `Gantt` | ReUI `gantt/src/` | L |
| 30 | `Cascader` | ReUI `cascader/src/` | M |
| 31 | `QueryBuilder` | Dice `ui/query-builder.tsx` | M |
| 32 | `Mention` | Dice `packages/mention/src/` | M |
| 33 | `CompareSlider` | Dice `ui/compare-slider.tsx` | S |
| 34 | `ContributionGraph` | Kibo `packages/contribution-graph/index.tsx` | S |
| 35 | `TranscriptViewer` | ElevenLabs `ui/transcript-viewer.tsx` | S |
| 36 | `CreditCardInput` | Kibo `packages/credit-card/index.tsx` | S |
| 37 | `ResponseStream` | prompt-kit `response-stream.tsx` | S |
| 38 | `Marquee` | Magic UI `marquee.tsx` | S |
| 39 | `NumberTicker` | Magic UI `number-ticker.tsx` | S |
| 40 | `Dock` | Magic UI `dock.tsx` | M |
| 41 | `Confetti` | Magic UI `confetti.tsx` | S |
| 42 | `TextAnimate` (typing/rotate/morph) | Magic UI `text-animate.tsx`, `typing-animation.tsx`, `word-rotate.tsx` | M |
| 43 | `BackgroundPattern` (grid/dots/retro/meteors) | Magic UI `grid-pattern.tsx` и др. | S |

### P3 — опционально (2)

`Artifact`, `Canvas` (AI Elements) — только если понадобится панель артефактов/редактируемая
поверхность; почти покрываются `Sheet`/`Card`/`RichTextEditor`.

---

## 3. Почему восстановлено (кратко)

- **NumberField** — нативный `type=number`: `min/max/step` влияют на валидность и спиннеры, но не
  форматируют (`1 234,56`), не клампят на blur/Enter, не дают `Decimals`, внешних stepper'ов и
  культуры. Нужен адаптер поверх `InputGroup`.
- **PhoneInput** — маска форматирует символы, но не знает страну, её длину, префикс и правила.
- **TimePicker** — `type=time` не даёт колонок, шага, 12/24-часового выбора и текстового ввода.
- **EmojiPicker** — это данные + поиск + shortcode + тон кожи; композицией не закрывается.
- **Timeline / ContributionGraph / RelativeTime / Gantt** — `Graph*` это **текстовые фигуры для
  доков**, а не интерактивные компоненты (нет DnD, скролла, tooltip, авто-обновления).
- **QueryBuilder** — `FilterBar` фильтрует по колонкам, но не строит вложенные `AND/OR` правила.
- **Mention / CompareSlider / Cascader** — разное поведение, не режимы существующих.
- **TranscriptViewer / VoicePicker / CreditCardInput** — доменные данные и API, а не вёрстка.
- **PromptInput / Markdown / ResponseStream** — демо-примеры не поставляются в NuGet; без них
  потребитель библиотеки не может собрать чат.

## 4. Оценка

| Волна | Позиций | Оценка |
| --- | --- | --- |
| P0 | 12 | 4–5 недель |
| P1 | 16 | 8–10 недель |
| P2 | 15 | 6–8 недель |
| P3 | 2 | по запросу |
| **Итого** | **43 + 2** | **~18–23 недели** |

Каждый компонент: `.razor` + `.razor.cs`, варианты, JS-модуль (если нужен), docs-пример,
bUnit-класс (минимум 8–12 тестов), e2e-сценарий, `dotnet build` (net10+net11), полный `dotnet test`,
`npm run build` + `build:demo` + `node scripts/build-js.mjs`.
