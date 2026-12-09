namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Presentation options of a programmatic tooltip opened through <see cref="TooltipService"/>.</summary>
public sealed record TooltipOptions
{
    /// <summary>Preferred side of the panel: <c>top</c> (the declarative default), <c>bottom</c>, <c>left</c> or <c>right</c>.</summary>
    public string Side { get; init; } = "top";

    /// <summary>Gap between the anchor and the panel, in pixels; 0 by default.</summary>
    public double SideOffset { get; init; }

    /// <summary>Renders the arrow on the panel; <see langword="true"/> by default.</summary>
    public bool Arrow { get; init; } = true;

    /// <summary>Accessible name of the panel; defaults to the shown content.</summary>
    public string? AriaLabel { get; init; }
}

/// <summary>One programmatic tooltip the <see cref="TooltipHost"/> renders.</summary>
/// <param name="TargetId">The id of the page element the tooltip is anchored to.</param>
/// <param name="Content">The tooltip text.</param>
/// <param name="Options">The presentation options.</param>
public sealed record TooltipRequest(string TargetId, string Content, TooltipOptions Options);

/// <summary>
/// Opens a tooltip from code, anchored to an existing element id. Register it scoped with
/// <c>AddShadcnTooltips()</c> and render <see cref="TooltipHost"/> once in the layout.
/// </summary>
/// <remarks>
/// <para>
/// Additive and opt-in: the declarative <see cref="Tooltip"/>/<see cref="TooltipContent"/> composition
/// is unchanged, and this service is only visible when the host is rendered.
/// </para>
/// <para>
/// The service owns a single current request (a tooltip is transient by nature): showing another
/// tooltip replaces the first. The host renders it as a controlled <see cref="Tooltip"/> with
/// <see cref="ShadcnFloatingRoot.AnchorId"/> pointing at <see cref="TooltipRequest.TargetId"/>.
/// </para>
/// </remarks>
public sealed class TooltipService
{
    /// <summary>Raised when the current request changes.</summary>
    public event Action? Changed;

    /// <summary>The tooltip currently shown, or <see langword="null"/>.</summary>
    public TooltipRequest? Current { get; private set; }

    /// <summary>Shows a tooltip anchored to <paramref name="targetId"/>.</summary>
    /// <param name="targetId">The id of the element the tooltip describes.</param>
    /// <param name="content">The tooltip text.</param>
    public Task ShowAsync(string targetId, string content) => ShowAsync(targetId, content, null);

    /// <summary>Shows a tooltip anchored to <paramref name="targetId"/> with explicit options.</summary>
    /// <param name="targetId">The id of the element the tooltip describes.</param>
    /// <param name="content">The tooltip text.</param>
    /// <param name="options">Optional side, offset, arrow and accessible name.</param>
    public Task ShowAsync(string targetId, string content, TooltipOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetId);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        Current = new TooltipRequest(targetId, content, options ?? new TooltipOptions());
        Notify();
        return Task.CompletedTask;
    }

    /// <summary>Hides the current tooltip, or only the one anchored to <paramref name="targetId"/>.</summary>
    /// <param name="targetId">The anchor to hide; <see langword="null"/> hides whatever is shown.</param>
    public Task HideAsync(string? targetId = null)
    {
        var current = Current;
        if (current is null || (targetId is not null && !string.Equals(current.TargetId, targetId, StringComparison.Ordinal)))
        {
            return Task.CompletedTask;
        }

        Current = null;
        Notify();
        return Task.CompletedTask;
    }

    /// <summary>Hides every programmatic tooltip (there is at most one, but this makes the intent explicit).</summary>
    public Task HideAllAsync()
    {
        if (Current is null)
        {
            return Task.CompletedTask;
        }

        Current = null;
        Notify();
        return Task.CompletedTask;
    }

    private void Notify() => Changed?.Invoke();
}
