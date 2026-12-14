namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Who wrote an <see cref="AiChatMessage"/>. It mirrors the roles of an AI SDK message so a
/// consumer can map a server payload one to one.
/// </summary>
public enum AiChatRole
{
    /// <summary><c>user</c>: a person typing in the composer.</summary>
    User,

    /// <summary><c>assistant</c>: the model's reply, streamed as text, reasoning, tool and source parts.</summary>
    Assistant,

    /// <summary><c>system</c>: an instruction the host added to the thread rather than a turn.</summary>
    System,

    /// <summary><c>tool</c>: the answer of a tool call, usually one <see cref="AiToolPart"/>.</summary>
    Tool,
}

/// <summary>
/// One file a person attached to a submission. The library never uploads anything: it only carries
/// the metadata from <see cref="IShadcnChatRuntime.SubmitAsync"/> to the consumer's transport.
/// </summary>
/// <param name="Name">The file name shown next to the attachment, for example <c>report.pdf</c>.</param>
/// <param name="ContentType">The MIME type, for example <c>image/png</c> or <c>application/pdf</c>.</param>
/// <param name="Url">
/// Where the bytes are: a <c>blob:</c> URL created in the browser, a <c>data:</c> URL, or a server
/// URL the host already uploaded to.
/// </param>
/// <param name="Size">The size in bytes when the transport reports it; <see langword="null"/> otherwise.</param>
public sealed record AiChatAttachment(
    string Name,
    string ContentType,
    string Url,
    long? Size = null);

/// <summary>
/// One piece of a message body. A part is the unit a transport streams and updates, so a message is
/// a list of parts rather than one string: text arrives token by token, a tool call appears before
/// its output, and a source list is appended at the end.
/// </summary>
/// <remarks>
/// The hierarchy is closed on purpose — four shapes cover the parts of the AI SDK:
/// <see cref="AiTextPart"/>, <see cref="AiReasoningPart"/>, <see cref="AiToolPart"/> and
/// <see cref="AiSourcePart"/>. A consumer switches on the concrete record with pattern matching
/// (no reflection, no visitor, no registry) when it renders <see cref="AiChat"/>.
/// </remarks>
public abstract record AiChatPart;

/// <summary>The visible text of a message.</summary>
/// <param name="Text">
/// The text itself — plain text or Markdown, depending on what the host renders with. An empty value
/// is a valid part: it keeps the message alive while the first token is in flight.
/// </param>
/// <param name="Streaming">
/// <see langword="true"/> while more tokens are expected for this part; it renders as
/// <c>data-status="running"</c> plus <c>aria-busy="true"</c> through <see cref="AiPartStatus.Running"/>.
/// </param>
public sealed record AiTextPart(string Text, bool Streaming = false) : AiChatPart;

/// <summary>The model's reasoning (“thinking”) text, shown in a collapsible block above the answer.</summary>
/// <param name="Text">The reasoning text; usually replaced on every token while the model thinks.</param>
/// <param name="Duration">How long the model reasoned, shown as a hint once the block is finished.</param>
/// <param name="Status">
/// The lifecycle of the thinking block. <see cref="AiPartStatus.Success"/> by default — a finished
/// block — and <see cref="AiPartStatus.Running"/> while the model is still thinking, which streams
/// the text through <see cref="AiReasoning"/> instead of relying on the message status. The
/// positional constructor stays source-compatible: <c>new AiReasoningPart("…", duration)</c> keeps
/// working.
/// </param>
public sealed record AiReasoningPart(
    string Text,
    TimeSpan? Duration = null,
    AiPartStatus Status = AiPartStatus.Success) : AiChatPart;

/// <summary>One tool call of a message, from the arguments to the result.</summary>
/// <param name="Call">
/// The call itself. It is the same model the <see cref="AiTool"/> component takes, so a consumer can
/// pass it straight through instead of copying the fields.
/// </param>
public sealed record AiToolPart(AiToolCall Call) : AiChatPart;

/// <summary>One source the answer cited.</summary>
/// <param name="Source">
/// The link itself. It is the same model <see cref="AiSource"/> and <see cref="AiSources"/> take, so a
/// consumer can forward it without mapping.
/// </param>
public sealed record AiSourcePart(AiSourceItem Source) : AiChatPart;

