using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Moves a trigger wrapper's ARIA state onto the control the consumer rendered as its
/// <c>ChildContent</c>, through <c>dp-trigger.js</c>.
/// </summary>
/// <remarks>
/// <para>
/// Every trigger is a renderless wrapper (<c>&lt;span class="contents"&gt;</c>): React's <c>asChild</c>
/// clones the child and merges its props, which a static render tree cannot do. The wrapper keeps
/// the state in the server markup (so it is correct before the first interop call), and this helper
/// hands the wrapper to the module, which copies the state onto the first focusable descendant and
/// keeps the copy in sync through a <c>MutationObserver</c>.
/// </para>
/// <para>
/// The calls are best-effort: a prerendered page, a disconnected circuit or a JS runtime without
/// the module leaves the wrapper markup intact, so the failure is swallowed exactly like every other
/// module call in the library.
/// </para>
/// </remarks>
internal static class TriggerA11y
{
    /// <summary>The adoption module; it is not part of the overlay entry point.</summary>
    public const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-trigger.js";

    /// <summary>Hands the trigger wrapper to the module.</summary>
    /// <param name="js">The scoped (Server) or singleton (WebAssembly) JS runtime.</param>
    /// <param name="host">The wrapper element of the trigger.</param>
    /// <returns><see langword="true"/> when the module adopted the wrapper, so a later render need not retry.</returns>
    public static async ValueTask<bool> AdoptAsync(IJSRuntime js, ElementReference host)
    {
        try
        {
            var module = await ShadcnJs.ImportAsync(js, ModulePath);
            await ShadcnJs.InvokeVoidAsync(module, "adoptTrigger", host);
            return true;
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or InvalidOperationException or ObjectDisposedException)
        {
            return false;
        }
    }

    /// <summary>Disconnects the wrapper's observer before the trigger is disposed.</summary>
    /// <param name="js">The scoped (Server) or singleton (WebAssembly) JS runtime.</param>
    /// <param name="host">The wrapper element of the trigger.</param>
    public static async ValueTask ReleaseAsync(IJSRuntime js, ElementReference host)
    {
        try
        {
            var module = await ShadcnJs.ImportAsync(js, ModulePath);
            await ShadcnJs.InvokeVoidAsync(module, "releaseTrigger", host);
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or InvalidOperationException or ObjectDisposedException)
        {
            // The circuit is already gone; there is nothing left to disconnect from.
        }
    }

    /// <summary>
    /// The viewport rectangle of the adopted control as <c>[left, top, right, bottom]</c>, used to
    /// open a panel from the keyboard (a context menu has no pointer coordinates there).
    /// </summary>
    /// <param name="js">The scoped (Server) or singleton (WebAssembly) JS runtime.</param>
    /// <param name="host">The wrapper element of the trigger.</param>
    /// <returns>The rectangle, or <see langword="null"/> when the module cannot measure it.</returns>
    public static async ValueTask<double[]?> RectAsync(IJSRuntime js, ElementReference host)
    {
        try
        {
            var module = await ShadcnJs.ImportAsync(js, ModulePath);
            return await module.InvokeAsync<double[]>("triggerRect", host);
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or InvalidOperationException or ObjectDisposedException)
        {
            return null;
        }
    }
}
