# Performance

What the library does for rendering speed, what is opt-in, and which ASP.NET Core recommendations
were deliberately not applied. The numbers come from a micro-benchmark of the hot path
(`Cn.Merge` + the variant tables) and from the ASP.NET Core rendering performance guidance.

## Component rendering

| Rule (ASP.NET Core guidance) | Where |
| --- | --- |
| Class merge (`cn()` = clsx + tailwind-merge) is memoized per `(base, Class)` pair | `Utilities/Cn.cs` |
| Tailwind prefix probes are allocation free (span comparison) | `Utilities/TwMerge.cs` |
| Variant class lists are precomputed tables, not built with `StringBuilder` per render | `Variants/*` + `Utilities/VariantTable.cs` |
| Chart / pie / radar / radial SVG geometry is memoized until the parameters change | `Components/Chart/*.razor.cs` |
| Code block lines are split once, line classes come from a table | `Components/CodeBlock/*` |
| `DataTable` memoizes the facet counts/options, the visible column list and the per-column class lists; one `Invalidate()` resets them | `Components/DataTable/DataTable.Filters.cs` |
| One cached `Action` per repeated element instead of a lambda per item per render | `Utilities/IndexedHandlers.cs` |
| Icons read the resolved glyph once per render instead of once per attribute | `Components/Icons/*.razor` |
| `CascadingValue` always `IsFixed="true"` (a `[CascadingParameter]` on a non-fixed value pays for a change subscription) | all providers |
| `@key` on the repeated elements whose identity matters | tables, menus, charts |

Measured before/after (net10.0, Release, per component render):

| Operation | Before | After |
| --- | --- | --- |
| `Cn.Merge(buttonClassList, null)` | 9 250 ns / 40 896 B | 191 ns / 0 B |
| `Cn.Merge(tableCellClassList, null)` | 2 289 ns / 11 624 B | 69 ns / 0 B |
| `ButtonVariants.Get(Outline, Sm)` | ~81 ns / 2 024 B | 7 ns / 0 B |
| 4 000 table cells, one render | 7.9 ms / 44 MB | 0.32 ms / 0 MB |

## JavaScript interop

* Modules are imported **once per `IJSRuntime`** (per circuit on Server), not once per component
  instance: `ShadcnJs.ImportAsync` caches the `IJSObjectReference` in a
  `ConditionalWeakTable<IJSRuntime, …>` and dedupes concurrent imports. Every module call site uses it,
  including `dp-carousel.js`, `dp-resizable.js` and `dp-message-scroller.js` (those three used to
  issue their own `import` per component instance). Components therefore never dispose the module -
  it belongs to the runtime.
* `ShadcnJs.InvokeVoidAsync` takes the synchronous `IJSInProcessObjectReference` path on WebAssembly
  (no async state machine, no `Task` allocation) and falls back to the asynchronous call on Server.
