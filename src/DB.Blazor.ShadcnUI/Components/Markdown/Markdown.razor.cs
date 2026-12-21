using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui-style <c>Markdown</c>: renders Markdown with Markdig into the shadcn markup the chat
/// components expect - headings, lists, tables, task lists, autolinks and code blocks with a copy
/// button - and throttles re-renders while a token stream is arriving.
/// </summary>
/// <remarks>
/// <para>
/// The upstream component (<c>components/prompt-kit/markdown.tsx</c>) parses with <c>marked</c>,
/// renders with <c>react-markdown</c> + <c>remark-gfm</c> and memoizes one block at a time. Here
/// Markdig does the parsing and <see cref="MarkdownSegmenter"/> splits the document into top-level
/// HTML runs and code blocks, so a code block can still be a real <see cref="CodeBlock"/> with a
/// <see cref="CodeBlockCopyButton"/> (a component cannot be hosted inside a raw HTML table cell or
/// list item, so nested code blocks stay HTML).
/// </para>
/// <para>
/// <see cref="AllowHtml"/> is off by default: Markdig's <c>DisableHtml</c> turns raw HTML into
/// escaped text, and <see cref="Sanitize"/> additionally drops hazardous URLs and inline handlers
/// from the generated markup. With <see cref="Streaming"/> on, <see cref="Content"/> changes are
/// coalesced to one render per <see cref="StreamingIntervalMs"/>; switching
/// <see cref="Streaming"/> off (or disabling it) renders the final value immediately, so the last
/// chunk is never lost. <see cref="ToHtml"/> is the same pipeline without a component, for tests
/// and server-side previews.
/// </para>
/// <para>
/// Set <see cref="Typeset"/> to render the HTML inside the shipped <c>typeset</c> layer
/// (<c>wwwroot/typeset.css</c>) instead of the inline Tailwind class list, so blog, docs and chat
/// surfaces share one rhythm controlled by <c>--typeset-size</c>/<c>--typeset-leading</c>/<c>--typeset-flow</c>.
/// </para>
/// </remarks>
public partial class Markdown : ShadcnComponent, IDisposable
{
    private volatile string? _pending;
    private MarkdownOptions _renderedOptions = new();
    private IReadOnlyList<MarkdownSegment> _segments = [];
    private string? _rendered;
    private Timer? _timer;
    private int _timerInterval;
    private bool _disposed;

    /// <summary>The Markdown source.</summary>
    [Parameter]
    public string? Content { get; set; }

    /// <summary>
    /// Throttles re-renders while tokens arrive; turn it off when the whole document is known and
    /// the final value must appear in the same render.
    /// </summary>
    [Parameter]
    public bool Streaming { get; set; }

    /// <summary>
    /// Renders raw HTML from the source. Off by default: raw HTML arrives as escaped text.
    /// </summary>
    [Parameter]
    public bool AllowHtml { get; set; }

    /// <summary>Enables GitHub-flavoured Markdown: pipe tables, task lists, extra emphasis.</summary>
    [Parameter]
    public bool Gfm { get; set; } = true;

    /// <summary>Turns bare URLs into links.</summary>
    [Parameter]
    public bool AutoLinks { get; set; } = true;

    /// <summary>
    /// Removes hazardous URLs (<c>javascript:</c>, <c>vbscript:</c>, <c>data:</c>) and inline
    /// event handlers from the rendered HTML.
    /// </summary>
    [Parameter]
    public bool Sanitize { get; set; } = true;

    /// <summary>Accessible name of the rendered document.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    /// Styles the rendered HTML with the shipped <c>typeset</c> layer
    /// (<c>_content/DB.Blazor.ShadcnUI/typeset.css</c>) instead of the built-in Tailwind class
    /// list. Combine with <c>typeset-scroll</c> around wide blocks; components inside remain
    /// untouched thanks to the layer's <c>[data-slot]</c> exclusion.
    /// </summary>
    [Parameter]
    public bool Typeset { get; set; }

    /// <summary>Replaces the built-in code-block component; receives the code text.</summary>
    [Parameter]
    public RenderFragment<string>? CodeBlockRenderer { get; set; }

