using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The layout of a chat thread: a header, the messages and the composer. Without a runtime it only
/// lays the slots out (<c>ChildContent</c> holds the thread); with an <see cref="IShadcnChatRuntime"/>
/// the messages slot renders the runtime's messages — through <see cref="RuntimeContent"/> when the
/// host brings its own layout, otherwise through the built-in thread renderer.
/// </summary>
/// <remarks>
/// <para>
/// The thread can also be driven by an <see cref="IShadcnChatRuntime"/>: set <see cref="Runtime"/>
/// and the messages slot renders the runtime's <see cref="IShadcnChatRuntime.Messages"/> through a
/// built-in thread renderer, re-rendering every time the runtime raises
/// <see cref="IShadcnChatRuntime.Changed"/>. <see cref="RuntimeContent"/> replaces that renderer
/// when the host wants its own layout, and <see cref="MessageTemplate"/> overrides a single message
/// inside the built-in one. The library still ships no network client — a SignalR hub, an SSE stream
/// or a local echo implements the interface — so a thread works both with and without a runtime.
/// </para>
/// <para>
/// The built-in renderer shows text through <see cref="Markdown"/> (opt out with
/// <see cref="UseMarkdown"/>), gives attachments with a <see cref="AiChatAttachment.Url"/> a preview
/// link (an image thumbnail for an image), and resolves a tool body per name through
/// <see cref="ToolTemplates"/>/<see cref="ToolContentTemplate"/> before falling back to
/// <see cref="AiTool"/>'s own body.
/// </para>
/// </remarks>
public partial class AiChat : ShadcnPart, IDisposable
{
    private IShadcnChatRuntime? _attachedRuntime;
    private bool _disposed;

    /// <summary>Extensions that make an attachment an image when the transport sends a generic MIME type.</summary>
    private static readonly string[] ImageExtensions =
        [".png", ".jpg", ".jpeg", ".gif", ".webp", ".avif", ".svg", ".bmp"];

    /// <summary>Thread title, for example <c>New Thread</c>; omitted when <see cref="Header"/> is set.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>Thread description under the title.</summary>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>Actions next to the title, for example the reset button.</summary>
    [Parameter]
    public RenderFragment? HeaderActions { get; set; }

    /// <summary>Full header override; takes precedence over <see cref="Title"/> and <see cref="Description"/>.</summary>
    [Parameter]
    public RenderFragment? Header { get; set; }

    /// <summary>Content shown while the thread has no messages; <c>ChildContent</c> holds the thread.</summary>
    [Parameter]
    public RenderFragment? EmptyContent { get; set; }

    /// <summary>The composer slot, rendered under the messages.</summary>
    [Parameter]
    public RenderFragment? Composer { get; set; }

    /// <summary>
    /// The state and the commands of the thread. When it is set, the messages slot renders
    /// <see cref="RuntimeContent"/> — or, when that fragment is <see langword="null"/>, the built-in
    /// thread renderer — and the component re-renders on every <see cref="IShadcnChatRuntime.Changed"/>;
    /// when it is <see langword="null"/> the thread is a plain layout and
    /// <see cref="ShadcnPart.ChildContent"/>/<see cref="EmptyContent"/> are used.
    /// </summary>
    /// <remarks>
    /// Nothing here knows about a transport: subscribe a SignalR hub, an SSE <c>fetch</c> or any other
    /// backend in the host, put the resulting messages into the runtime, and the thread follows. The
    /// subscription is moved when the parameter changes and removed when the component is disposed.
    /// </remarks>
    [Parameter]
    public IShadcnChatRuntime? Runtime { get; set; }

    /// <summary>
    /// The messages slot when <see cref="Runtime"/> is set: the runtime is passed into the fragment so
    /// the content can render <see cref="IShadcnChatRuntime.Messages"/> and call
    /// <see cref="IShadcnChatRuntime.CancelAsync"/> or <see cref="IShadcnChatRuntime.RetryAsync"/>.
    /// Ignored when <see cref="Runtime"/> is <see langword="null"/>; when the fragment is not set the
    /// built-in thread renderer fills the slot instead (and the <c>ChildContent</c>/
    /// <see cref="EmptyContent"/> path applies only without a runtime).
    /// </summary>
    /// <example>
    /// <code>
    /// &lt;AiChat Runtime="@runtime" RuntimeContent="@(chat =&gt; @&lt;MessageScroller&gt;
    ///     @foreach (var message in chat.Messages)
    ///     {
    ///         &lt;Message Role="@message.Role.ToString()" Status="@message.Status"&gt;
    ///             @foreach (var part in message.Parts)
    ///             {
    ///                 @switch (part)
    ///                 {
    ///                     case AiTextPart text: @text.Text break;
    ///                     case AiReasoningPart reasoning: &lt;AiReasoning Text="@reasoning.Text" /&gt; break;
    ///                     case AiToolPart tool: &lt;AiTool Call="@tool.Call" /&gt; break;
    ///                 }
    ///             }
    ///         &lt;/Message&gt;
    ///     }
    /// &lt;/MessageScroller&gt;)"&gt;
    /// </code>
    /// </example>
    [Parameter]
    public RenderFragment<IShadcnChatRuntime>? RuntimeContent { get; set; }

    /// <summary>
    /// Replaces a message of the built-in thread renderer. The fragment receives the whole
    /// <see cref="AiChatMessage"/> and returns the row, or <see langword="null"/> to keep the default
    /// body — so a host can give one turn an avatar, Markdown, attachments or actions while the rest
    /// stay stock. Under nullable reference types the "not mine" case is <c>null!</c>:
    /// <c>MessageTemplate="@(message =&gt; message.Role == AiChatRole.Assistant ? MyCard(message) : null!)"</c>.
    /// Ignored when <see cref="RuntimeContent"/> is set; <see langword="null"/> renders every message
    /// with the default body.
    /// </summary>
    [Parameter]
    public RenderFragment<AiChatMessage>? MessageTemplate { get; set; }

