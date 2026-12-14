using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Shared open state of a modal root (dialog, alert dialog, sheet, drawer): controlled through
/// <c>Open</c>/<c>OpenChanged</c> (<c>@bind-Open</c>), uncontrolled with <c>DefaultOpen</c>.
/// </summary>
/// <remarks>
/// The controlled/uncontrolled state and the two-phase close live in <see cref="ShadcnOpenRoot"/>;
/// this type adds the title/description ids the modal ARIA wiring needs, the registration of the
/// mounted parts behind <see cref="HasTitle"/>/<see cref="HasDescription"/>, and the notification
/// that lets the panel re-render once a part mounts or unmounts.
/// </remarks>
public abstract class ShadcnModalRoot : ShadcnOpenRoot
{
    private int _titleCount;
    private int _descriptionCount;
    private bool _disposed;

    /// <summary>
    /// Raised when the open/visible state changes, or when the set of mounted title/description
    /// parts changes. A panel rendered through a consumer's render fragment (nested dialogs,
    /// portals) subscribes so it re-renders when the root finishes its exit animation, even when the
    /// parent does not re-render that fragment.
    /// </summary>
    public event Action? Changed;

    /// <summary>The id of the title, used for <c>aria-labelledby</c>.</summary>
    public string TitleId { get; private set; } = string.Empty;

    /// <summary>The id of the description, used for <c>aria-describedby</c>.</summary>
    public string DescriptionId { get; private set; } = string.Empty;

    /// <summary>
    /// <see langword="true"/> while at least one title part is mounted. The panel renders
    /// <c>aria-labelledby</c> only then: an IDREF to an element that was never rendered is an
    /// <c>aria-valid-attr-value</c> failure and leaves the panel without an accessible name.
    /// </summary>
    public bool HasTitle => _titleCount > 0;

    /// <summary>
    /// <see langword="true"/> while at least one description part is mounted; the panel renders
    /// <c>aria-describedby</c> only then.
    /// </summary>
    public bool HasDescription => _descriptionCount > 0;

    /// <summary>
    /// Registers a mounted title part so the panel starts referencing <see cref="TitleId"/>. Called
    /// from the part's <c>OnInitialized</c>; the panel re-renders when the state flips.
    /// </summary>
    public void RegisterTitle()
    {
        if (_titleCount++ > 0)
        {
            return;
        }

        NotifyParts();
    }

    /// <summary>
    /// Registers a mounted description part so the panel starts referencing
    /// <see cref="DescriptionId"/>; the panel re-renders when the state flips.
    /// </summary>
    public void RegisterDescription()
    {
        if (_descriptionCount++ > 0)
        {
            return;
        }

        NotifyParts();
    }

    /// <summary>
    /// Unregisters a title part (called from its <c>Dispose</c>); the panel drops
    /// <c>aria-labelledby</c> together with the last mounted title.
    /// </summary>
    public void UnregisterTitle()
    {
        if (_titleCount == 0)
        {
            return;
        }

        if (--_titleCount == 0)
        {
            NotifyParts();
        }
    }

    /// <summary>
    /// Unregisters a description part (called from its <c>Dispose</c>); the panel drops
    /// <c>aria-describedby</c> together with the last mounted description.
    /// </summary>
    public void UnregisterDescription()
    {
        if (_descriptionCount == 0)
        {
            return;
        }

        if (--_descriptionCount == 0)
        {
            NotifyParts();
        }
    }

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

    /// <inheritdoc />
    public override void Dispose()
    {
        _disposed = true;
        base.Dispose();
    }

    /// <summary>
    /// Announces that the set of mounted parts changed. Only a flip of <see cref="HasTitle"/> or
    /// <see cref="HasDescription"/> calls this, so a repeated registration of a part that is already
    /// present cannot loop.
    /// </summary>
    private void NotifyParts()
    {
        Changed?.Invoke();

        if (_disposed)
        {
            return;
        }

        try
        {
            // The panel is a child of this root, so a root render is what reaches its markup: the
            // cascading value is fixed, and only a parent render re-runs the content component.
            StateHasChanged();
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            // The renderer already tore this tree down (a part disposed after the panel was
            // removed): there is nothing left to re-render.
        }
    }
}
