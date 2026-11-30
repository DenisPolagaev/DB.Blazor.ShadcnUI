using System.Text;
using DB.Blazor.ShadcnUI;

namespace DB.Blazor.ShadcnUI.Demo.Client.Create;

/// <summary>
/// Generates the real Blazor snippets the "Get Code" dialog offers: the document root
/// (<c>App.razor</c>, <c>index.html</c> or the MAUI <c>MainPage.xaml</c> plus its hosted page) and a
/// usage snippet wiring <see cref="DB.Blazor.ShadcnUI.Components.IconLibraryProvider"/>.
/// </summary>
public static class CreateSnippets
{
    /// <summary>The usage snippet: the preset root classes and the icon library provider.</summary>
    public static string Usage(CreateState state)
    {
        var builder = new StringBuilder();
        builder.AppendLine("@* The preset root classes carry the style, base color, font and RTL mode. *@");
        builder.Append("<div class=\"").Append(state.StyleClass).Append(' ').Append(state.BaseColorClass).Append(" font-sans\"");
        if (state.Rtl)
        {
            builder.Append(" dir=\"rtl\"");
        }

        builder.AppendLine(">");
        builder.Append("    <IconLibraryProvider Library=\"ShadcnIconLibrary.")
            .Append(CreateOptions.ToIconLibrary(state.IconLibrary))
            .AppendLine("\">");
        builder.AppendLine("        @Body");
        builder.AppendLine("    </IconLibraryProvider>");
        builder.AppendLine("</div>");
        return builder.ToString();
    }

    /// <summary>The snippet for <paramref name="template"/>.</summary>
    public static string ForTemplate(
        CreateState state,
        string? template,
        string css,
        IReadOnlyList<CreateFontOption>? fonts)
    {
        var value = CreateTemplates.IsKnown(template) ? template : CreateTemplates.BlazorServer;
        return value switch
        {
            CreateTemplates.BlazorWebAssembly => IndexHtml(state, css, fonts),
            CreateTemplates.MauiBlazor => MauiMainPage(state, css, fonts),
            _ => AppRazor(state, css, fonts),
        };
    }

    /// <summary>The file name of the snippet <see cref="ForTemplate"/> returns.</summary>
    public static string FileNameFor(string? template) => template switch
    {
        CreateTemplates.BlazorWebAssembly => "wwwroot/index.html",
        CreateTemplates.MauiBlazor => "MainPage.xaml + wwwroot/index.html",
        _ => "Components/App.razor",
    };

    /// <summary>A Google Fonts stylesheet URL for the selected families.</summary>
    public static string GoogleFontsLink(
        CreateState state,
        IReadOnlyList<CreateFontOption>? fonts)
    {
        var catalog = fonts is { Count: > 0 } ? fonts : CreateOptions.Fonts;
        var families = new List<(string Family, IReadOnlyList<string> Weights)>();
        AddFamily(families, CreateOptions.FindFont(catalog, state.Font));
        if (!string.Equals(state.FontHeading, "inherit", StringComparison.Ordinal))
        {
            AddFamily(families, CreateOptions.FindFont(catalog, state.FontHeading));
        }

        AddFamily(families, CreateOptions.FindFont(catalog, "geist-mono"));

        var query = string.Join("&family=", families.Select(entry =>
            entry.Family.Replace(" ", "+", StringComparison.Ordinal) + ":wght@"
            + string.Join(';', entry.Weights)));
        return "https://fonts.googleapis.com/css2?family=" + query + "&display=swap";

        static void AddFamily(List<(string Family, IReadOnlyList<string> Weights)> families, CreateFontOption? font)
        {
            if (font is null)
            {
                return;
            }

            var name = font.GoogleFamily ?? font.Title;
            if (families.Any(entry => string.Equals(entry.Family, name, StringComparison.Ordinal)))
            {
                return;
            }

            families.Add((name, font.Weight is { Count: > 0 } weight ? weight : ["400", "500", "600", "700"]));
        }
    }