/// <summary>One message of a thread: who wrote it, what it is made of, and how far it got.</summary>
/// <param name="Id">
/// The stable identifier of the message. <see cref="IShadcnChatRuntime.RetryAsync"/> takes it, and a
/// streaming update must keep it so the host can replace the message in place.
/// </param>
/// <param name="Role">Who wrote the message.</param>
/// <param name="Parts">The body, in the order the transport produced it.</param>
/// <param name="Status">
/// The lifecycle of the message as a whole; <see cref="AiPartStatus.Success"/> for a finished turn and
/// <see cref="AiPartStatus.Running"/> while it streams.
/// </param>
/// <param name="CreatedAt">
/// When the message was created, in UTC. <see cref="Create"/> fills it in; a message built by hand
/// with the positional constructor leaves it at <see cref="DateTimeOffset.MinValue"/> when the
/// argument is omitted.
/// </param>
public sealed record AiChatMessage(
    string Id,
    AiChatRole Role,
    IReadOnlyList<AiChatPart> Parts,
    AiPartStatus Status = AiPartStatus.Success,
    DateTimeOffset CreatedAt = default)
{
    /// <summary>
    /// The files the person attached to the message — what the composer sent with the turn. Empty by
    /// default, so a message written by hand stays attachment-free; set it with
    /// <c>with { Attachments = attachments }</c> or through <see cref="Create"/> when the host echoes
    /// the composer's files back into the thread. Nothing is uploaded or fetched here: the values are
    /// the same metadata <see cref="IShadcnChatRuntime.SubmitAsync"/> received.
    /// </summary>
    public IReadOnlyList<AiChatAttachment> Attachments { get; init; } = [];

    /// <summary>
    /// Creates a message with a page-unique id and the current UTC timestamp — the usual way to start
    /// a turn without inventing ids by hand.
    /// </summary>
    /// <param name="role">Who wrote the message.</param>
    /// <param name="parts">The body of the message.</param>
    /// <param name="id">
    /// The identifier to use instead of a generated one. Pass the id of the message being streamed
    /// when the host already assigned it.
    /// </param>
    /// <param name="status">The initial lifecycle; <see cref="AiPartStatus.Success"/> by default.</param>
    /// <param name="attachments">
    /// The files attached to the message, or <see langword="null"/> for none; an empty list is stored
    /// when omitted.
    /// </param>
    /// <returns>The new message.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="parts"/> is <see langword="null"/>.</exception>
    public static AiChatMessage Create(
        AiChatRole role,
        IReadOnlyList<AiChatPart> parts,
        string? id = null,
        AiPartStatus status = AiPartStatus.Success,
        IReadOnlyList<AiChatAttachment>? attachments = null)
    {
        ArgumentNullException.ThrowIfNull(parts);
        return new AiChatMessage(id ?? ShadcnId.New("message"), role, parts, status, DateTimeOffset.UtcNow)
        {
            Attachments = attachments ?? [],
        };
    }
}

/// <summary>
/// The state and the commands of a chat thread, without any transport. The library ships no network
/// client: a SignalR hub listener, an SSE <c>fetch</c>, a WebSocket, a local echo or a test double
/// implements this interface, and <see cref="AiChat"/> renders whatever it reports. That keeps the
/// visual components free of a backend dependency while the host stays free to pick one.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Changed"/> is raised after <see cref="Messages"/> or <see cref="IsRunning"/> changed.
/// A network transport (SignalR, SSE) raises it from its own callback, which is usually not the
/// renderer thread, so a subscriber has to marshal the render — <see cref="AiChat"/> does that with
/// <c>ComponentBase.InvokeAsync</c> and does not require the runtime to know about Blazor.
/// </para>
/// <para>
/// The interface is deliberately small: <see cref="SubmitAsync"/> sends a turn,
/// <see cref="CancelAsync"/> stops the one in flight, and <see cref="RetryAsync"/> asks for the turn
/// behind a message id again. Everything a consumer needs to render the thread is on
/// <see cref="Messages"/>.
/// </para>
/// </remarks>
public interface IShadcnChatRuntime
{
    /// <summary>
    /// The messages of the thread, oldest first, as a snapshot: a transport callback may append or
    /// replace messages on another thread while the caller enumerates the returned list.
    /// </summary>
    IReadOnlyList<AiChatMessage> Messages { get; }

