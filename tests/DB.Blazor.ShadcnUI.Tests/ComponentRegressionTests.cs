using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Regressions for the defects found in the documentation audit: state that a re-render must not
/// reset, ARIA and markup corrections, and the small behavior fixes in the controls.
/// </summary>
public class ComponentRegressionTests : BunitContext
{
    public ComponentRegressionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void Tree_DoesNotReapplyTheSeedFlagsOnALaterRender()
    {
        var items = new List<TreeItem<string>>
        {
            new()
            {
                Id = "folder",
                Label = "Folder",
                IsExpanded = true,
                Children = [new TreeItem<string> { Id = "child", Label = "Child" }],
            },
        };

        var cut = Render<Tree<string>>(parameters => parameters.Add(tree => tree.Items, items));
        Assert.Single(cut.FindAll("[data-slot='tree-group']"));

        cut.Find("[data-tree-key='folder'] [data-slot='tree-item-toggle']").Click();
        Assert.Empty(cut.FindAll("[data-slot='tree-group']"));

        // A reload passes a fresh list instance with the same items: the collapsed state is the
        // user's now, and the seed must not re-open the folder.
        cut.Render(parameters => parameters.Add(tree => tree.Items, new List<TreeItem<string>>(items)));

        Assert.Empty(cut.FindAll("[data-slot='tree-group']"));
        Assert.Equal("false", cut.Find("[data-tree-key='folder']").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Tabs_FirstTriggerIsTabStopWhenNoTabIsSelected()
    {
        var cut = Render<Tabs<string>>(parameters => parameters
            .Add(tabs => tabs.Items, new[] { "one", "two" })
            .Add(tabs => tabs.ValueChanged, EventCallback.Factory.Create<string?>(this, _ => { })));

        var triggers = cut.FindAll("[role='tab']");
        Assert.Equal(2, triggers.Count);
        Assert.Equal("0", triggers[0].GetAttribute("tabindex"));
        Assert.Equal("-1", triggers[1].GetAttribute("tabindex"));
        Assert.Equal("false", triggers[0].GetAttribute("aria-selected"));
    }

    [Fact]
    public void InputOtp_AControlledNullClearsTheField()
    {
        string? value = "1234";
        var cut = Render<InputOTP>(parameters => parameters
            .Add(otp => otp.Length, 4)
            .Add(otp => otp.Value, value)
            .Add(otp => otp.ValueChanged, EventCallback.Factory.Create<string?>(this, next => value = next)));

        cut.Render(parameters => parameters
            .Add(otp => otp.Length, 4)
            .Add(otp => otp.Value, (string?)null)
            .Add(otp => otp.ValueChanged, EventCallback.Factory.Create<string?>(this, next => value = next)));

        Assert.Equal(string.Empty, cut.Instance.Current);
        Assert.All(cut.FindAll("[data-slot='input-otp-slot']"), slot => Assert.Empty(slot.TextContent.Trim()));
    }

    [Fact]
    public void DurationPicker_WithoutDaysShowsTotalHours()
    {
        var cut = Render<DurationPicker>(parameters => parameters
            .Add(picker => picker.Value, TimeSpan.FromHours(30))
            .Add(picker => picker.ShowDays, false)
            .Add(picker => picker.Inline, true));

        var hours = cut.Find("[data-slot='duration-picker-field-input'][data-unit='hours']");
        Assert.Equal("30", hours.GetAttribute("value"));
        Assert.Equal("30", hours.GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void Progress_DoesNotRepeatTheRootStyleOnTheIndicator()
    {
        var cut = Render<Progress>(parameters => parameters
            .Add(progress => progress.Value, 40d)
            .Add(progress => progress.Style, "width: 50%"));

        var root = cut.Find("[data-slot='progress']");
        Assert.Contains("width: 50%", root.GetAttribute("style"));

        var indicator = cut.Find("[data-slot='progress-indicator']");
        Assert.DoesNotContain("width: 50%", indicator.GetAttribute("style"));
        Assert.Contains("translateX(-60%)", indicator.GetAttribute("style"));
    }

    [Fact]
    public void Markdown_RejectsAnEntityEncodedJavascriptUrl()
    {
        var cut = Render<Markdown>(parameters => parameters
            .Add(markdown => markdown.Content, "<a href=\"java&#x73;cript:alert(1)\">click</a>")
            .Add(markdown => markdown.AllowHtml, true)
            .Add(markdown => markdown.Sanitize, true));

        Assert.Single(cut.FindAll("a[rel='noopener']"));
        Assert.DoesNotContain("javascript", cut.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("click", cut.Markup);
    }

    [Fact]
    public void CompareSlider_ShowsTheBeforeLayerOnTheLabelSide()
    {
        var cut = Render<CompareSlider>(parameters => parameters
            .Add(slider => slider.SrcBefore, "/before.png")
            .Add(slider => slider.SrcAfter, "/after.png")
            .Add(slider => slider.Value, 50d));

        var before = cut.Find("[data-slot='compare-slider-before']");
        var after = cut.Find("[data-slot='compare-slider-after']");

        // Before is the left half (its label sits top-left); after is the right half.
        Assert.Contains("inset(0 50% 0 0)", before.GetAttribute("style"));
        Assert.Contains("inset(0 0 0 50%)", after.GetAttribute("style"));
    }

    [Fact]
    public void PaginationLink_WithOnlyAClickHandlerRendersAFocusableButton()
    {
        var clicked = 0;
        var cut = Render<PaginationLink>(parameters => parameters
            .Add(link => link.OnClick, EventCallback.Factory.Create<MouseEventArgs>(this, _ => clicked++))
            .AddChildContent("Next"));

        var control = cut.Find("button[data-slot='pagination-link']");
        control.Click();

        Assert.Equal(1, clicked);
        Assert.Equal("button", control.GetAttribute("type"));
    }

    [Fact]
    public void ItemSeparator_ForwardsStyleAndAttributes()
    {
        var cut = Render<Item>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<ItemSeparator>(0);
            builder.AddAttribute(1, "Style", "margin: 1rem 0");
            builder.AddAttribute(2, "aria-hidden", "true");
            builder.CloseComponent();
        }));

        var separator = cut.Find("[data-slot='item-separator']");
        Assert.Contains("margin: 1rem 0", separator.GetAttribute("style"));
        Assert.Equal("true", separator.GetAttribute("aria-hidden"));
    }

    [Fact]
    public void CollapsibleTrigger_ExposesTheDisabledState()
    {
        var cut = Render<Collapsible>(parameters => parameters
            .Add(collapsible => collapsible.Disabled, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<CollapsibleTrigger>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Advanced")));
                builder.CloseComponent();
            }));

        var trigger = cut.Find("[data-slot='collapsible-trigger']");
        Assert.Equal("true", trigger.GetAttribute("data-disabled"));
        Assert.Equal("true", trigger.GetAttribute("data-a11y-disabled"));
    }

    [Fact]
    public void ChartTooltip_KeepsFractionalValues()
    {
        var payload = new ChartTooltipPayload("Rate", [new ChartTooltipItem("rate", "Rate", 0.034, "red")]);
        var cut = Render<ChartTooltipContent>(parameters => parameters
            .Add(tooltip => tooltip.Active, true)
            .Add(tooltip => tooltip.Payload, payload));

        Assert.Contains("0.034", cut.Markup);
    }
}