    /// <summary>
    /// Renders an <see cref="AiTextPart"/> through <see cref="Markdown"/> inside the bubble — the
    /// default, because a model answers in Markdown. <see cref="AiTextPart.Streaming"/> becomes
    /// <see cref="Markdown.Streaming"/>, so a token stream is throttled instead of re-parsed on every
    /// token. Set it to <see langword="false"/> to keep the plain, pre-wrapped text path (for a host
    /// whose transport already sends HTML or whose answers are plain text).
    /// </summary>
    [Parameter]
    public bool UseMarkdown { get; set; } = true;

    /// <summary>
    /// Replaces the body of every <see cref="AiTool"/> the built-in thread renderer creates — the
    /// fallback for a call whose name is not in <see cref="ToolTemplates"/>. A tool call can be shown
    /// as a card of its own (see <see cref="AiTool.ContentTemplate"/>). Ignored when
    /// <see cref="RuntimeContent"/> or <see cref="MessageTemplate"/> is set.
    /// </summary>
    [Parameter]
    public RenderFragment<AiToolCall>? ToolContentTemplate { get; set; }

    /// <summary>
    /// Per-name body templates of the built-in thread renderer, keyed by <see cref="AiToolCall.Name"/>.
    /// A call whose name is present renders <c>ToolTemplates[name]</c> as its
    /// <see cref="AiTool.ContentTemplate"/>; every other call falls back to
    /// <see cref="ToolContentTemplate"/> and then to the default input/output/error body. That lets a
    /// host keep one card type per tool (<c>run_command</c> → terminal, <c>show_chart</c> → chart)
    /// without inspecting the call in a single catch-all fragment. Ignored when
    /// <see cref="RuntimeContent"/> or <see cref="MessageTemplate"/> is set.
    /// </summary>
    [Parameter]
    public IReadOnlyDictionary<string, RenderFragment<AiToolCall>>? ToolTemplates { get; set; }

    private string? Classes => MergeClass("relative flex min-h-0 w-full flex-col gap-4 bg-background");

    /// <summary>The shared header class list, used by both the slot and the default header.</summary>
    private string? HeaderClasses => MergeClass("flex items-start justify-between gap-4 p-4 pb-0");

    /// <summary>A person's turn sits on the end side; everything the model or a tool wrote starts.</summary>
    private static MessageAlign AlignOf(AiChatMessage message) =>
        message.Role == AiChatRole.User ? MessageAlign.End : MessageAlign.Start;

    /// <summary>The bubble mirrors the message side so the text lines up with the row.</summary>
    private static BubbleAlign BubbleAlignOf(AiChatMessage message) =>
        message.Role == AiChatRole.User ? BubbleAlign.End : BubbleAlign.Start;

    /// <summary>
    /// The bubble a text part renders in: a filled one for the person, the ghost one for the model
    /// (the transcript convention of <c>Preview03SimpleChat</c>, which keeps the answer readable for
    /// long text).
    /// </summary>
    private static BubbleVariant BubbleVariantOf(AiChatMessage message) =>
        message.Role == AiChatRole.User ? BubbleVariant.Default : BubbleVariant.Ghost;

    /// <summary><see cref="AiChatRole"/> → <c>data-role</c>, as the AI SDK spells the roles.</summary>
    private static string RoleName(AiChatRole role) => role switch
    {
        AiChatRole.User => "user",
        AiChatRole.Assistant => "assistant",
        AiChatRole.System => "system",
        _ => "tool",
    };

    /// <summary>
    /// The body template of one tool call: the per-name entry when <see cref="ToolTemplates"/> has
    /// one, otherwise the catch-all <see cref="ToolContentTemplate"/> (<see langword="null"/> lets
    /// <see cref="AiTool"/> render its default input/output/error body).
    /// </summary>
    private RenderFragment<AiToolCall>? ToolTemplateOf(AiToolCall call) =>
        ToolTemplates is { Count: > 0 } templates && templates.TryGetValue(call.Name, out var template)
            ? template
            : ToolContentTemplate;

    /// <summary>
    /// True when an attachment is an image, so the composer echo can show a thumbnail instead of a
    /// file row: the MIME type wins, and a known extension covers a transport that only sends a name.
    /// </summary>
    private static bool IsImageAttachment(AiChatAttachment attachment) =>
        attachment.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
        || ImageExtensions.Any(extension => attachment.Name.EndsWith(extension, StringComparison.OrdinalIgnoreCase));

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (ReferenceEquals(_attachedRuntime, Runtime))
        {
            return;
        }

        DetachRuntime();
        if (Runtime is not null)
        {
            Runtime.Changed += HandleRuntimeChanged;
            _attachedRuntime = Runtime;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        DetachRuntime();
    }

    /// <summary>
    /// Forwards a runtime notification to the renderer. The event may be raised by a transport
    /// callback on another thread, so the render goes through <c>ComponentBase.InvokeAsync</c>.
    /// </summary>
    private void HandleRuntimeChanged()
    {
        if (_disposed)
        {
            return;
        }

        _ = InvokeAsync(StateHasChanged);
    }

    private void DetachRuntime()
    {
        if (_attachedRuntime is null)
        {
            return;
        }

        _attachedRuntime.Changed -= HandleRuntimeChanged;
        _attachedRuntime = null;
    }
}