    /// <summary>Extra actions appended after the built-in copy button of every code block.</summary>
    [Parameter]
    public RenderFragment<MarkdownCodeBlock>? CodeBlockActions { get; set; }

    /// <summary>Renders the built-in copy button in code-block headers; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowCodeBlockCopy { get; set; } = true;

    /// <summary>The minimum time between two streaming renders, in milliseconds.</summary>
    [Parameter]
    public int StreamingIntervalMs { get; set; } = 50;

    /// <summary>True while the streaming timer is running.</summary>
    internal bool IsTimerActive => _timer is not null;

    /// <summary>The content the current markup was rendered from.</summary>
    internal string? RenderedContent => _rendered;

    private MarkdownOptions Options => new(AllowHtml, Gfm, AutoLinks, Sanitize);

    private string? Classes => MergeClass(Typeset
        ? "typeset min-w-0"
        : "cn-markdown min-w-0 space-y-3 text-sm leading-relaxed [&_a]:underline [&_a]:underline-offset-4 [&_blockquote]:border-l-2 [&_blockquote]:pl-3 [&_blockquote]:text-muted-foreground [&_code]:font-mono [&_h1]:text-2xl [&_h1]:font-semibold [&_h2]:text-xl [&_h2]:font-semibold [&_h3]:text-base [&_h3]:font-semibold [&_hr]:border-border [&_li]:my-0.5 [&_ol]:list-decimal [&_ol]:pl-5 [&_p]:leading-7 [&_pre]:overflow-x-auto [&_pre]:rounded-lg [&_pre]:border [&_pre]:bg-muted [&_pre]:p-3 [&_ul]:list-disc [&_ul]:pl-5");

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _pending = Content;

        if (!Streaming || StreamingIntervalMs <= 0)
        {
            StopTimer();
            Render(Content);
            return;
        }

        // The first chunk is shown at once - an empty composer for one interval is worse than one
        // extra render - and later chunks are coalesced by the timer.
        if (_rendered is null)
        {
            Render(Content);
        }

        if (_timer is not null && _timerInterval != Math.Max(1, StreamingIntervalMs))
        {
            StopTimer();
        }

        StartTimer();
    }

    /// <summary>Renders Markdown to the component's HTML without a component instance.</summary>
    /// <param name="markdown">The source; <c>null</c>, empty or whitespace returns an empty string.</param>
    /// <param name="options">The pipeline switches; the defaults match the component's parameters.</param>
    /// <returns>The rendered HTML, including the <c>data-slot="markdown-code"</c> wrappers.</returns>
    public static string ToHtml(string? markdown, MarkdownOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return string.Empty;
        }

        var resolved = options ?? new MarkdownOptions();
        var html = Markdig.Markdown.ToHtml(markdown, MarkdownPipelines.Get(resolved));
        return MarkdownHtml.Transform(html, resolved.Sanitize, wrapCodeBlocks: true);
    }

    private void Render(string? content)
    {
        var options = Options;
        if (string.Equals(content, _rendered, StringComparison.Ordinal) && options == _renderedOptions)
        {
            return;
        }

        _rendered = content;
        _renderedOptions = options;
        // A fresh list keeps a timer-thread rebuild from mutating the snapshot a render is reading.
        _segments = MarkdownSegmenter.Split(content ?? string.Empty, options);
    }

    private void StartTimer()
    {
        if (_timer is not null)
        {
            return;
        }

        var interval = Math.Max(1, StreamingIntervalMs);
        _timerInterval = interval;
        _timer = new Timer(static state => ((Markdown)state!).OnTick(), this, interval, interval);
    }

    private void StopTimer() => Interlocked.Exchange(ref _timer, null)?.Dispose();

    private void OnTick()
    {
        if (_disposed)
        {
            return;
        }

        _ = InvokeAsync(RenderPendingAsync);
    }

    private async Task RenderPendingAsync()
    {
        if (_disposed)
        {
            return;
        }

        var pending = _pending;
        if (string.Equals(pending, _rendered, StringComparison.Ordinal))
        {
            return;
        }

        Render(pending);
        await InvokeAsync(StateHasChanged);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopTimer();
        GC.SuppressFinalize(this);
    }
}
