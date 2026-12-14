using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The pipeline switches <see cref="Markdown"/> and <see cref="Markdown.ToHtml"/> accept.
/// </summary>
/// <param name="AllowHtml">
/// Renders raw HTML from the source; <see langword="false"/> (the default) disables it, so
/// <c>&lt;script&gt;</c> arrives as escaped text.
/// </param>
/// <param name="Gfm">
/// Enables the GitHub-flavoured blocks the source relies on: pipe tables, task lists and extra
/// emphasis (strikethrough, sub/superscript).
/// </param>
/// <param name="AutoLinks">Turns bare URLs into anchors.</param>
/// <param name="Sanitize">
/// Removes hazardous URLs (<c>javascript:</c>, <c>vbscript:</c>, <c>data:</c>) and inline event
/// handlers from the rendered HTML.
/// </param>
public sealed record MarkdownOptions(
    bool AllowHtml = false,
    bool Gfm = true,
    bool AutoLinks = true,
    bool Sanitize = true);

/// <summary>The pipeline cache: one <see cref="MarkdownPipeline"/> per option combination.</summary>
internal static class MarkdownPipelines
{
    private static readonly ConcurrentDictionary<(bool AllowHtml, bool Gfm, bool AutoLinks), MarkdownPipeline> Cache = new();

    /// <summary>The shared pipeline for the given switches.</summary>
    public static MarkdownPipeline Get(MarkdownOptions options) =>
        Cache.GetOrAdd(
            (options.AllowHtml, options.Gfm, options.AutoLinks),
            static key => Create(key.AllowHtml, key.Gfm, key.AutoLinks));

    private static MarkdownPipeline Create(bool allowHtml, bool gfm, bool autoLinks)
    {
        var builder = new MarkdownPipelineBuilder();

        if (gfm)
        {
            builder.UsePipeTables()
                .UseTaskLists()
                .UseEmphasisExtras();
        }

        if (autoLinks)
        {
            builder.UseAutoLinks();
        }

        if (!allowHtml)
        {
            // Raw HTML becomes text (`&lt;script&gt;`) instead of markup: the Markdig switch the
            // component documents, not a post-hoc regex.
            builder.DisableHtml();
        }

        return builder.Build();
    }
}

/// <summary>One rendered piece of a <see cref="Markdown"/> document.</summary>
/// <param name="Html">The HTML of a run of non-code blocks, or <see langword="null"/> for a code block.</param>
/// <param name="Code">The code of a top-level fenced/indented block, or <see langword="null"/>.</param>
/// <param name="Language">The fence info string (first token) of <paramref name="Code"/>.</param>
internal sealed record MarkdownSegment(string? Html, string? Code = null, string? Language = null);

/// <summary>
/// Renders a Markdown document into the alternating HTML/code segments <see cref="Markdown"/>
/// needs: code blocks become Blazor components (a real copy button), everything else is HTML that
/// is placed with <c>MarkupString</c>.
/// </summary>
internal static class MarkdownSegmenter
{
    private const char MarkerStart = '\u0001';
    private const char MarkerEnd = '\u0002';

    /// <summary>Splits <paramref name="markdown"/> into HTML runs and top-level code blocks.</summary>
    public static IReadOnlyList<MarkdownSegment> Split(string markdown, MarkdownOptions options)
    {
        if (string.IsNullOrEmpty(markdown))
        {
            return [];
        }

        var pipeline = MarkdownPipelines.Get(options);
        var document = Markdig.Markdown.Parse(markdown, pipeline);
        var codes = new List<MarkdownSegment>();
        var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer);
        pipeline.Setup(renderer);

        // The stock renderer turns a code block into <pre><code>; replacing it lets the component
        // place a Blazor CodeBlock there instead. Nested blocks stay HTML (a table cell cannot host
        // a component without breaking the surrounding markup).
        renderer.ObjectRenderers.RemoveAll(static item => item is CodeBlockRenderer);
        renderer.ObjectRenderers.Insert(0, new SegmentingCodeBlockRenderer(codes));
        renderer.Render(document);
        writer.Flush();

