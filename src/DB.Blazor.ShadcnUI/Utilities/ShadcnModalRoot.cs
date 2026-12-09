using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Shared open state of a modal root (dialog, alert dialog, sheet, drawer): controlled through
/// <c>Open</c>/<c>OpenChanged</c> (<c>@bind-Open</c>), uncontrolled with <c>DefaultOpen</c>.
/// </summary>
/// <remarks>
/// The controlled/uncontrolled state and the two-phase close live in <see cref="ShadcnOpenRoot"/>;
/// this type adds the title/description ids the modal ARIA wiring needs and the <see cref="Changed"/>
/// event the panel components subscribe to.
/// </remarks>
public abstract class ShadcnModalRoot : ShadcnOpenRoot
{
    /// <summary>
    /// Raised when the open/visible state changes. A panel rendered through a consumer's render
    /// fragment (nested dialogs, portals) subscribes so it re-renders when the root finishes its
    /// exit animation, even when the parent does not re-render that fragment.
    /// </summary>
    public event Action? Changed;

    /// <summary>The id of the title, used for <c>aria-labelledby</c>.</summary>
    public string TitleId { get; private set; } = string.Empty;

    /// <summary>The id of the description, used for <c>aria-describedby</c>.</summary>
    public string DescriptionId { get; private set; } = string.Empty;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();
        TitleId = $"{ElementId}-title";
        DescriptionId = $"{ElementId}-description";
    }

    /// <inheritdoc />
    protected override void OnStateChanged()
    {
        base.OnStateChanged();
        Changed?.Invoke();
    }
}
