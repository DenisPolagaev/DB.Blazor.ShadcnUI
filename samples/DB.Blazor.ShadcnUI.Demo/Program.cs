using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client;
using DB.Blazor.ShadcnUI.Demo.Components;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();

builder.Services.AddScoped<ToastService>();
builder.Services.AddShadcnDialogs();

// Component metrics and tracing (ASP.NET Core in .NET 10+): the meters below are the ones the
// rendering performance guidance points at - diff duration/size, parameter updates, event handling
// and circuit lifetime. Set OTEL_EXPORTER_OTLP_ENDPOINT (for example http://localhost:4317, the
// Aspire dashboard / an OTel collector) to ship them; without an endpoint the instruments are still
// created, so a profiler or a debugger can read them.
var otlpEndpoint = Uri.TryCreate(
    Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_ENDPOINT"), UriKind.Absolute, out var endpoint)
    ? endpoint
    : null;

builder.Services.ConfigureOpenTelemetryMeterProvider(meterProvider =>
{
    meterProvider.AddMeter("Microsoft.AspNetCore.Components");
    meterProvider.AddMeter("Microsoft.AspNetCore.Components.Lifecycle");
    meterProvider.AddMeter("Microsoft.AspNetCore.Components.Server.Circuits");

    if (otlpEndpoint is not null)
    {
        meterProvider.AddOtlpExporter(options => options.Endpoint = otlpEndpoint);
    }
});

builder.Services.ConfigureOpenTelemetryTracerProvider(tracerProvider =>
{
    tracerProvider.AddSource("Microsoft.AspNetCore.Components");
    tracerProvider.AddSource("Microsoft.AspNetCore.Components.Server.Circuits");

    if (otlpEndpoint is not null)
    {
        tracerProvider.AddOtlpExporter(options => options.Endpoint = otlpEndpoint);
    }
});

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
