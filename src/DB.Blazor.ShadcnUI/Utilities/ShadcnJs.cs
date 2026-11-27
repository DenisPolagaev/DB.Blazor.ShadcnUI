using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// The overlay/keyboard JS entry point. Modal behaviour, floating placement and menu keys live in
/// <c>wwwroot/dp-shadcn.js</c> (one ES module, no global namespace, no third-party runtime); the
/// pointer/scroll engines of the carousel, resizable panels and message scroller are their own
/// modules (<c>dp-carousel.js</c>, <c>dp-resizable.js</c>, <c>dp-message-scroller.js</c>).
/// </summary>
internal static class ShadcnJs
{
    /// <summary>Razor-class-library asset path; resolved against the host's base href.</summary>
    public const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-shadcn.js";

    public static ValueTask<IJSObjectReference> ImportAsync(IJSRuntime js) =>
        js.InvokeAsync<IJSObjectReference>("import", ModulePath);
}
