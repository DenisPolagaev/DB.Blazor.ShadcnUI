using Bunit;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the examples the docs pages publish for the newly finished APIs: the Input currency props,
/// the <c>AiChat</c> runtime section of the AI family page and <c>ShowDataTable</c> on the polar
/// charts. Each test renders the docs page itself, so a broken example fails here instead of on the
/// site; the code behind each card is regenerated from the same card markup by
/// <c>npm run build:examples</c>, so the assertions stay on what the page renders.
/// </summary>
public class DocsExamplesTests : BunitContext
{
    public DocsExamplesTests()
    {
        // The pages bind their JS modules from OnAfterRender; none of the examples asserted here
        // needs an answer, so the loose runtime is enough.
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void InputPage_RendersTheCurrencyExamples()
    {
        var cut = Render<FormDocs>(parameters => parameters.Add(page => page.Slug, "input"));

        var titles = cut.FindAll("h3.docs-example-title").Select(title => title.TextContent.Trim()).ToList();
        Assert.Contains("Currency", titles);
        Assert.Contains("Currency Decimals", titles);

        // A USD field: the currency display is active, so the field asks for the decimal keypad and
        // renders the formatted amount while it is unfocused.
        var amount = cut.Find("#input-demo-currency");
        Assert.Equal("decimal", amount.GetAttribute("inputmode"));
        Assert.False(string.IsNullOrWhiteSpace(amount.GetAttribute("value")));

        // The foreign codes of the decimals example are live too: EUR with two digits and JPY with
        // none, both still plain, editable text fields.
        foreach (var id in new[] { "#input-demo-currency-eur", "#input-demo-currency-jpy" })
        {
            var field = cut.Find(id);
            Assert.Equal("decimal", field.GetAttribute("inputmode"));
            Assert.False(string.IsNullOrWhiteSpace(field.GetAttribute("value")));
        }
    }

    [Fact]
    public void AiPage_RendersTheRuntimeThread()
    {
        var cut = Render<AiFamilyDocs>(parameters => parameters.Add(page => page.Slug, "ai"));

        // The section, and the snippet of the runtime that implements the abstract core methods.
        Assert.Contains("id=\"runtime\"", cut.Markup);
        Assert.Contains("SubmitCoreAsync", cut.Markup);
        Assert.Contains("CancelCoreAsync", cut.Markup);
        Assert.Contains("RetryCoreAsync", cut.Markup);

        // <AiChat Runtime="_runtime" /> renders the built-in thread: the seeded person's turn, then
        // the assistant turn with its text bubble and its tool card.
        var thread = cut.Find("[data-slot='ai-chat-thread']");
        var messages = thread.QuerySelectorAll("[data-slot='message']");
        Assert.Collection(
            messages,
            user => Assert.Equal("user", user.GetAttribute("data-role")),
            assistant => Assert.Equal("assistant", assistant.GetAttribute("data-role")));

        Assert.Contains(
            "Which package managers are installed?",
            cut.FindAll("[data-slot='bubble-content']").Select(bubble => bubble.TextContent));

        var tool = cut.Find("[data-slot='ai-chat-thread'] [data-slot='ai-tool']");
        Assert.Equal("run_command", tool.GetAttribute("data-tool"));

        // The original tool/action preview stays: the standalone tool card and its actions are still
        // on the page outside the runtime thread.
        Assert.NotEmpty(cut.FindAll("[data-slot='ai-message-actions']"));
    }

    [Fact]
    public void ChartPage_RendersThePolarDataTables()
    {
        var cut = Render<ChartDocs>(parameters => parameters.Add(page => page.Slug, "chart"));

        var titles = cut.FindAll("h3.docs-example-title").Select(title => title.TextContent.Trim()).ToList();
        Assert.Contains("Data Table", titles);
        Assert.Contains("ShowDataTable", cut.Markup);

        // One table per polar example that opts in, with the same rows the SVG draws.
        var pie = cut.Find("[data-slot='chart-pie-data-table']");
        Assert.NotEmpty(pie.QuerySelectorAll("thead th"));
        Assert.NotEmpty(pie.QuerySelectorAll("tbody tr"));

        var radial = cut.Find("[data-slot='chart-radial-data-table']");
        Assert.NotEmpty(radial.QuerySelectorAll("thead th"));
        Assert.NotEmpty(radial.QuerySelectorAll("tbody tr"));

        // The other polar examples keep the default, so the parameter is what adds the table.
        Assert.Single(cut.FindAll("[data-slot='chart-pie-data-table']"));
        Assert.Single(cut.FindAll("[data-slot='chart-radial-data-table']"));
    }
}
