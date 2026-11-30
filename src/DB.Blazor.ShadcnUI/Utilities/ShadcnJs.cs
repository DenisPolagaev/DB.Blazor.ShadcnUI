using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// The overlay/keyboard JS entry point. Modal behaviour, floating placement and menu keys live in
/// <c>wwwroot/dp-shadcn.js</c> (one ES module, no global namespace, no third-party runtime); the
/// pointer/scroll engines of the carousel, resizable panels and message scroller are their own
/// modules (<c>dp-carousel.js</c>, <c>dp-resizable.js</c>, <c>dp-message-scroller.js</c>).
/// </summary>
/// <remarks>
/// <para>
/// Modules are imported once per <see cref="IJSRuntime"/> and path, not once per component
/// instance: an overlay/trigger/slider used to issue its own <c>import</c> interop call on first
/// render, which is a full round trip per instance on Blazor Server. The ASP.NET Core JS interop
/// performance guidance calls this out as an excessively fine-grained call.
/// </para>
/// <para>
/// <see cref="ConditionalWeakTable{TKey,TValue}"/> keys the cache by the runtime, so a circuit's
/// modules die with the circuit and the WebAssembly singleton keeps them for the app lifetime. The
/// table uses dependent handles, so the value referencing the runtime does not root it.
/// </para>
/// </remarks>
internal static class ShadcnJs
{
    /// <summary>Razor-class-library asset path; resolved against the host's base href.</summary>
    public const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-shadcn.js";

    private static readonly ConditionalWeakTable<IJSRuntime, ConcurrentDictionary<string, Task<IJSObjectReference>>> Modules = new();

    /// <summary>The shared module reference for <paramref name="modulePath"/>.</summary>
    /// <param name="js">The scoped (Server) or singleton (WebAssembly) JS runtime.</param>
    /// <param name="modulePath">The module to import, <see cref="ModulePath"/> by default.</param>
    public static async ValueTask<IJSObjectReference> ImportAsync(IJSRuntime js, string? modulePath = null)
    {
        var path = modulePath ?? ModulePath;
        var cache = Modules.GetValue(
            js,
            static _ => new ConcurrentDictionary<string, Task<IJSObjectReference>>(StringComparer.Ordinal));

        var import = cache.GetOrAdd(
            path,
            static (key, runtime) => runtime.InvokeAsync<IJSObjectReference>("import", key).AsTask(),
            js);

        try
        {
            return await import.ConfigureAwait(false);
        }
        catch
        {
            // A failed import (prerender, disconnected circuit) must not poison the cache.
            cache.TryRemove(path, out _);
            throw;
        }
    }

    /// <summary>
    /// Invokes a module function, using the synchronous WebAssembly path when the runtime provides
    /// one. On WebAssembly <c>IJSInProcessObjectReference.InvokeVoid</c> skips the async state
    /// machine and the <see cref="Task"/> allocation; on Server the call falls back to the
    /// asynchronous interop path.
    /// </summary>
    /// <param name="module">The imported module.</param>
    /// <param name="identifier">The exported function name.</param>
    /// <param name="args">The serialized arguments.</param>
    public static ValueTask InvokeVoidAsync(IJSObjectReference module, string identifier, params object?[] args)
    {
        if (module is IJSInProcessObjectReference inProcess)
        {
            inProcess.InvokeVoid(identifier, args);
            return default;
        }

        return module.InvokeVoidAsync(identifier, args);
    }
}
