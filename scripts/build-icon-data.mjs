/*
 * Generates src/DB.Blazor.ShadcnUI/Utilities/ShadcnIconData.g.cs from the five icon sets
 * shadcn/ui's create page offers. Run `node scripts/build-icon-data.mjs` after downloading the
 * sources (scripts/download-icons.ps1) so the library can switch icon sets at runtime.
 */
import fs from 'node:fs';
import path from 'node:path';

const iconsRoot = process.env.ICONS_DIR ?? path.join(process.env.TEMP ?? '/tmp', 'icons');
const outFile = path.resolve('src/DB.Blazor.ShadcnUI/Utilities/ShadcnIconData.g.cs');

const libraries = [
  { id: 'lucide', name: 'Lucide', dir: 'lucide', ext: 'svg', fill: 'none', stroke: 'currentColor', width: '2', cap: 'round', join: 'round', size: '24', classTemplate: 'lucide lucide-{name}' },
  { id: 'tabler', name: 'Tabler', dir: 'tabler', ext: 'svg', fill: 'none', stroke: 'currentColor', width: '2', cap: 'round', join: 'round', stripBackground: true, size: '24', classTemplate: 'tabler-icon tabler-icon-{name}' },
  { id: 'hugeicons', name: 'Hugeicons', dir: 'hugeicons', ext: 'js', fill: 'none', stroke: 'currentColor', width: '2', cap: null, join: null, size: '24', classTemplate: null },
  { id: 'phosphor', name: 'Phosphor', dir: 'phosphor', ext: 'svg', fill: 'currentColor', stroke: null, width: null, cap: null, join: null, size: '1em', classTemplate: null },
  { id: 'remixicon', name: 'Remixicon', dir: 'remixicon', ext: 'svg', fill: 'currentColor', stroke: null, width: null, cap: null, join: null, size: '24', classTemplate: 'remixicon' },
];

const glyphs = [
  'ChevronDown', 'ChevronUp', 'ChevronRight', 'ChevronLeft', 'MoreHorizontal',
  'Check', 'X', 'Search', 'Minus', 'Plus', 'Circle', 'ArrowDown', 'ArrowUpDown',
  'PanelLeft', 'CircleCheck', 'Info', 'TriangleAlert', 'OctagonX', 'Loader', 'Copy',
];

const files = {
  ChevronDown: 'chevron-down', ChevronUp: 'chevron-up', ChevronRight: 'chevron-right',
  ChevronLeft: 'chevron-left', MoreHorizontal: 'more-horizontal', Check: 'check', X: 'x',
  Search: 'search', Minus: 'minus', Plus: 'plus', Circle: 'circle', ArrowDown: 'arrow-down',
  ArrowUpDown: 'arrow-up-down', PanelLeft: 'panel-left', CircleCheck: 'circle-check',
  Info: 'info', TriangleAlert: 'triangle-alert', OctagonX: 'octagon-x', Loader: 'loader',
  Copy: 'copy',
};

