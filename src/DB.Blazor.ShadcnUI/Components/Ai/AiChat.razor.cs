using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The layout of a chat thread: a header, the messages and the composer. It only lays the slots
/// out; the consumer puts a <c>MessageScroller</c> or a list of <c>Message</c> components in
/// <c>ChildContent</c> and a <c>PromptInput</c> in <see cref="Composer"/>.
/// </summary>
/// <remarks>
/// The thread can also be driven by an <see cref="IShadcnChatRuntime"/>: set <see cref="Runtime"/>
/// together with <see cref="RuntimeContent"/> and the messages slot renders the runtime's messages,
/// re-rendering every time the runtime raises <see cref="IShadcnChatRuntime.Changed"/>. The library
/// still ships no network client — a SignalR hub, an SSE stream or a local echo implements the
/// interface — so a thread works both with and without a runtime.
/// </remarks>
public partial class AiChat : ShadcnPart, IDisposable
{
    private IShadcnChatRuntime? _attachedRuntime;
    private bool _disposed;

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
    /// <see cref="RuntimeContent"/> and the component re-renders on every
    /// <see cref="IShadcnChatRuntime.Changed"/>; when it is <see langword="null"/> the thread is a
    /// plain layout and <see cref="ShadcnPart.ChildContent"/>/<see cref="EmptyContent"/> are used.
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
    /// Ignored when <see cref="Runtime"/> is <see langword="null"/> or the fragment is not set, which
    /// keeps the <c>ChildContent</c>/<see cref="EmptyContent"/> path unchanged.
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
    ///                     case AiReasoningPart reasoning: &lt;AiReasoning Content="@reasoning.Text" /&gt; break;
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

    private string? Classes => MergeClass("relative flex min-h-0 w-full flex-col gap-4 bg-background");

    /// <summary>The shared header class list, used by both the slot and the default header.</summary>
    private string? HeaderClasses => MergeClass("flex items-start justify-between gap-4 p-4 pb-0");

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
