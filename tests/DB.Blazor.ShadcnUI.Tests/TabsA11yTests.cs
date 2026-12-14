using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the two Tabs accessibility contracts that the earlier markup could not satisfy:
/// <list type="bullet">
/// <item>
/// the close affordance is a real <c>&lt;button&gt;</c> that is neither nested in the
/// <c>role="tab"</c> button (a nested interactive control) nor a child of the tablist (which may
/// contain tabs only), and
/// </item>
/// <item>
/// a tab's <c>aria-controls</c> never points at a panel that is not in the document: a lazy panel
/// that has not been visited yet is not rendered, so its trigger omits the attribute until the
/// panel mounts.
/// </item>
/// </list>
/// <see cref="TabsP2Tests"/> keeps the close/reorder/overflow/lazy behaviour and
/// <see cref="LayoutNavigationTests"/> the roving-focus and controlled/uncontrolled contract.
/// </summary>
public class TabsA11yTests : BunitContext
{
    public TabsA11yTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void CloseControlIsAButtonOutsideTheTabAndOutsideTheTablist()
    {
        var cut = RenderTabs(closable: true);

        var close = cut.FindAll("[data-slot='tabs-close']")[0];
        Assert.Equal("BUTTON", close.TagName);
        Assert.Null(close.GetAttribute("role"));
        Assert.Equal("Close one", close.GetAttribute("aria-label"));

        // Not a descendant of the tab button...
        Assert.Empty(cut.FindAll("[data-slot='tabs-trigger'] [data-slot='tabs-close']"));

        // ...and not a child of the tablist either: ARIA allows tabs only there.
        Assert.Empty(cut.FindAll("[data-slot='tabs-list'] [data-slot='tabs-close']"));
        Assert.Equal("tablist", cut.Find("[data-slot='tabs-list']").GetAttribute("role"));

        // One cell per tab, in the same display order, so a control lines up with its tab.
        Assert.Equal(
            cut.FindAll("[data-slot='tabs-trigger']").Select(trigger => trigger.GetAttribute("data-order")),
            cut.FindAll("[data-slot='tabs-close-cell']").Select(cell => cell.GetAttribute("data-order")));
    }

    [Fact]
    public void EveryTablistChildIsATab()
    {
        var cut = RenderTabs(closable: true);

        var children = cut.Find("[data-slot='tabs-list']").Children;
        Assert.Equal(3, children.Length);
        Assert.All(children, child => Assert.Equal("tab", child.GetAttribute("role")));
    }

    [Fact]
    public void CloseControlInvokesTheCloseCallback()
    {
        TabsCloseEventArgs<string>? closed = null;
        var cut = RenderTabs(closable: true, configure: tabs => tabs.Add(tab => tab.Closed, args => closed = args));

        cut.FindAll("[data-slot='tabs-close']")[1].Click();

        Assert.NotNull(closed);
        Assert.Equal("two", closed!.Value);
        Assert.Equal(2, cut.FindAll("[data-slot='tabs-trigger']").Count);
        Assert.Equal(2, cut.FindAll("[data-slot='tabs-close']").Count);
        Assert.DoesNotContain("Two", cut.FindAll("[data-slot='tabs-trigger']").Select(trigger => trigger.TextContent));
    }

    [Fact]
    public void DeleteKeyStillClosesTheTab()
    {
        var cut = RenderTabs(closable: true);

        cut.FindAll("[data-slot='tabs-trigger']")[1].KeyDown(new KeyboardEventArgs { Key = "Delete" });

        Assert.Equal(2, cut.FindAll("[data-slot='tabs-trigger']").Count);
        Assert.DoesNotContain("Two", cut.FindAll("[data-slot='tabs-trigger']").Select(trigger => trigger.TextContent));
    }

    [Fact]
    public void EagerTabsPointAtTheirRenderedPanels()
    {
        var cut = RenderTabs();

        cut.WaitForAssertion(() =>
        {
            foreach (var trigger in cut.FindAll("[data-slot='tabs-trigger']"))
            {
                var controls = trigger.GetAttribute("aria-controls");
                Assert.False(string.IsNullOrEmpty(controls));
                Assert.Equal("tabs-content", cut.Find($"#{controls}").GetAttribute("data-slot"));
            }
        });
    }

