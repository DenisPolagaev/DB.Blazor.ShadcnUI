/*
 * Generates the full glyph data of the five icon sets shadcn/ui offers, so an icon can be rendered
 * by its own name in any of them (<ShadcnIcon Name="activity" />), not just by the normalized slots
 * the port's components use.
 *
 *   powershell -ExecutionPolicy Bypass -File scripts/download-icons.ps1 -Full
 *   node scripts/build-icon-libraries.mjs
 *
 * Writes one deflate-compressed resource per set into its own package
 * (src/DB.Blazor.ShadcnUI.Icons.<Set>/Resources/<set>.dat) and the shared attribute/class table to
 * Utilities/ShadcnIconLibraryData.g.cs. Only the glyphs an app actually renders are parsed at
 * runtime: a resource is read lazily, on the first lookup of a name the normalized slot table does
 * not have.
 *
 * Record format, one glyph per line (unit separator between fields, no newlines inside a field):
 *   <lookup key> <canonical name> <viewBox> <inner SVG markup>
 * The lookup key is the canonical name with separators and case removed, so activity-line,
 * ActivityLine and activityline all resolve to the same glyph.
 */
import fs from 'node:fs';
import path from 'node:path';
import zlib from 'node:zlib';

const iconsRoot = path.join(process.env.ICONS_DIR ?? path.join(process.env.TEMP ?? '/tmp', 'icons'), 'full');
const generatedFile = path.resolve('src/DB.Blazor.ShadcnUI/Utilities/ShadcnIconLibraryData.g.cs');

// Same source packages and versions as scripts/download-icons.ps1 (the ones shadcn/ui v4 pins).
// Each glyph library ships as its own package, so an app pays only for the sets it renders by name.
const libraries = [
  {
    id: 'lucide',
    name: 'Lucide',
    package: 'DB.Blazor.ShadcnUI.Icons.Lucide',
    dir: 'lucide/package/icons',
    ext: 'svg',
    fill: 'none',
    stroke: 'currentColor',
    width: '2',
    cap: 'round',
    join: 'round',
    classTemplate: 'lucide lucide-{name}',
  },
  {
    id: 'tabler',
    name: 'Tabler',
    package: 'DB.Blazor.ShadcnUI.Icons.Tabler',
    dir: 'tabler/package/icons/outline',
    ext: 'svg',
    fill: 'none',
    stroke: 'currentColor',
    width: '2',
    cap: 'round',
    join: 'round',
    stripBackground: true,
    classTemplate: 'tabler-icon tabler-icon-{name}',
  },
  {
    id: 'hugeicons',
    name: 'Hugeicons',
    package: 'DB.Blazor.ShadcnUI.Icons.Hugeicons',
    dir: 'hugeicons/package/dist/esm',
    ext: 'js',
    suffix: 'Icon',
    fill: 'none',
    stroke: 'currentColor',
    width: '2',
    cap: null,
    join: null,
    classTemplate: null,
  },
  {
    id: 'phosphor',
    name: 'Phosphor',
    package: 'DB.Blazor.ShadcnUI.Icons.Phosphor',
    dir: 'phosphor/package/assets/regular',
    ext: 'svg',
    fill: 'currentColor',
    stroke: null,
    width: null,
    cap: null,
    join: null,
    classTemplate: null,
  },
  {
    id: 'remixicon',
    name: 'Remixicon',
    package: 'DB.Blazor.ShadcnUI.Icons.Remixicon',
    dir: 'remixicon/package/icons',
    ext: 'svg',
    recursive: true,
    fill: 'currentColor',
    stroke: null,
    width: null,
    cap: null,
    join: null,
    classTemplate: 'remixicon',
  },
];

const separator = '\u001F';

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

  return { viewBox: attrs.viewBox ?? '0 0 24 24', body };
}