        var html = MarkdownHtml.Transform(writer.ToString(), options.Sanitize, wrapCodeBlocks: false);
        return Interleave(html, codes);
    }

    private static IReadOnlyList<MarkdownSegment> Interleave(string html, List<MarkdownSegment> codes)
    {
        var segments = new List<MarkdownSegment>();
        var index = 0;
        while (index < html.Length)
        {
            var marker = html.IndexOf(MarkerStart, index);
            if (marker < 0)
            {
                AddHtml(segments, html[index..]);
                break;
            }

            AddHtml(segments, html[index..marker]);

            var end = html.IndexOf(MarkerEnd, marker);
            if (end < 0)
            {
                AddHtml(segments, html[marker..]);
                break;
            }

            var digits = html[(marker + 1)..end];
            if (int.TryParse(digits, out var codeIndex) && codeIndex >= 0 && codeIndex < codes.Count)
            {
                segments.Add(codes[codeIndex]);
            }

            index = end + 1;
        }

        return segments;
    }

    private static void AddHtml(List<MarkdownSegment> segments, string html)
    {
        if (!string.IsNullOrWhiteSpace(html))
        {
            segments.Add(new MarkdownSegment(html));
        }
    }

    /// <summary>
    /// Writes a marker for a top-level code block and the plain HTML block for a nested one.
    /// </summary>
    private sealed class SegmentingCodeBlockRenderer(List<MarkdownSegment> codes)
        : HtmlObjectRenderer<Markdig.Syntax.CodeBlock>
    {
        protected override void Write(HtmlRenderer renderer, Markdig.Syntax.CodeBlock block)
        {
            var code = block.Lines.ToString();
            var language = Language(block);

            if (block.Parent is MarkdownDocument)
            {
                renderer.Write(MarkerStart);
                renderer.Write(codes.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
                renderer.Write(MarkerEnd);
                codes.Add(new MarkdownSegment(null, code, language));
                renderer.EnsureLine();
                return;
            }

            // A code block inside a list item, a blockquote or a table cell: keep it as HTML so the
            // surrounding element stays well-formed.
            renderer.Write("<pre data-slot=\"markdown-code\" class=\"cn-markdown-pre\">");
            renderer.Write("<code data-slot=\"markdown-code-content\"");
            if (!string.IsNullOrEmpty(language))
            {
                renderer.Write(" class=\"language-");
                renderer.WriteEscape(language);
                renderer.Write("\"");
            }

            renderer.Write(">");
            renderer.WriteEscape(code);
            renderer.Write("</code></pre>");
            renderer.EnsureLine();
        }

        private static string? Language(Markdig.Syntax.CodeBlock block)
        {
            if (block is not FencedCodeBlock fenced || string.IsNullOrWhiteSpace(fenced.Info))
            {
                return null;
            }

            var info = fenced.Info.Trim();
            var space = info.IndexOf(' ');
            return space < 0 ? info : info[..space];
        }
    }
}

/// <summary>
/// The HTML post-processing every rendered document goes through: shadcn slots/classes on code,
/// inline code and tables, <c>rel="noopener"</c> on links, and the optional sanitize pass.
/// </summary>
internal static class MarkdownHtml
{
    private const string InlineCodeClass =
        "cn-markdown-inline-code rounded-sm bg-muted px-1 py-0.5 font-mono text-[0.85em]";

    private const string TableClass = "cn-markdown-table w-full border-collapse text-sm";

    private const string PreClass = "cn-markdown-pre overflow-x-auto rounded-lg border bg-muted p-3 text-sm";

    private const string CodeWrapperClass = "cn-markdown-code relative my-3";