    /// <summary>
    /// <see langword="true"/> while a turn is in flight — submitted, retried or otherwise busy. The
    /// host uses it to disable the composer and to turn the send button into a cancel button.
    /// </summary>
    bool IsRunning { get; }

    /// <summary>
    /// Raised after <see cref="Messages"/> or <see cref="IsRunning"/> changed, and after a part of an
    /// existing message was replaced. May be raised on a non-renderer thread.
    /// </summary>
    event Action? Changed;

    /// <summary>
    /// Sends one turn of the person to the model and starts streaming the answer into
    /// <see cref="Messages"/>.
    /// </summary>
    /// <param name="text">The prompt as the composer produced it; never <see langword="null"/>.</param>
    /// <param name="attachments">The files attached to the prompt, or <see langword="null"/> when there are none.</param>
    /// <param name="cancellationToken">Cancels the submission on the transport side.</param>
    /// <returns>A task that completes when the transport accepted the turn, not when the answer is done.</returns>
    Task SubmitAsync(
        string text,
        IReadOnlyList<AiChatAttachment>? attachments = null,
        CancellationToken cancellationToken = default);

    /// <summary>Stops the turn in flight and leaves the messages already received in place.</summary>
    /// <returns>A task that completes when the transport acknowledged the cancel.</returns>
    Task CancelAsync();

    /// <summary>Asks the runtime to run the turn behind <paramref name="messageId"/> again.</summary>
    /// <param name="messageId">The <see cref="AiChatMessage.Id"/> of the message to retry.</param>
    /// <returns>A task that completes when the transport accepted the retry.</returns>
    Task RetryAsync(string messageId);
}

/// <summary>
/// The base of a runtime: it owns the message list, the running flag and the
/// <see cref="Changed"/> notification, so a consumer only writes the three transport calls. A SignalR
/// or SSE host overrides <see cref="SubmitCoreAsync"/>, <see cref="CancelCoreAsync"/> and
/// <see cref="RetryCoreAsync"/> and calls <see cref="AddMessage"/> and <see cref="ReplaceMessage"/>
/// from the message callback of the hub or the stream.
/// </summary>
/// <remarks>
/// <para>
/// The list and the flag are guarded by an internal lock, so <see cref="AddMessage"/>,
/// <see cref="ReplaceMessage"/> and <see cref="SetRunning"/> may be called straight from a transport
/// callback (a SignalR hub handler, an SSE <c>fetch</c>, a background task) while the renderer reads
/// the thread on its own thread. <see cref="Messages"/> hands out a snapshot, so enumerating it keeps
/// working while the transport appends, and <see cref="Changed"/> is raised after the lock is
/// released — a subscriber may read <see cref="Messages"/> or call a mutator again without deadlocking.
/// The subscriber still marshals the render itself (in Blazor through <c>ComponentBase.InvokeAsync</c>),
/// because the event may arrive on a transport thread.
/// </para>
/// <para>
/// The command methods on this class only validate and forward: they never change
/// <see cref="IsRunning"/> themselves, because only the transport knows whether a submission was
/// accepted. Call <see cref="SetRunning"/> where the transport actually changes state.
/// </para>
/// </remarks>
public abstract class ShadcnChatRuntime : IShadcnChatRuntime
{
    private readonly Lock _sync = new();
    private readonly List<AiChatMessage> _messages = [];
    private bool _isRunning;

    /// <inheritdoc />
    public IReadOnlyList<AiChatMessage> Messages
    {
        get
        {
            lock (_sync)
            {
                return _messages.ToArray();
            }
        }
    }

