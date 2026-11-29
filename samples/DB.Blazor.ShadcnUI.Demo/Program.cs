using DB.Blazor.ShadcnUI.Demo.Client;
using DB.Blazor.ShadcnUI.Demo.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();

builder.Services.AddScoped<DB.Blazor.ShadcnUI.Components.ToastService>();

var app = builder.Build();

app.UseAntiforgery();
app.MapStaticAssets();

// The typeset docs panel and the installation prompt point at the raw stylesheet. It is read from
// its source (the same file docs.css imports) so the copy can never drift from the bundle.
app.MapGet("/typeset.css", (IWebHostEnvironment environment) =>
{
    var path = Path.Combine(environment.ContentRootPath, "styles", "typeset.css");
    return File.Exists(path)
        ? Results.File(path, "text/css; charset=utf-8")
        : Results.NotFound();
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(ClientAssemblyMarker).Assembly);

app.Run();