* Every component takes the state-change-only path for binding: the module is attached on the first
  render and re-attached only when its option snapshot changed (`Carousel._boundOptions`,
  `Slider._boundOptions`, `NavigationMenuViewport`'s `CurrentValue`), never on every render.
* JS -> .NET is coalesced to one call per animation frame and only when the reported state actually
  changed: carousel snap/edges (`report`), message-scroller state and visibility, slider drag values
  (`SetThumbValueFromJs` is rAF-throttled; the pointerup flushes the last one), chart resize (two
  decimals + equality check).
* The message-scroller scroll path memoizes the row list and the content bottom and runs once per
  frame; before, a scroll event (60-120 per second) re-measured every row twice.
* Every JS -> .NET notification goes through a guarded helper (`notifyDotNet` in `dp-shadcn.js`,
  `.catch(() => {})` elsewhere): a disposed `DotNetObjectReference` or a closed circuit must not turn
  a resize/keypress into an unhandled promise rejection.
* DOM teardown is symmetric where the module owns something outside the element: `unbindHoverTrigger`,
  `unbindInputOtp`, `unbindSlider`, `unbindSidebarProvider`, `unbindChartTooltip`,
  `unbindResizableGroup`, `unbindMessageScroller`, `unbindCarousel`. Element-keyed binding maps are
  `WeakMap`s (the resizable one was a `Map`, which pinned every disposed group).

Remaining JS interop options from the guidance, not adopted:

* **`[JSImport]`/`[JSExport]`** - the fastest WebAssembly interop, but it needs a per-hosting-model
  build split of every module call (`net11.0-browser` TFM); the library keeps one code path for
  Server and WebAssembly. With the rAF coalescing above the remaining call volume is small enough
  that the split would not pay for itself.
* **Batching** - overlay open/close is already a single call (`openModal` performs the focus trap,
  scroll lock and Escape wiring inside one invocation), and every module entry point takes one
  options object instead of a call per option.

## WebAssembly payload and runtime

The browser modules are authored in `js/` and shipped minified (`npm run build:js` -> esbuild,
`--format=esm --minify --keep-names`). Measured on the eight modules:

| | raw | gzip | brotli |
| --- | --- | --- | --- |
| `js/*.js` (source) | 188.0 KB | 50.5 KB | 43.3 KB |
| `wwwroot/dp-*.js` (shipped) | 80.8 KB | 26.8 KB | 24.1 KB |

The minifier rewrites identifiers, so the sources are the reviewable artifact and the shipped files
are generated: edit `js/`, run `npm run build:js`, commit both.

`dotnet build`/`dotnet test` work on any machine. The heavier publish switches need the
`wasm-tools` workload and are opt-in:

```bash
dotnet workload install wasm-tools
dotnet publish samples/DB.Blazor.ShadcnUI.Demo -c Release -p:BlazorWasmOptimized=true
```

`BlazorWasmOptimized=true` sets `RunAOTCompilation`, `WasmStripILAfterAOT`,
`InvariantGlobalization` and `InvariantTimezone` (client) plus the matching globalization switches
on the server project, so the prerender and the hydration format numbers identically. AOT is the
big win for the chart math, which is CPU-bound C#.

IL trimming is on by default for a Release WebAssembly publish. Lazy-loading assemblies
(`BlazorWebAssemblyLazyLoad`) is **not** configured: it cannot lazy-load the app's entry assembly,
so it needs the docs pages split into a separate project first.

## Diagnostics

The demo registers the component meters/tracers the ASP.NET Core guidance lists:

* `Microsoft.AspNetCore.Components` - navigation, `handle_event.duration`
* `Microsoft.AspNetCore.Components.Lifecycle` - `update_parameters.duration`,
  `render_diff.duration`, `render_diff.size`
* `Microsoft.AspNetCore.Components.Server.Circuits` - active/connected circuits, circuit duration

Point `OTEL_EXPORTER_OTLP_ENDPOINT` at an OTel collector or the Aspire dashboard to ship them;
without an endpoint the instruments still exist for a profiler. In the browser, the WebAssembly
diagnostic tooling (`dotnet-trace`/`dotnet-counters` over the event pipe) covers the client half; on
the server `dotnet-counters` and a memory dump cover circuits and GC.

## Not applied, and why

* **Hand-written `SetParametersAsync`** - the guidance itself now says the gain is below ~10 % on
  10 000+ instances on .NET 10 and smaller afterwards, and it is dwarfed by the SignalR diff
  transport on Interactive Server.
* **`ShouldRender` overrides** - a component library cannot know which internal state changes must
  render; gating it would freeze hover, selection and expansion. The same win is obtained by
  memoizing the work each render does.
* **`CaptureUnmatchedValues` removal** - it is the shadcn pass-through contract (`aria-*`,
  `data-*`, `id`, `@onclick` on any component). The library side of that cost (the class merge) is
  now zero.
* **`CacheView`** (.NET 11) - caches a rendered subtree during *static* SSR; the demo renders every
  page interactively (`InteractiveAuto`), so there is nothing to cache.
* **`syncAccordion` on a state signature** - the panel calls the module on every render of its
  content. It looks chatty, but the measurement is pinned by `h-(--radix-accordion-content-height)`
  (so a repeat call returns the same number), and a handleless guard would clip a consumer that
  overrides the class list and lets its content grow while open. The call is per render of a
  toggling panel, not per frame, so it stays.
* **Skipping the carousel root re-render** - `OnScrollState` re-renders the root so consumer markup
  that reads `SelectedIndex`/`CanScrollPrev`/`CanScrollNext` inside `ChildContent` stays current.
  The arrows already re-render through `StateChanged`; removing the root render would leave that
  public API stale.
* **Circuit pause/persistence** - deployment/scenario features, not component costs.
* **Streaming rendering / `prerender: false`** - the demo has no async data loads, and disabling
  prerender would make the first paint slower, not faster.
