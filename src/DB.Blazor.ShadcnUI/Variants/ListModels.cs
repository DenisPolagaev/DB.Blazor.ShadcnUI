using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>One entry of the data-driven <see cref="Breadcrumb.Items"/> list.</summary>
/// <param name="Label">Visible text of the entry (used by the default template).</param>
/// <param name="Href">Optional link target; the last entry is usually rendered as the current page.</param>
/// <param name="IsCurrent">Marks the entry as the current page (<c>aria-current="page"</c>).</param>
public sealed record BreadcrumbEntry(string Label, string? Href = null, bool IsCurrent = false)
{
    /// <summary>Optional icon rendered before the label by the default template.</summary>
    public RenderFragment? Icon { get; init; }

    /// <summary>Optional access key/anchor used for <c>@key</c>; defaults to the label.</summary>
    public string? Key { get; init; }
}

/// <summary>One entry of the data-driven <see cref="Pagination.Items"/> list.</summary>
/// <param name="Label">Visible label (a page number, arrow, or ellipsis).</param>
/// <param name="Href">Optional link target.</param>
/// <param name="IsActive">Marks the current page.</param>
/// <param name="Disabled">Disables the entry.</param>
/// <param name="Page">Page number reported to <see cref="Pagination.PageChanged"/> when clicked.</param>
public sealed record PaginationEntry(
    string Label,
    string? Href = null,
    bool IsActive = false,
    bool Disabled = false,
    int? Page = null)
{
    /// <summary>Optional custom key used for <c>@key</c>; defaults to the label and page.</summary>
    public string? Key { get; init; }
}

/// <summary>One step of the data-driven <see cref="Stepper.Items"/> list.</summary>
public sealed class StepperStepDefinition
{
    /// <summary>The step title.</summary>
    public string? Title { get; init; }

    /// <summary>A line under the title.</summary>
    public string? Description { get; init; }

    /// <summary>Shows the optional hint.</summary>
    public bool Optional { get; init; }

    /// <summary>Disables the step.</summary>
    public bool Disabled { get; init; }

    /// <summary>Marks the step completed.</summary>
    public bool Completed { get; init; }

    /// <summary>Marks the step as failed.</summary>
    public bool Error { get; init; }

    /// <summary>Optional key used for <c>@key</c>; defaults to the title and index.</summary>
    public string? Key { get; init; }

    /// <summary>Optional custom content rendered inside the step trigger.</summary>
    public RenderFragment? Content { get; init; }
}

/// <summary>One entry of the data-driven <see cref="Command.Items"/> list.</summary>
public sealed class CommandEntry
{
    /// <summary>The value used for filtering/selection; also the default label.</summary>
    public string? Value { get; init; }

    /// <summary>The visible label; defaults to <see cref="Value"/>.</summary>
    public string? Label { get; init; }

    /// <summary>Extra search terms (cmdk <c>keywords</c>).</summary>
    public string? Keywords { get; init; }

    /// <summary>The group heading this entry is rendered under; adjacent entries with the same group share a <c>CommandGroup</c>.</summary>
    public string? Group { get; init; }

    /// <summary>Optional keyboard shortcut shown on the trailing side.</summary>
    public string? Shortcut { get; init; }

    /// <summary>Disables the item.</summary>
    public bool Disabled { get; init; }

    /// <summary>Optional callback run when the entry is selected.</summary>
    public Func<CommandEntry, Task>? OnSelect { get; init; }

    /// <summary>Optional key used for <c>@key</c>; defaults to the value and index.</summary>
    public string? Key { get; init; }
}

/// <summary>One entry of the data-driven <see cref="SidebarMenu.Items"/> and <see cref="SidebarMenuSub.Items"/> lists.</summary>
public sealed class SidebarMenuEntry
{
    /// <summary>The visible label.</summary>
    public string Label { get; init; } = string.Empty;

    /// <summary>Optional link target; when omitted the item renders as a button.</summary>
    public string? Href { get; init; }

    /// <summary>Optional icon rendered before the label.</summary>
    public RenderFragment? Icon { get; init; }

    /// <summary>Marks the item active.</summary>
    public bool IsActive { get; init; }

    /// <summary>Disables the item.</summary>
    public bool Disabled { get; init; }

    /// <summary>Tooltip text shown while the sidebar is collapsed to icons.</summary>
    public string? Tooltip { get; init; }

    /// <summary>Optional trailing badge text.</summary>
    public string? Badge { get; init; }

    /// <summary>Optional click handler.</summary>
    public Func<Task>? OnClick { get; init; }

    /// <summary>Nested sub-items rendered in a <see cref="SidebarMenuSub"/>.</summary>
    public IReadOnlyList<SidebarMenuEntry>? Children { get; init; }

    /// <summary>Optional key used for <c>@key</c>; defaults to the label and index.</summary>
    public string? Key { get; init; }
}
