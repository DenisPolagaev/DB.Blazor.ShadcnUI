namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Lifecycle of one AI part (a tool call, a reasoning block, a message body, an attachment). Every
/// part that carries it renders the value into <c>data-status</c> and sets
/// <c>aria-busy="true"</c> while <see cref="Running"/>.
/// </summary>
public enum AiPartStatus
{
    /// <summary><c>pending</c>: queued, nothing has happened yet.</summary>
    Pending,

    /// <summary><c>running</c>: in flight; the part is busy and a busy indicator is expected.</summary>
    Running,

    /// <summary><c>success</c>: finished without an error.</summary>
    Success,

    /// <summary><c>error</c>: finished with an error; the error text is the body.</summary>
    Error,
}

/// <summary>
/// Which side of a <see cref="AiToolCall"/> is known. It mirrors the tool-part states of the
/// upstream AI elements (<c>input-available</c>, <c>output-available</c>, <c>output-error</c>) so a
/// consumer can map an AI SDK part one-to-one.
/// </summary>
public enum AiToolState
{
    /// <summary><c>input-available</c>: the call has its arguments but no result yet.</summary>
    InputAvailable,

    /// <summary><c>output-available</c>: the call returned a result.</summary>
    OutputAvailable,

    /// <summary><c>output-error</c>: the call failed.</summary>
    OutputError,
}

/// <summary>
/// One tool call an agent made, from input to output. It is the typed shape of a
/// <c>tool-*</c> part of an AI SDK message and the only parameter of <see cref="AiTool"/>.
/// </summary>
/// <param name="Name">The tool name the agent called, for example <c>run_command</c>.</param>
/// <param name="Title">The line shown on the trigger; derived from <see cref="Name"/> and the
/// status when it is <see langword="null"/>.</param>
/// <param name="Status">The lifecycle of the call; <see cref="AiPartStatus.Pending"/> by default.</param>
/// <param name="Input">The arguments of the call, shown in the input body when set.</param>
/// <param name="Output">The result of the call, shown in the output body when set.</param>
/// <param name="Error">The failure text, shown as a destructive error body when set.</param>
public sealed record AiToolCall(
    string Name,
    string? Title = null,
    AiPartStatus Status = AiPartStatus.Pending,
    string? Input = null,
    string? Output = null,
    string? Error = null)
{
    /// <summary>
    /// The side of the call that is known: <see cref="AiToolState.OutputError"/> when
    /// <see cref="Error"/> is set or <see cref="Status"/> is <see cref="AiPartStatus.Error"/>,
    /// <see cref="AiToolState.OutputAvailable"/> when <see cref="Output"/> is set, and
    /// <see cref="AiToolState.InputAvailable"/> otherwise.
    /// </summary>
    public AiToolState State =>
        !string.IsNullOrEmpty(Error) || Status == AiPartStatus.Error ? AiToolState.OutputError
        : !string.IsNullOrEmpty(Output) ? AiToolState.OutputAvailable
        : AiToolState.InputAvailable;
}

/// <summary>One link an agent used for a reply — the value shape of <see cref="AiSource"/> and
/// <see cref="AiSources"/>.</summary>
/// <param name="Url">The absolute or relative URL of the page.</param>
/// <param name="Title">The visible label; the host of <see cref="Url"/> when
/// <see langword="null"/> or empty.</param>
/// <param name="Description">An optional secondary line (a section, a snippet, a date).</param>
public sealed record AiSourceItem(string Url, string? Title = null, string? Description = null);

/// <summary>
/// One step of an <see cref="AiTask"/> or an <see cref="AiPlan"/>. A plan knows every step up
/// front (with pending ones), a task usually only reports the steps it has already taken.
/// </summary>
/// <param name="Title">What the step does, in the present tense while it runs.</param>
/// <param name="Status">The lifecycle of the step; <see cref="AiPartStatus.Pending"/> by default.</param>
/// <param name="Description">An optional detail shown next to the title (a duration, a file).</param>
public sealed record AiTaskStep(
    string Title,
    AiPartStatus Status = AiPartStatus.Pending,
    string? Description = null);

/// <summary>
/// Maps <see cref="AiPartStatus"/> and <see cref="AiToolState"/> onto the exact strings the AI
/// elements render into <c>data-*</c> attributes, and onto the <see cref="TraceStatus"/> a
/// <see cref="TraceLine"/> understands.
/// </summary>
public static class AiStatusNames
{
    /// <summary><see cref="AiPartStatus"/> → <c>data-status</c> (<c>pending</c>, <c>running</c>, <c>success</c>, <c>error</c>).</summary>
    /// <param name="status">The lifecycle value.</param>
    public static string ToDataValue(this AiPartStatus status) => status switch
    {
        AiPartStatus.Running => "running",
        AiPartStatus.Success => "success",
        AiPartStatus.Error => "error",
        _ => "pending",
    };

    /// <summary><see cref="AiToolState"/> → <c>data-state</c> (<c>input-available</c>, <c>output-available</c>, <c>output-error</c>).</summary>
    /// <param name="state">The tool-part state.</param>
    public static string ToDataValue(this AiToolState state) => state switch
    {
        AiToolState.OutputAvailable => "output-available",
        AiToolState.OutputError => "output-error",
        _ => "input-available",
    };

    /// <summary>True only for <see cref="AiPartStatus.Running"/>; the condition for <c>aria-busy</c>.</summary>
    /// <param name="status">The lifecycle value.</param>
    public static bool IsBusy(this AiPartStatus status) => status == AiPartStatus.Running;

    /// <summary>True only for <see cref="AiPartStatus.Running"/>; the condition for <c>aria-busy</c>.</summary>
    /// <param name="status">The lifecycle value, or <see langword="null"/> for a part without one.</param>
    public static bool IsBusy(this AiPartStatus? status) => status == AiPartStatus.Running;

    /// <summary>
    /// The <see cref="TraceStatus"/> a <c>TraceLine</c> should render for
    /// <paramref name="status"/>; <see langword="null"/> for <see cref="AiPartStatus.Success"/>
    /// (a finished line is neutral).
    /// </summary>
    /// <param name="status">The lifecycle value.</param>
    public static TraceStatus? ToTraceStatus(this AiPartStatus status) => status switch
    {
        AiPartStatus.Running => TraceStatus.Running,
        AiPartStatus.Error => TraceStatus.Error,
        AiPartStatus.Pending => TraceStatus.Pending,
        _ => null,
    };

    /// <summary>
    /// The <see cref="TraceStatus"/> a <c>TraceLine</c> should render for
    /// <paramref name="status"/>; <see langword="null"/> for <see cref="AiPartStatus.Success"/> and
    /// for a part without a status.
    /// </summary>
    /// <param name="status">The lifecycle value, or <see langword="null"/>.</param>
    public static TraceStatus? ToTraceStatus(this AiPartStatus? status) => status switch
    {
        AiPartStatus.Running => TraceStatus.Running,
        AiPartStatus.Error => TraceStatus.Error,
        AiPartStatus.Pending => TraceStatus.Pending,
        _ => null,
    };
}
