using Bunit;
using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The docs contract: every component page has an API family, every family member exists and is
/// documented, and the generated API Reference renders the parameters, events and XML summaries.
/// These tests keep the catalogue and the shipped assembly from drifting apart.
/// </summary>
public class DocsApiTests : BunitContext
{
    public DocsApiTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    /// <summary>Pages with no parameters by design (the CSS typography contract).</summary>
    private static readonly HashSet<string> PagesWithoutFamily = new(StringComparer.OrdinalIgnoreCase)
    {
        "typography",
    };

    /// <summary>
    /// Public components that are deliberately not a docs family of their own: the glyph wrappers
    /// behind <c>IconLibraryProvider</c>, the graph figures (their gallery documents them) and the
    /// theme provider/toggle that the theme-service page describes in prose.
    /// </summary>
    private static readonly string[] UnexposedByDesign =
    [
        "IconLibraryProvider", // documented as the `icons` family
        "ShadcnThemeProvider",
        "ThemeToggle",
        "ArrowDownIcon", "ArrowUpDownIcon", "CheckIcon", "ChevronDownIcon", "ChevronLeftIcon",
        "ChevronRightIcon", "ChevronUpIcon", "CircleCheckIcon", "CircleIcon", "CopyIcon", "InfoIcon",
        "LoaderIcon", "MinusIcon", "MoreHorizontalIcon", "OctagonXIcon", "PanelLeftIcon", "PlusIcon",
        "SearchIcon", "TriangleAlertIcon", "XIcon",
    ];

    [Fact]
    public void EveryCataloguePageHasAnApiFamily()
    {
        var missing = DocCatalog.Components
            .Where(entry => !PagesWithoutFamily.Contains(entry.Slug))
            .Where(entry => ComponentFamilies.Resolve(entry.Slug).Count == 0)
            .Select(entry => entry.Slug)
            .ToList();

        Assert.True(missing.Count == 0, $"Pages without an API family: {string.Join(", ", missing)}");
    }

    [Fact]
    public void EveryFamilyTypeExistsIsDocumentedAndHasASummary()
    {
        var failures = new List<string>();
        foreach (var entry in DocCatalog.Components)
        {
            foreach (var type in ComponentFamilies.Resolve(entry.Slug))
            {
                var api = ComponentApi.For(type);
                if (api.Summary is null)
                {
                    failures.Add($"{entry.Slug}: {api.DisplayName} has no XML <summary>");
                }

                foreach (var member in api.Parameters.Concat(api.Events).Concat(api.Properties))
                {
                    if (member.Summary is null)
                    {
                        failures.Add($"{entry.Slug}: {api.DisplayName}.{member.Name} has no XML <summary>");
                    }
                }

                foreach (var method in api.Methods)
                {
                    if (method.Summary is null)
                    {
                        failures.Add($"{entry.Slug}: {api.DisplayName}.{method.Name}() has no XML <summary>");
                    }
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void EveryComponentFamilyTypeIsAComponent()
    {
        var failures = DocCatalog.Components
            .SelectMany(entry => ComponentFamilies.Resolve(entry.Slug).Select(type => (entry.Slug, type)))
            .Where(pair => !typeof(IComponent).IsAssignableFrom(pair.type))
            // The theme service is the one family that documents a service rather than a component.
            .Where(pair => !(pair.Slug == "theme-service" && pair.type == typeof(IShadcnThemeService)))
            .Select(pair => $"{pair.Slug}: {pair.type.Name}")
            .ToList();

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void EveryPublicComponentIsReachableFromADocsPage()
    {
        var documented = DocCatalog.Components
            .SelectMany(entry => ComponentFamilies.Resolve(entry.Slug))
            .Select(type => type.Name)
            .ToHashSet(StringComparer.Ordinal);

        var unreachable = typeof(ShadcnComponent).Assembly
            .GetExportedTypes()
            .Where(type => !type.IsAbstract && !type.IsGenericTypeDefinition)
            .Where(type => typeof(IComponent).IsAssignableFrom(type))
            .Select(type => type.Name)
            .Where(name => !documented.Contains(name))
            .Where(name => !UnexposedByDesign.Contains(name))
            .Where(name => !name.StartsWith("Graph", StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        Assert.True(unreachable.Count == 0, $"Components without a docs family: {string.Join(", ", unreachable)}");
    }

    [Fact]
    public void ApiReference_RendersParametersEventsAndSummaries()
    {
        var cut = Render<ApiReference>(parameters => parameters.Add(component => component.Slug, "rating"));

        Assert.Contains("id=\"api-reference\"", cut.Markup);
        Assert.Contains("id=\"a11y-heading\"", cut.Markup);
        Assert.Contains("id=\"anatomy\"", cut.Markup);
        Assert.Contains("AllowClear", cut.Markup);
        Assert.Contains("EventCallback&lt;double&gt;", cut.Markup);
        Assert.Contains("Clicking the current value clears it", cut.Markup);
        Assert.Contains("Design notes and deviations", cut.Markup);

        var table = cut.FindAll("table.docs-api-table");
        Assert.NotEmpty(table);
    }

    [Fact]
    public void ApiReference_RendersKeyboardForADialog()
    {
        var cut = Render<ApiReference>(parameters => parameters.Add(component => component.Slug, "dialog"));

        Assert.Contains("id=\"keyboard\"", cut.Markup);
        Assert.Contains("Escape", cut.Markup);
        Assert.Contains("id=\"a11y-guidance\"", cut.Markup);
    }

    [Fact]
    public void ApiReference_RendersNothingForAnUnknownSlug()
    {
        var cut = Render<ApiReference>(parameters => parameters.Add(component => component.Slug, "not-a-component"));

        Assert.DoesNotContain("api-reference", cut.Markup);
    }

    [Fact]
    public void FriendlyName_MatchesTheRazorSurface()
    {
        Assert.Equal("string", ComponentApi.FriendlyName(typeof(string)));
        Assert.Equal("int?", ComponentApi.FriendlyName(typeof(int?)));
        Assert.Equal("EventCallback<double>", ComponentApi.FriendlyName(typeof(EventCallback<double>)));
        Assert.Equal("IReadOnlyList<Type>", ComponentApi.FriendlyName(typeof(IReadOnlyList<Type>)));
        Assert.Equal("int[]", ComponentApi.FriendlyName(typeof(int[])));
        Assert.Equal("TItem", ComponentApi.FriendlyName(typeof(Select<>).GetGenericArguments()[0]));
    }

    [Fact]
    public void GeneratedFamilies_ListTheRootComponentFirst()
    {
        foreach (var entry in DocCatalog.Components)
        {
            var family = ComponentFamilies.Resolve(entry.Slug);
            if (family.Count == 0)
            {
                continue;
            }

            var root = family[0].Name;
            var expected = entry.Name.Replace(" ", string.Empty, StringComparison.Ordinal);
            Assert.True(
                root.StartsWith(expected, StringComparison.OrdinalIgnoreCase)
                || expected.StartsWith(root.Replace("`1", string.Empty, StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase)
                || entry.Slug is "pdf-document" or "credit-card-input" or "theme-service" or "toast" or "icons" or "validation" or "sonner" or "ai",
                $"{entry.Slug}: root is {root}, expected {expected}");
        }
    }
}