    [Fact]
    public void LazyTabOmitsAriaControlsUntilItsPanelMounts()
    {
        var cut = RenderTabs(lazy: true);

        // The first panel is mounted because it is selected; the other two are not in the document.
        cut.WaitForAssertion(() => Assert.NotNull(cut.FindAll("[data-slot='tabs-trigger']")[0].GetAttribute("aria-controls")));
        Assert.Null(cut.FindAll("[data-slot='tabs-trigger']")[1].GetAttribute("aria-controls"));
        Assert.Null(cut.FindAll("[data-slot='tabs-trigger']")[2].GetAttribute("aria-controls"));

        cut.FindAll("[data-slot='tabs-trigger']")[1].Click();

        cut.WaitForAssertion(() =>
        {
            var controls = cut.FindAll("[data-slot='tabs-trigger']")[1].GetAttribute("aria-controls");
            Assert.False(string.IsNullOrEmpty(controls));
            Assert.Equal("tabs-content", cut.Find($"#{controls}").GetAttribute("data-slot"));
        });
    }

    [Fact]
    public void LazyKeepMountedPanelStaysReferenced()
    {
        var cut = RenderTabs(lazy: true, keepMounted: true);

        cut.FindAll("[data-slot='tabs-trigger']")[1].Click();
        cut.FindAll("[data-slot='tabs-trigger']")[0].Click();

        // The visited panel is still mounted (hidden), so both tabs keep a resolvable reference.
        cut.WaitForAssertion(() =>
        {
            foreach (var trigger in cut.FindAll("[data-slot='tabs-trigger']").Take(2))
            {
                var controls = trigger.GetAttribute("aria-controls");
                Assert.False(string.IsNullOrEmpty(controls));
                Assert.Equal("tabs-content", cut.Find($"#{controls}").GetAttribute("data-slot"));
            }
        });
    }

    [Fact]
    public void AriaLabelNamesAnIconOnlyTab()
    {
        var cut = RenderTabs(ariaLabelOfSecondTab: "Settings");

        var triggers = cut.FindAll("[data-slot='tabs-trigger']");
        Assert.Equal("Settings", triggers[1].GetAttribute("aria-label"));
        Assert.Null(triggers[0].GetAttribute("aria-label"));
    }

    [Fact]
    public void NoCloseControlIsRenderedWithoutTheCloseFeature()
    {
        var cut = RenderTabs();

        Assert.Empty(cut.FindAll("[data-slot='tabs-close']"));
        Assert.Empty(cut.FindAll("[data-slot='tabs-close-layer']"));
        Assert.Equal(3, cut.Find("[data-slot='tabs-list']").Children.Length);
    }

    private IRenderedComponent<Tabs<string>> RenderTabs(
        bool closable = false,
        bool lazy = false,
        bool keepMounted = false,
        string? ariaLabelOfSecondTab = null,
        Action<ComponentParameterCollectionBuilder<Tabs<string>>>? configure = null)
    {
        return Render<Tabs<string>>(parameters =>
        {
            parameters.Add(tab => tab.DefaultValue, "one");
            if (closable)
            {
                parameters.Add(tab => tab.Closable, true);
            }

            configure?.Invoke(parameters);

            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<TabsList>(0);
                builder.AddAttribute(1, "ChildContent", Triggers(ariaLabelOfSecondTab));
                builder.CloseComponent();

                AddPanel(builder, 10, "one", "One", lazy, keepMounted);
                AddPanel(builder, 20, "two", "Two", lazy, keepMounted);
                AddPanel(builder, 30, "three", "Three", lazy, keepMounted);
            });
        });
    }

    private static RenderFragment Triggers(string? ariaLabelOfSecondTab) => builder =>
    {
        var labels = new[] { ("one", "One"), ("two", "Two"), ("three", "Three") };
        for (var index = 0; index < labels.Length; index++)
        {
            var (value, label) = labels[index];

            builder.OpenComponent<TabsTrigger<string>>(index * 10);
            builder.AddAttribute((index * 10) + 1, "Value", value);
            if (index == 1 && ariaLabelOfSecondTab is not null)
            {
                builder.AddAttribute((index * 10) + 2, "AriaLabel", ariaLabelOfSecondTab);
            }

            builder.AddAttribute((index * 10) + 3, "ChildContent", (RenderFragment)(content => content.AddContent(0, label)));
            builder.CloseComponent();
        }
    };

    private static void AddPanel(
        RenderTreeBuilder builder,
        int sequence,
        string value,
        string label,
        bool lazy,
        bool keepMounted)
    {
        builder.OpenComponent<TabsContent<string>>(sequence);
        builder.AddAttribute(sequence + 1, "Value", value);
        builder.AddAttribute(sequence + 2, "Lazy", lazy);
        builder.AddAttribute(sequence + 3, "KeepMounted", keepMounted);
        builder.AddAttribute(sequence + 4, "ChildContent", (RenderFragment)(content => content.AddContent(0, label)));
        builder.CloseComponent();
    }
}