    /// <summary>Rewrites the raw Markdig output.</summary>
    /// <param name="html">The rendered document.</param>
    /// <param name="sanitize">Removes hazardous URLs and inline handlers.</param>
    /// <param name="wrapCodeBlocks">
    /// Wraps every <c>&lt;pre&gt;</c> in a <c>data-slot="markdown-code"</c> div; used by the static
    /// <see cref="Markdown.ToHtml"/> path, where code blocks have no Blazor component around them.
    /// </param>
    public static string Transform(string html, bool sanitize, bool wrapCodeBlocks)
    {
        if (string.IsNullOrEmpty(html))
        {
            return html;
        }

        var output = new StringBuilder(html.Length + 128);
        var insidePre = false;
        var wrappedPre = false;
        string? skipped = null;
        var index = 0;

        while (index < html.Length)
        {
            var open = html.IndexOf('<', index);
            if (open < 0)
            {
                if (skipped is null)
                {
                    output.Append(html, index, html.Length - index);
                }

                break;
            }

            if (skipped is not null)
            {
                // Inside a dropped <script>/<style>/<iframe>: discard text and tags until the
                // matching closing tag.
                var stop = FindTagEnd(html, open);
                if (stop < 0)
                {
                    break;
                }

                var inner = html[open..(stop + 1)];
                if (inner.Length > 1 && inner[1] == '/' && TagName(inner) == skipped)
                {
                    skipped = null;
                }

                index = stop + 1;
                continue;
            }

            output.Append(html, index, open - index);

            if (open + 1 < html.Length && html[open + 1] == '!')
            {
                var commentEnd = html.IndexOf('>', open);
                if (commentEnd < 0)
                {
                    output.Append(html, open, html.Length - open);
                    break;
                }

                output.Append(html, open, commentEnd - open + 1);
                index = commentEnd + 1;
                continue;
            }

            var close = FindTagEnd(html, open);
            if (close < 0)
            {
                output.Append(html, open, html.Length - open);
                break;
            }

            var raw = html[open..(close + 1)];
            var name = TagName(raw);
            var closing = raw.Length > 1 && raw[1] == '/';

            if (sanitize && !closing && IsExecutable(name))
            {
                // Raw HTML is only in play when AllowHtml is on; a script/style/frame has no place
                // in a rendered answer, so the element and its body are dropped.
                skipped = name;
                index = close + 1;
                continue;
            }

            if (name == "pre" && !raw.StartsWith("</", StringComparison.Ordinal))
            {
                if (insidePre)
                {
                    output.Append(raw);
                }
                else if (wrapCodeBlocks)
                {
                    output.Append("<div data-slot=\"markdown-code\" class=\"")
                        .Append(CodeWrapperClass)
                        .Append("\"><pre data-slot=\"markdown-pre\" class=\"")
                        .Append(PreClass)
                        .Append("\">");
                    wrappedPre = true;
                }
                else
                {
                    output.Append(raw);
                }

                insidePre = true;
            }
            else if (name == "pre")
            {
                output.Append(raw);
                if (wrappedPre)
                {
                    output.Append("</div>");
                    wrappedPre = false;
                }

                insidePre = false;
            }
            else if (name == "code" && !insidePre && raw == "<code>")
            {
                output.Append("<code data-slot=\"markdown-inline-code\" class=\"")
                    .Append(InlineCodeClass)
                    .Append("\">");
            }
            else if (name == "table" && raw == "<table>")
            {
                output.Append("<table data-slot=\"markdown-table\" class=\"")
                    .Append(TableClass)
                    .Append("\">");
            }
            else
            {
                output.Append(RewriteAttributes(raw, name, sanitize));
            }


            index = close + 1;
        }

        return output.ToString();
    }

    private static bool IsExecutable(string name) =>
        name is "script" or "style" or "iframe" or "object" or "embed";

    private static int FindTagEnd(string html, int open)
    {
        char quote = '\0';
        for (var index = open + 1; index < html.Length; index++)
        {
            var current = html[index];
            if (quote != '\0')
            {
                if (current == quote)
                {
                    quote = '\0';
                }

                continue;
            }

            if (current is '"' or '\'')
            {
                quote = current;
                continue;
            }

            if (current == '>')
            {
                return index;
            }
        }

        return -1;
    }

    private static string TagName(string raw)
    {
        var index = 1;
        if (index < raw.Length && raw[index] == '/')
        {
            index++;
        }

        var start = index;
        while (index < raw.Length &&
               (char.IsLetterOrDigit(raw[index]) || raw[index] is '-' or '_'))
        {
            index++;
        }

        return raw[start..index].ToLowerInvariant();
    }