    private static string AppRazor(CreateState state, string css, IReadOnlyList<CreateFontOption>? fonts)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"@* Components/App.razor - preset {state.Preset} *@");
        builder.AppendLine("<!DOCTYPE html>");
        builder.Append("<html lang=\"en\" class=\"").Append(state.StyleClass).Append(' ').Append(state.BaseColorClass).Append(state.Rtl ? "\" dir=\"rtl\">" : "\">").AppendLine();
        builder.AppendLine("<head>");
        builder.AppendLine("    <meta charset=\"utf-8\" />");
        builder.AppendLine("    <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\" />");
        builder.AppendLine("    <base href=\"/\" />");
        builder.AppendLine("    <link rel=\"stylesheet\" href=\"_content/DB.Blazor.ShadcnUI/dp-shadcn.css\" />");
        builder.Append("    <link rel=\"stylesheet\" href=\"").Append(GoogleFontsLink(state, fonts)).AppendLine("\" />");
        builder.AppendLine("    <style>");
        builder.Append(Indent(css, 8));
        builder.AppendLine("    </style>");
        builder.AppendLine("</head>");
        builder.AppendLine("<body class=\"bg-background text-foreground font-sans\">");
        builder.AppendLine("    <Routes @rendermode=\"InteractiveServer\" />");
        builder.AppendLine("    <script src=\"_framework/blazor.web.js\"></script>");
        builder.AppendLine("</body>");
        builder.AppendLine("</html>");
        return builder.ToString();
    }

    private static string IndexHtml(CreateState state, string css, IReadOnlyList<CreateFontOption>? fonts)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"<!-- wwwroot/index.html - preset {state.Preset} -->");
        builder.AppendLine("<!DOCTYPE html>");
        builder.Append("<html lang=\"en\" class=\"").Append(state.StyleClass).Append(' ').Append(state.BaseColorClass).Append(state.Rtl ? "\" dir=\"rtl\">" : "\">").AppendLine();
        builder.AppendLine("<head>");
        builder.AppendLine("    <meta charset=\"utf-8\" />");
        builder.AppendLine("    <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\" />");
        builder.AppendLine("    <base href=\"/\" />");
        builder.AppendLine("    <link rel=\"stylesheet\" href=\"_content/DB.Blazor.ShadcnUI/dp-shadcn.css\" />");
        builder.Append("    <link rel=\"stylesheet\" href=\"").Append(GoogleFontsLink(state, fonts)).AppendLine("\" />");
        builder.AppendLine("    <style>");
        builder.Append(Indent(css, 8));
        builder.AppendLine("    </style>");
        builder.AppendLine("</head>");
        builder.AppendLine("<body class=\"bg-background text-foreground font-sans\">");
        builder.AppendLine("    <div id=\"app\">");
        builder.AppendLine("        <Routes />");
        builder.AppendLine("    </div>");
        builder.AppendLine("    <script src=\"_framework/blazor.webassembly.js\"></script>");
        builder.AppendLine("</body>");
        builder.AppendLine("</html>");
        return builder.ToString();
    }

    private static string MauiMainPage(CreateState state, string css, IReadOnlyList<CreateFontOption>? fonts)
    {
        var builder = new StringBuilder();
        builder.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\" ?>");
        builder.AppendLine($"<!-- MainPage.xaml - preset {state.Preset} -->");
        builder.AppendLine("<ContentPage xmlns=\"http://schemas.microsoft.com/dotnet/2021/maui\"");
        builder.AppendLine("             xmlns:x=\"http://schemas.microsoft.com/winfx/2009/xaml\"");
        builder.AppendLine("             xmlns:local=\"clr-namespace:MyApp\"");
        builder.AppendLine("             x:Class=\"MyApp.MainPage\">");
        builder.AppendLine("    <BlazorWebView HostPage=\"wwwroot/index.html\">");
        builder.AppendLine("        <BlazorWebView.RootComponents>");
        builder.AppendLine("            <RootComponent Selector=\"#app\" ComponentType=\"{x:Type local:Routes}\" />");
        builder.AppendLine("        </BlazorWebView.RootComponents>");
        builder.AppendLine("    </BlazorWebView>");
        builder.AppendLine("</ContentPage>");
        builder.AppendLine();
        builder.AppendLine($"<!-- wwwroot/index.html - preset {state.Preset} -->");
        builder.AppendLine("<!DOCTYPE html>");
        builder.Append("<html lang=\"en\" class=\"").Append(state.StyleClass).Append(' ').Append(state.BaseColorClass).Append(state.Rtl ? "\" dir=\"rtl\">" : "\">").AppendLine();
        builder.AppendLine("<head>");
        builder.AppendLine("    <meta charset=\"utf-8\" />");
        builder.AppendLine("    <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\" />");
        builder.AppendLine("    <base href=\"/\" />");
        builder.AppendLine("    <link rel=\"stylesheet\" href=\"_content/DB.Blazor.ShadcnUI/dp-shadcn.css\" />");
        builder.Append("    <link rel=\"stylesheet\" href=\"").Append(GoogleFontsLink(state, fonts)).AppendLine("\" />");
        builder.AppendLine("    <style>");
        builder.Append(Indent(css, 8));
        builder.AppendLine("    </style>");
        builder.AppendLine("</head>");
        builder.AppendLine("<body class=\"bg-background text-foreground font-sans\">");
        builder.AppendLine("    <div id=\"app\">");
        builder.AppendLine("        <Routes />");
        builder.AppendLine("    </div>");
        builder.AppendLine("    <script src=\"_framework/blazor.webview.js\"></script>");
        builder.AppendLine("</body>");
        builder.AppendLine("</html>");
        return builder.ToString();
    }

    private static string Indent(string text, int spaces)
    {
        var pad = new string(' ', spaces);
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var builder = new StringBuilder();
        foreach (var line in lines)
        {
            if (line.Length == 0)
            {
                builder.AppendLine();
                continue;
            }

            builder.Append(pad).AppendLine(line);
        }

        return builder.ToString();
    }
}

