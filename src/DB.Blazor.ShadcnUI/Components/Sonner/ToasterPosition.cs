namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Where the <see cref="Toaster"/> stacks its toasts on screen.</summary>
public enum ToasterPosition
{
    /// <summary>Top-left corner.</summary>
    TopLeft,

    /// <summary>Top edge, horizontally centered.</summary>
    TopCenter,

    /// <summary>Top-right corner.</summary>
    TopRight,

    /// <summary>Bottom-left corner.</summary>
    BottomLeft,

    /// <summary>Bottom edge, horizontally centered.</summary>
    BottomCenter,

    /// <summary>Bottom-right corner (the default, matching Sonner).</summary>
    BottomRight,
}