// The name each package itself gives a slot, for the class list its renderer emits
// (`lucide lucide-ellipsis`, `tabler-icon tabler-icon-dots`). The same map drives
// scripts/download-icons.ps1; slots follow the Lucide name, the other sets alias some of them.
const upstreamNames = {
  lucide: { MoreHorizontal: 'ellipsis', Loader: 'loader-circle' },
  tabler: {
    MoreHorizontal: 'dots',
    ArrowUpDown: 'arrows-up-down',
    PanelLeft: 'layout-sidebar',
    Info: 'info-circle',
    TriangleAlert: 'alert-triangle',
    OctagonX: 'alert-octagon',
  },
  phosphor: {
    ChevronDown: 'caret-down',
    ChevronUp: 'caret-up',
    ChevronRight: 'caret-right',
    ChevronLeft: 'caret-left',
    MoreHorizontal: 'dots-three',
    Search: 'magnifying-glass',
    ArrowUpDown: 'arrows-down-up',
    PanelLeft: 'sidebar',
    CircleCheck: 'check-circle',
    TriangleAlert: 'warning',
    OctagonX: 'x-circle',
    Loader: 'spinner',
  },
  hugeicons: {
    ChevronDown: 'ArrowDown01Icon',
    ChevronUp: 'ArrowUp01Icon',
    ChevronRight: 'ArrowRight01Icon',
    ChevronLeft: 'ArrowLeft01Icon',
    MoreHorizontal: 'MoreHorizontalCircle01Icon',
    Check: 'Tick02Icon',
    X: 'Cancel01Icon',
    Search: 'Search01Icon',
    Minus: 'MinusSignIcon',
    Plus: 'Add01Icon',
    Circle: 'CircleIcon',
    ArrowDown: 'ArrowDown02Icon',
    ArrowUpDown: 'ArrowUpDownIcon',
    PanelLeft: 'SidebarLeftIcon',
    CircleCheck: 'CheckmarkCircle02Icon',
    Info: 'InformationCircleIcon',
    TriangleAlert: 'Alert02Icon',
    OctagonX: 'MultiplicationSignCircleIcon',
    Loader: 'Loading03Icon',
    Copy: 'Copy01Icon',
  },
  remixicon: {
    ChevronDown: 'arrow-down-s-line',
    ChevronUp: 'arrow-up-s-line',
    ChevronRight: 'arrow-right-s-line',
    ChevronLeft: 'arrow-left-s-line',
    MoreHorizontal: 'more-line',
    Check: 'check-line',
    X: 'close-line',
    Search: 'search-line',
    Minus: 'subtract-line',
    Plus: 'add-line',
    Circle: 'checkbox-blank-circle-line',
    ArrowDown: 'arrow-down-line',
    ArrowUpDown: 'arrow-up-down-line',
    PanelLeft: 'side-bar-line',
    CircleCheck: 'checkbox-circle-line',
    Info: 'information-line',
    TriangleAlert: 'error-warning-line',
    OctagonX: 'close-circle-line',
    Loader: 'loader-line',
    Copy: 'file-copy-line',
  },
};

function parseSvgAttributes(text) {
  const attrs = {};
  for (const match of text.matchAll(/([\w:-]+)="([^"]*)"/g)) {
    attrs[match[1]] = match[2];
  }
  return attrs;
}

function readSvg(file, stripBackground = false) {
  const text = fs.readFileSync(file, 'utf8');
  const root = text.match(/<svg\b([^>]*)>([\s\S]*)<\/svg>/i);
  if (!root) {
    throw new Error(`No <svg> in ${file}`);
  }

  const attrs = parseSvgAttributes(root[1]);
  let body = root[2]
    .replace(/<!--[\s\S]*?-->/g, '')
    .replace(/\r?\n\s*/g, '')
    .trim();

  if (stripBackground) {
    // @tabler/icons-react does not render the invisible `M0 0h24v24H0z` background path.
    body = body.replace(/<path\b[^>]*\bd="M0 0h24v24H0z"[^>]*\/>/g, '');
  }

  return {
    viewBox: attrs.viewBox ?? '0 0 24 24',
    body,
  };
}