    private static string RewriteAttributes(string raw, string name, bool sanitize)
    {
        if (raw.Length < 3 || raw[1] == '/')
        {
            // Closing tags never carry attributes worth rewriting.
            return raw;
        }

        var isLink = name == "a";
        var isImage = name == "img";
        var isResource = isLink || isImage;

        var inner = raw[1..^1].TrimEnd('/');
        var space = inner.IndexOf(' ');
        if (space < 0)
        {
            return isLink ? "<a rel=\"noopener\">" : raw;
        }

        var attributes = ParseAttributes(inner[(space + 1)..]);
        var hasRel = false;
        var needsTaskListLabel = name == "input" &&
                                 attributes.Any(static attribute =>
                                     attribute.Name.Equals("type", StringComparison.OrdinalIgnoreCase) &&
                                     string.Equals(attribute.Value, "checkbox", StringComparison.OrdinalIgnoreCase)) &&
                                 !attributes.Any(static attribute =>
                                     attribute.Name.Equals("aria-label", StringComparison.OrdinalIgnoreCase) ||
                                     attribute.Name.Equals("aria-labelledby", StringComparison.OrdinalIgnoreCase) ||
                                     attribute.Name.Equals("id", StringComparison.OrdinalIgnoreCase) ||
                                     attribute.Name.Equals("title", StringComparison.OrdinalIgnoreCase));
        var changed = sanitize || isLink || needsTaskListLabel;

        if (!changed)
        {
            return raw;
        }

        var builder = new StringBuilder(raw.Length + 24);
        builder.Append('<').Append(inner[..space]);

        foreach (var attribute in attributes)
        {
            if (sanitize && attribute.Name.StartsWith("on", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (sanitize && isResource &&
                (attribute.Name.Equals("href", StringComparison.OrdinalIgnoreCase) ||
                 attribute.Name.Equals("src", StringComparison.OrdinalIgnoreCase) ||
                 attribute.Name.Equals("action", StringComparison.OrdinalIgnoreCase)) &&
                IsUnsafeUrl(attribute.Value))
            {
                continue;
            }

            if (isLink && attribute.Name.Equals("rel", StringComparison.OrdinalIgnoreCase))
            {
                hasRel = true;
            }

            builder.Append(' ').Append(attribute.Name);
            if (attribute.Value is not null)
            {
                builder.Append("=\"").Append(attribute.Value).Append('"');
            }
        }

        if (isLink && !hasRel)
        {
            builder.Append(" rel=\"noopener\"");
        }

        if (needsTaskListLabel)
        {
            // Markdig's task-list checkbox has no label of its own; without a name axe fails it as a
            // form field. The state stays announced because the checkbox itself is not hidden.
            builder.Append(" aria-label=\"");
            builder.Append(WebUtility.HtmlEncode(ShadcnLocalizer.Get("Task list")));
            builder.Append('"');
        }

        builder.Append('>');
        return builder.ToString();
    }

    private static bool IsUnsafeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        // The browser decodes entities in an attribute before it resolves the scheme, so
        // `java&#x73;cript:` must be judged after decoding. Whitespace and control characters
        // inside the scheme are ignored by some browsers as well.
        var decoded = WebUtility.HtmlDecode(url);
        var normalized = new string(decoded.Where(character => !char.IsWhiteSpace(character) && !char.IsControl(character)).ToArray());
        return normalized.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ||
               normalized.StartsWith("vbscript:", StringComparison.OrdinalIgnoreCase) ||
               normalized.StartsWith("data:", StringComparison.OrdinalIgnoreCase);
    }

    private static List<MarkdownAttribute> ParseAttributes(string inner)
    {
        var attributes = new List<MarkdownAttribute>();
        var index = 0;

        while (index < inner.Length)
        {
            while (index < inner.Length && (char.IsWhiteSpace(inner[index]) || inner[index] == '/'))
            {
                index++;
            }

            if (index >= inner.Length)
            {
                break;
            }

            var nameStart = index;
            while (index < inner.Length &&
                   !char.IsWhiteSpace(inner[index]) && inner[index] != '=' && inner[index] != '>')
            {
                index++;
            }

            var name = inner[nameStart..index];
            if (name.Length == 0)
            {
                index++;
                continue;
            }

            while (index < inner.Length && char.IsWhiteSpace(inner[index]))
            {
                index++;
            }

            string? value = null;
            if (index < inner.Length && inner[index] == '=')
            {
                index++;
                while (index < inner.Length && char.IsWhiteSpace(inner[index]))
                {
                    index++;
                }

                if (index < inner.Length && inner[index] is '"' or '\'')
                {
                    var quote = inner[index++];
                    var valueStart = index;
                    while (index < inner.Length && inner[index] != quote)
                    {
                        index++;
                    }

                    value = inner[valueStart..index];
                    if (index < inner.Length)
                    {
                        index++;
                    }
                }
                else
                {
                    var valueStart = index;
                    while (index < inner.Length && !char.IsWhiteSpace(inner[index]))
                    {
                        index++;
                    }

                    value = inner[valueStart..index];
                }
            }

            attributes.Add(new MarkdownAttribute(name, value));
        }

        return attributes;
    }

    private readonly record struct MarkdownAttribute(string Name, string? Value);
}