function readHugeicons(file) {
  const text = fs.readFileSync(file, 'utf8');
  const entries = text.matchAll(/\["([a-z]+)",\s*\{([^}]*)\}\]/g);
  const rename = { strokeLinecap: 'stroke-linecap', strokeLinejoin: 'stroke-linejoin', strokeWidth: 'stroke-width' };
  let body = '';

  for (const entry of entries) {
    const tag = entry[1];
    const attrs = parseSvgAttributes(entry[2].replace(/(\w+):\s*/g, '$1=').replace(/'/g, '"'));
    // HugeiconsIcon spreads `{strokeWidth, stroke}` over every child after its own attributes, so
    // an explicit strokeWidth={2} wins over the 1.5 baked into the icon data.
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

  return { viewBox: '0 0 24 24', body };
}

function normalize(name) {
  return name.replace(/[^\p{L}\p{Nd}]/gu, '').toLowerCase();
}

function files(library) {
  const root = path.join(iconsRoot, library.dir);
  if (!fs.existsSync(root)) {
    throw new Error(`Missing ${root}. Run scripts/download-icons.ps1 -Full first.`);
  }

  const entries = library.recursive
    ? fs.readdirSync(root, { recursive: true, withFileTypes: true })
        .filter((entry) => entry.isFile())
        .map((entry) => path.join(entry.parentPath ?? entry.path, entry.name))
    : fs.readdirSync(root, { withFileTypes: true })
        .filter((entry) => entry.isFile())
        .map((entry) => path.join(root, entry.name));

  return entries
    .filter((file) => file.endsWith(`.${library.ext}`))
    .filter((file) => !library.suffix || path.basename(file).endsWith(`${library.suffix}.${library.ext}`))
    .sort();
}

function canonicalName(library, file) {
  let base = path.basename(file, `.${library.ext}`);
  if (library.suffix) {
    base = base.slice(0, -library.suffix.length);
  }

  return base;
}

fs.mkdirSync(path.resolve('src'), { recursive: true });

const summaries = [];
const collisions = [];
for (const library of libraries) {
  const lines = [];
  const seen = new Set();

  for (const file of files(library)) {
    const name = canonicalName(library, file);
    const key = normalize(name);
    if (seen.has(key)) {
      collisions.push(`${library.id}: ${name}`);
      continue;
    }

    const parsed = library.ext === 'js' ? readHugeicons(file) : readSvg(file, library.stripBackground);
    if (!parsed.body) {
      continue;
    }

    seen.add(key);
    lines.push([key, name, parsed.viewBox, parsed.body].join(separator));
  }

  lines.sort();
  const payload = zlib.deflateRawSync(Buffer.from(`${lines.join('\n')}\n`, 'utf8'), { level: 9 });
  const resourcesDir = path.join('src', library.package, 'Resources');
  fs.mkdirSync(resourcesDir, { recursive: true });
  const output = path.join(resourcesDir, `${library.id}.dat`);
  fs.writeFileSync(output, payload);
  summaries.push({ library, count: lines.length, bytes: payload.length, output });
}

const nullable = (value) => (value === null ? 'null' : `"${value}"`);
const className = (library) => {
  if (!library.classTemplate) {
    return null;
  }

  return library.classTemplate.includes('{name}')
    ? library.classTemplate.replace('{name}', '{name}')
    : library.classTemplate;
};

const lines = [];
lines.push('// <auto-generated>');
lines.push('// Generated by scripts/build-icon-libraries.mjs from the full icon packages:');
for (const library of libraries) {
  lines.push(`//   ${library.name}: ${library.dir}`);
}
lines.push('// Do not edit by hand; rerun the generator instead.');
lines.push('// </auto-generated>');
lines.push('');
lines.push('namespace DB.Blazor.ShadcnUI;');
lines.push('');
lines.push('/// <summary>The SVG shape the glyphs of each built-in set share.</summary>');
lines.push('internal static partial class ShadcnIconLibraryData');
lines.push('{');
lines.push('    /// <summary>Puts the attributes <paramref name="library"/> puts on every icon onto one glyph.</summary>');
lines.push('    /// <param name="library">The built-in library.</param>');
lines.push('    /// <param name="viewBox">The glyph viewport read from its source.</param>');
lines.push('    /// <param name="markup">The glyph inner markup read from its source.</param>');
lines.push('    internal static ShadcnGlyphData Attributes(ShadcnIconLibrary library, string viewBox, string markup) => library switch');
lines.push('    {');
for (const library of libraries) {
  lines.push(
    `        ShadcnIconLibrary.${library.name} => new(viewBox, ${nullable(library.fill)}, ${nullable(library.stroke)}, ${nullable(library.width)}, ${nullable(library.cap)}, ${nullable(library.join)}, markup),`,
  );
}
lines.push('        _ => new(viewBox, null, null, null, null, null, markup),');
lines.push('    };');
lines.push('');
lines.push('    /// <summary>The class list <paramref name="library"/> puts on an icon of <paramref name="name"/>, or <see langword="null"/>.</summary>');
lines.push('    /// <param name="library">The built-in library.</param>');
lines.push('    /// <param name="name">The kebab-case name the library itself uses.</param>');
lines.push('    internal static string? ClassName(ShadcnIconLibrary library, string name) => library switch');
lines.push('    {');
for (const library of libraries) {
  const value = className(library);
  if (value === null) {
    continue;
  }

  lines.push(`        ShadcnIconLibrary.${library.name} => ${value.includes('{name}') ? `$"${value}"` : `"${value}"`},`);
}
lines.push('        _ => null,');
lines.push('    };');
lines.push('}');
lines.push('');

fs.writeFileSync(generatedFile, lines.join('\n'), 'utf8');

for (const { library, count, bytes, output } of summaries) {
  console.log(`${library.name}: ${count} glyphs, ${(bytes / 1024).toFixed(0)} KB -> ${output}`);
}
console.log(`Wrote ${generatedFile}`);
if (collisions.length > 0) {
  console.log(`Skipped ${collisions.length} names that normalize to an existing key: ${collisions.slice(0, 10).join(', ')}`);
}
