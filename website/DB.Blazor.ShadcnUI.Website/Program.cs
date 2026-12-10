using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

namespace DB.Blazor.ShadcnUI.Website;

/// <summary>
/// The standalone WebAssembly host for the documentation site. The pages live in the demo client
/// project and are compiled into this assembly (see the project file); this project only boots the
/// runtime, so the same docs can be published to GitHub Pages as static files.
/// </summary>
internal static class Program
{
    private static async Task Main(string[] args)
    {
        var builder = WebAssemblyHostBuilder.CreateDefault(args);
        builder.RootComponents.Add<App>("#app");
        builder.RootComponents.Add<HeadOutlet>("head::after");

        builder.Services.AddScoped<ToastService>();
        builder.Services.AddShadcnDialogs();

        await builder.Build().RunAsync();
    }
}