    /// <inheritdoc />
    public bool IsRunning
    {
        get
        {
            lock (_sync)
            {
                return _isRunning;
            }
        }
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <summary>How many components currently listen to <see cref="Changed"/> (used by the tests).</summary>
    internal int SubscriberCount => Changed?.GetInvocationList().Length ?? 0;

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public Task SubmitAsync(
        string text,
        IReadOnlyList<AiChatAttachment>? attachments = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        return SubmitCoreAsync(text, attachments, cancellationToken);
    }

    /// <inheritdoc />
    public Task CancelAsync() => CancelCoreAsync();

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="messageId"/> is <see langword="null"/>.</exception>
    public Task RetryAsync(string messageId)
    {
        ArgumentNullException.ThrowIfNull(messageId);
        return RetryCoreAsync(messageId);
    }

    /// <summary>The transport half of <see cref="SubmitAsync"/>: send the turn and start streaming.</summary>
    /// <param name="text">The prompt; already validated as not <see langword="null"/>.</param>
    /// <param name="attachments">The attached files, or <see langword="null"/> when there are none.</param>
    /// <param name="cancellationToken">The token of <see cref="SubmitAsync"/>.</param>
    /// <returns>A task that completes when the transport accepted the turn.</returns>
    protected abstract Task SubmitCoreAsync(
        string text,
        IReadOnlyList<AiChatAttachment>? attachments,
        CancellationToken cancellationToken);

    /// <summary>The transport half of <see cref="CancelAsync"/>: tell the backend to stop the turn.</summary>
    /// <returns>A task that completes when the transport acknowledged the cancel.</returns>
    protected abstract Task CancelCoreAsync();

    /// <summary>The transport half of <see cref="RetryAsync"/>: ask the backend to run the turn again.</summary>
    /// <param name="messageId">The id of the message to retry; already validated as not <see langword="null"/>.</param>
    /// <returns>A task that completes when the transport accepted the retry.</returns>
    protected abstract Task RetryCoreAsync(string messageId);

    /// <summary>
    /// Appends <paramref name="message"/> to the thread and raises <see cref="Changed"/>. Call it from
    /// the transport callback that receives a new message; the call is safe from any thread and the
    /// event arrives after the internal lock is released.
    /// </summary>
    /// <param name="message">The message to append.</param>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> is <see langword="null"/>.</exception>
    protected void AddMessage(AiChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        lock (_sync)
        {
            _messages.Add(message);
        }

        RaiseChanged();
    }

    /// <summary>
    /// Replaces the message whose <see cref="AiChatMessage.Id"/> equals
    /// <paramref name="message"/>.<see cref="AiChatMessage.Id"/> in place — the way a streamed token,
    /// a tool output or a finished status is published — and raises <see cref="Changed"/>. The
    /// position and the id are kept. When no message has that id the message is appended, so the same
    /// call also handles a transport that only sends snapshots. The call is safe from any thread and
    /// the event arrives after the internal lock is released.
    /// </summary>
    /// <param name="message">The new value of the message; the id identifies the message to update.</param>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> is <see langword="null"/>.</exception>
    protected void ReplaceMessage(AiChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        lock (_sync)
        {
            var replaced = false;
            for (var index = 0; index < _messages.Count; index++)
            {
                if (string.Equals(_messages[index].Id, message.Id, StringComparison.Ordinal))
                {
                    _messages[index] = message;
                    replaced = true;
                    break;
                }
            }

            if (!replaced)
            {
                _messages.Add(message);
            }
        }

        RaiseChanged();
    }

    /// <summary>
    /// Sets <see cref="IsRunning"/> and raises <see cref="Changed"/> when the value actually changed —
    /// a repeated <c>SetRunning(false)</c> does not re-render anything. The call is safe from any
    /// thread and the event arrives after the internal lock is released.
    /// </summary>
    /// <param name="running">The new busy state reported by the transport.</param>
    protected void SetRunning(bool running)
    {
        lock (_sync)
        {
            if (_isRunning == running)
            {
                return;
            }

            _isRunning = running;
        }

        RaiseChanged();
    }

    /// <summary>
    /// Raises <see cref="Changed"/> for a runtime that changed state the base does not know about — a
    /// selected model, a queue, a token count — so a host can re-render without a message update.
    /// </summary>
    protected void RaiseChanged() => Changed?.Invoke();
}
