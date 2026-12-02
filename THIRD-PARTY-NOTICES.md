# Third-party notices

## shadcn/ui

The component class strings, the markup structure (`data-slot`/`data-state` attributes), the
`nova` style preset (`styles/style-nova.css`, semantic `cn-*` classes) and the design-token values
are ported from [shadcn/ui](https://ui.shadcn.com), specifically the `nova` style of the v4 registry
(`apps/v4/registry/bases/radix/ui/*.tsx` and `apps/v4/registry/styles/style-nova.css`).

shadcn/ui is distributed under the MIT license:

```
Copyright (c) 2023 shadcn

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## lucide

The inline SVG glyphs shipped in `Components/Icons` are the lucide icons shadcn/ui renders,
available under the ISC license (<https://lucide.dev/license>).

## mdxcn

The text-graph family in `Components/Graph` (`Graph`, `GraphSpark`, `GraphHeatmap`, `GraphWaterfall`,
`GraphFunnel`, `GraphWaffle`, `GraphSlope`, `GraphUptime`, `GraphDiff`, `GraphInvoice`, `GraphBars`,
`GraphStack`, `GraphCompare`, `GraphMatrix`, `GraphPlot`, `GraphRank`, `GraphScore`, `GraphKpi`,
`GraphStat`, `GraphMeter`, `GraphBullet`, `GraphCells`, `GraphCheck`, `GraphActivity`, `GraphCalendar`,
`GraphTimeline`, `GraphGantt`, `GraphTree`, `GraphFlow`, `GraphTable`, `GraphSheet`, `GraphSpec`,
`GraphBoard`, `GraphCountdown`, `GraphTimer`) is ported from
[mdxcn](https://github.com/shadcn-labs/mdxcn): the glyph ramps, the dashed frame utilities, the
`--graph-*` palette and the markup of each figure. The React/MDX data grammar is not ported; the
components take typed parameters instead.

mdxcn is distributed under the MIT license:

```
MIT License

Copyright (c) 2026 Keshav Bagaade

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## twblocks

The marketing blocks in `src/DB.Blazor.ShadcnUI.Blocks/Marketing` (`Hero01`–`Hero05`, `Cta01`/`Cta02`,
`Feature01`–`Feature09`, `Stats01`/`Stats02`, `Case01`/`Case02`, `Pricing01`/`Pricing02`,
`Faq01`/`Faq02`, `Testimonials01`, `Header01`, `Footer01`, `Contact01`, `Blog01`/`Blog02`) are ported
from [twblocks](https://github.com/tommyjepsen/twblocks): the section layouts, copy and Tailwind class
lists. The React/framer-motion behaviour is replaced by Blazor state and the library's own
`Carousel`, `Accordion`, `Popover`, `Calendar` and `CompareSlider`.

twblocks is distributed under the MIT license:

```
MIT License

Copyright (c) 2024 Tommy Jepsen

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## blocks.so

The application blocks in `src/DB.Blazor.ShadcnUI.Blocks/Application` (`Metrics01`–`Metrics15`,
`FormLayout01`–`FormLayout05`, `Onboarding01`–`Onboarding07`) are ported from
[blocks.so](https://github.com/ephraimduncan/blocks): the card grids, form layouts, onboarding
checklists and timelines. Recharts figures are rebuilt as the library's `Chart`, `Progress` or a
CSS ring, and the React state hooks become Blazor parameters and fields.

blocks.so is distributed under the MIT license:

```
MIT License

Copyright (c) 2025 Ephraim Duncan

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## tw-animate-css

`styles/tw-animate.css` is vendored from [tw-animate-css](https://github.com/Wombosvideo/tw-animate-css)
1.4.0 (MIT). It is the animation layer the shadcn/ui class lists are written against
(`animate-in`/`animate-out`, `fade-*`, `zoom-*`, `slide-*`, the accordion and caret keyframes).

tw-animate-css is distributed under the MIT license:

```
MIT License

Copyright (c) 2024 Wombosvideo

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Radzen.Blazor

`Components/Barcode/BarcodeEncoder.cs` is a port of Radzen.Blazor 13.4.1's
`RadzenBarcodeEncoder` (MIT): the Code 128/39, EAN-8/13, UPC-A, ITF, POSTNET, RM4SCC, Codabar,
Pharmacode, ISBN, ISSN, MSI and Telepen tables and encoders. `Components/Barcode/Barcode.razor`
follows the public shape of `RadzenBarcode` (value, symbology, colours, quiet zone, bar height,
value/checksum text) but renders the shadcn/ui `data-slot`/class contract instead of Radzen's
`rz-*` markup. It is used as a behavioural reference; the markup and CSS are not copied.

Radzen.Blazor is distributed under the MIT license:

```
The MIT License (MIT)

Copyright (c) 2018-2026 Radzen Ltd

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
```

## Markdig

The `Markdown` component (#27) renders Markdown through
[Markdig](https://github.com/xoofx/markdig) 1.6.0 (BSD-2-Clause). Markdig is consumed as a NuGet
package; no source is vendored.

```
Copyright (c) 2016-2026, Alexandre Mutel
All rights reserved.

Redistribution and use in source and binary forms, with or without modification
, are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this
   list of conditions and the following disclaimer.

2. Redistributions in binary form must reproduce the above copyright notice,
   this list of conditions and the following disclaimer in the documentation
   and/or other materials provided with the distribution.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND
ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED
WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

## Icon sets

`Utilities/ShadcnIconData.g.cs` embeds the SVG paths of the five icon libraries shadcn/ui can
generate components for. They are redistributed under their own licenses:

* **Lucide** - ISC, Copyright (c) for portions of Lucide are held by Cole Bemis 2013-2022 as part
  of Feather (MIT), all other copyright (c) Lucide Contributors 2022.
  <https://lucide.dev/license>
* **Tabler Icons** - MIT, Copyright (c) 2020-2024 Paweł Kuna. <https://tabler.io/icons>
* **Hugeicons** (`@hugeicons/core-free-icons`) - MIT, Copyright (c) Hugeicons.
  <https://hugeicons.com>
* **Phosphor Icons** - MIT, Copyright (c) 2020 Phosphor Icons.
  <https://phosphoricons.com>
* **Remix Icon** - Apache License 2.0, Copyright Remix Icon.
  <https://remixicon.com> - the full license text ships with the `remixicon` package and at
  <https://www.apache.org/licenses/LICENSE-2.0>.

The MIT permission text above applies to the MIT-licensed sets; the Apache-2.0 terms apply to
Remix Icon.