function readHugeicons(file) {
  const text = fs.readFileSync(file, 'utf8');
  const entries = text.matchAll(/\["([a-z]+)",\s*\{([^}]*)\}\]/g);
  const rename = { strokeLinecap: 'stroke-linecap', strokeLinejoin: 'stroke-linejoin', strokeWidth: 'stroke-width' };
  let body = '';

  for (const entry of entries) {
    const tag = entry[1];
    const attrs = parseSvgAttributes(entry[2].replace(/(\w+):\s*/g, '$1=').replace(/'/g, '"'));
    // HugeiconsIcon spreads `{strokeWidth, stroke}` over every child after its own attributes,
    // so an explicit strokeWidth={2} wins over the 1.5 baked into the icon data.
    attrs.stroke = 'currentColor';
    attrs.strokeWidth = '2';
    let element = `<${tag}`;
    for (const [key, value] of Object.entries(attrs)) {
      if (key === 'key') {
        continue;
      }

      element += ` ${rename[key] ?? key}="${value}"`;
    }

    body += `${element}/>`;
  }

  if (!body) {
    throw new Error(`No hugeicons elements in ${file}`);
  }

  return { viewBox: '0 0 24 24', body };
}

function escape(value) {
  return value.replace(/\\/g, '\\\\').replace(/"/g, '\\"');
}

const data = new Map();
for (const library of libraries) {
  const glyphsForLibrary = new Map();
  for (const glyph of glyphs) {
    const base = files[glyph];
    const file = path.join(iconsRoot, library.dir, `${base}.${library.ext}`);
    if (!fs.existsSync(file)) {
      throw new Error(`Missing ${file}`);
    }

    const parsed = library.ext === 'js' ? readHugeicons(file) : readSvg(file, library.stripBackground);
    glyphsForLibrary.set(glyph, {
      viewBox: parsed.viewBox,
      fill: library.fill,
      stroke: library.stroke,
      width: library.width,
      cap: library.cap,
      join: library.join,
      body: parsed.body,
    });
  }

  data.set(library.id, glyphsForLibrary);
}

const lines = [];
lines.push('// <auto-generated>');
lines.push('// Generated by scripts/build-icon-data.mjs from the icon sets shadcn/ui ships:');
for (const library of libraries) {
  lines.push(`//   ${library.name}: ${library.dir}`);
}
lines.push('// Do not edit by hand; rerun the generator instead.');
lines.push('// </auto-generated>');
lines.push('');
lines.push('namespace DB.Blazor.ShadcnUI;');
lines.push('');
lines.push('/// <summary>The icon libraries shadcn/ui can generate a component for.</summary>');
lines.push('public enum ShadcnIconLibrary');
lines.push('{');
for (const library of libraries) {
  lines.push(`    /// <summary><c>${library.id}</c></summary>`);
  lines.push(`    ${library.name},`);
}
lines.push('}');
lines.push('');
lines.push('/// <summary>The glyph slots the port\'s components render.</summary>');
lines.push('public enum ShadcnGlyph');
lines.push('{');
for (const glyph of glyphs) {
  lines.push(`    /// <summary><c>${files[glyph]}</c></summary>`);
  lines.push(`    ${glyph},`);
}
lines.push('}');
lines.push('');
lines.push('/// <summary>One glyph: the SVG viewport/attributes plus its inner markup.</summary>');
lines.push('/// <param name="ViewBox">The <c>viewBox</c> of the source SVG.</param>');
lines.push('/// <param name="Fill">The source <c>fill</c>, or <c>null</c>.</param>');
lines.push('/// <param name="Stroke">The source <c>stroke</c>, or <c>null</c>.</param>');
lines.push('/// <param name="StrokeWidth">The source <c>stroke-width</c>, or <c>null</c>.</param>');
lines.push('/// <param name="StrokeLineCap">The source <c>stroke-linecap</c>, or <c>null</c>.</param>');
lines.push('/// <param name="StrokeLineJoin">The source <c>stroke-linejoin</c>, or <c>null</c>.</param>');
lines.push('/// <param name="Markup">The inner SVG markup.</param>');
lines.push('public sealed record ShadcnGlyphData(');
lines.push('    string ViewBox,');
lines.push('    string? Fill,');
lines.push('    string? Stroke,');
lines.push('    string? StrokeWidth,');
lines.push('    string? StrokeLineCap,');
lines.push('    string? StrokeLineJoin,');
lines.push('    string Markup);');
lines.push('');
lines.push('/// <summary>The five icon sets, glyph by glyph, copied from their source SVGs.</summary>');
lines.push('public static class ShadcnIconData');
lines.push('{');
lines.push('    /// <summary>The kebab-case name each upstream set uses for a glyph slot.</summary>');
lines.push('    private static readonly Dictionary<ShadcnGlyph, string> Names = new()');
lines.push('    {');
for (const glyph of glyphs) {
  lines.push(`        [ShadcnGlyph.${glyph}] = "${files[glyph]}",`);
}
lines.push('    };');
lines.push('');
lines.push('    /// <summary>The kebab-case name of <paramref name="glyph"/> in the upstream sets.</summary>');
lines.push('    public static string Name(ShadcnGlyph glyph) => Names[glyph];');
lines.push('');
lines.push('    /// <summary>The name <paramref name="library"/>\'s own package gives a glyph slot, for class lists such as <c>tabler-icon-dots</c>.</summary>');
lines.push('    /// <param name="library">The built-in library.</param>');
lines.push('    /// <param name="glyph">The glyph slot.</param>');
lines.push('    public static string UpstreamName(ShadcnIconLibrary library, ShadcnGlyph glyph) => library switch');
lines.push('    {');
for (const library of libraries) {
  const aliases = Object.entries(upstreamNames[library.id] ?? {});
  if (aliases.length === 0) {
    continue;
  }

  lines.push(`        ShadcnIconLibrary.${library.name} => glyph switch`);
  lines.push('        {');
  for (const [glyph, name] of aliases) {
    lines.push(`            ShadcnGlyph.${glyph} => "${name}",`);
  }
  lines.push('            _ => Name(glyph),');
  lines.push('        },');
}
lines.push('        _ => Name(glyph),');
lines.push('    };');
lines.push('');
lines.push('    /// <summary>The default <c>width</c>/<c>height</c> the upstream renderer gives a glyph of this set.</summary>');
lines.push('    public static string DefaultSize(ShadcnIconLibrary library) => library switch');
lines.push('    {');
for (const library of libraries) {
  lines.push(`        ShadcnIconLibrary.${library.name} => "${library.size}",`);
}
lines.push('        _ => "24",');
lines.push('    };');
lines.push('');
lines.push('    /// <summary>The class list the upstream renderer always puts on the <c>&lt;svg&gt;</c>, or <c>null</c>.</summary>');
lines.push('    public static string? ClassName(ShadcnIconLibrary library, ShadcnGlyph glyph) => library switch');
lines.push('    {');
for (const library of libraries) {
  if (!library.classTemplate) {
    continue;
  }

  const interpolated = library.classTemplate.includes('{name}');
  const value = library.classTemplate.replace('{name}', '{UpstreamName(library, glyph)}');
  lines.push(`        ShadcnIconLibrary.${library.name} => ${interpolated ? `$"${value}"` : `"${value}"`},`);
}
lines.push('        _ => null,');
lines.push('    };');
lines.push('');
lines.push('    private static readonly Dictionary<ShadcnIconLibrary, Dictionary<ShadcnGlyph, ShadcnGlyphData>> Map = new()');
lines.push('    {');
for (const library of libraries) {
  lines.push(`        [ShadcnIconLibrary.${library.name}] = new()`);
  lines.push('        {');
  for (const glyph of glyphs) {
    const item = data.get(library.id).get(glyph);
    const nullable = (value) => (value === null ? 'null' : `"${escape(value)}"`);
    lines.push(
      `            [ShadcnGlyph.${glyph}] = new("${escape(item.viewBox)}", ${nullable(item.fill)}, ${nullable(item.stroke)}, ${nullable(item.width)}, ${nullable(item.cap)}, ${nullable(item.join)}, "${escape(item.body)}"),`,
    );
  }
  lines.push('        },');
}
lines.push('    };');
lines.push('');
lines.push('    /// <summary>The glyph for <paramref name="library"/>, falling back to Lucide when a set has no entry.</summary>');
lines.push('    public static ShadcnGlyphData Get(ShadcnIconLibrary library, ShadcnGlyph glyph)');
lines.push('    {');
lines.push('        if (Map.TryGetValue(library, out var glyphs) && glyphs.TryGetValue(glyph, out var data))');
lines.push('        {');
lines.push('            return data;');
lines.push('        }');
lines.push('');
lines.push('        return Map[ShadcnIconLibrary.Lucide][glyph];');
lines.push('    }');
lines.push('}');
lines.push('');

fs.writeFileSync(outFile, lines.join('\n'), 'utf8');
console.log(`Wrote ${outFile} (${libraries.length} libraries x ${glyphs.length} glyphs)`);
