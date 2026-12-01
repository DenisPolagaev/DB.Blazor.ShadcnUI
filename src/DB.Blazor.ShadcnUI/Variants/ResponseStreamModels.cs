namespace DB.Blazor.ShadcnUI.Components;

/// <summary>How a <see cref="ResponseStream"/> reveals the text.</summary>
public enum StreamMode
{
    /// <summary>Characters appear one chunk at a time, like a typewriter.</summary>
    Typing,

    /// <summary>Words fade in as the reveal reaches them.</summary>
    Fade,

    /// <summary>Words slide up and fade in as the reveal reaches them.</summary>
    Slide,
}
