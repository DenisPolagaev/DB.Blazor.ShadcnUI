using System.Linq.Expressions;
using AngleSharp.Dom;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>Cascader</c> contract: columns and drill-down, breadcrumb jumps, search +
/// highlighting, single/multiple values, tags, clearing, async levels, keyboard navigation,
/// form notification and the public option model.
/// </summary>
public class CascaderTests : BunitContext
{
    public CascaderTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        ShadcnLocalizer.UseEnglish();
    }

    private static IReadOnlyList<CascaderOption<string>> Options() =>
    [
        new CascaderOption
        {
            Id = "asia",
            Label = "Asia",
            Value = "asia",
            Children =
            [
                new CascaderOption
                {
                    Id = "japan",
                    Label = "Japan",
                    Value = "japan",
                    Children =
                    [
                        new CascaderOption { Id = "tokyo", Label = "Tokyo", Value = "tokyo" },
                        new CascaderOption { Id = "osaka", Label = "Osaka", Value = "osaka" },
                    ],
                },
                new CascaderOption { Id = "china", Label = "China", Value = "china" },
            ],
        },
        new CascaderOption
        {
            Id = "europe",
            Label = "Europe",
            Value = "europe",
            Children =
            [
                new CascaderOption { Id = "france", Label = "France", Value = "france" },
                new CascaderOption { Id = "spain", Label = "Spain", Value = "spain" },
            ],
        },
    ];

    private IRenderedComponent<Cascader<string>> RenderCascader(
        Action<ComponentParameterCollectionBuilder<Cascader<string>>>? configure = null)
    {
        return Render<Cascader<string>>(parameters =>
        {
            parameters.Add(component => component.Options, Options());
            configure?.Invoke(parameters);
        });
    }

    private static void Open(IRenderedComponent<Cascader<string>> cut)
    {
        cut.Find("[data-slot='cascader-trigger']").Click();
        cut.WaitForAssertion(() =>
        {
            Assert.NotEmpty(cut.FindAll("[data-slot='cascader-panel']"));
        });
    }

    private static IElement Row(IRenderedComponent<Cascader<string>> cut, string label) =>
        cut.FindAll("[data-slot='cascader-item']")
            .First(item => item.TextContent.Contains(label, StringComparison.Ordinal));

    private static void ClickRow(IRenderedComponent<Cascader<string>> cut, string label) =>
        Row(cut, label).Click();

    [Fact]
    public void Cascader_RendersThePlaceholderAndDoesNotRenderThePanelBeforeOpening()
    {
        var cut = RenderCascader(parameters => parameters
            .Add(component => component.Placeholder, "Pick a place"));

        Assert.Contains("Pick a place", cut.Find("[data-slot='cascader-trigger']").TextContent);
        Assert.Empty(cut.FindAll("[data-slot='cascader-panel']"));
        Assert.Equal("false", cut.Find("[data-slot='cascader-trigger']").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Cascader_OpensAndRendersTheRootColumn()
    {
        var cut = RenderCascader();

        Open(cut);

        Assert.Single(cut.FindAll("[data-slot='cascader-column']"));
        Assert.Contains(cut.FindAll("[data-slot='cascader-item']"), item => item.TextContent.Contains("Asia"));
        Assert.Contains(cut.FindAll("[data-slot='cascader-item']"), item => item.TextContent.Contains("Europe"));
        Assert.Equal("true", cut.Find("[data-slot='cascader-trigger']").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Cascader_DrillingRendersTheNextColumnAndTheBreadcrumb()
    {
        var cut = RenderCascader();
        Open(cut);

        ClickRow(cut, "Asia");

        Assert.Equal(2, cut.FindAll("[data-slot='cascader-column']").Count);
        Assert.NotNull(cut.Find("[data-slot='cascader-breadcrumb']"));
        Assert.Contains("Asia", cut.Find("[data-slot='cascader-breadcrumb']").TextContent);

        ClickRow(cut, "Japan");

        Assert.Equal(3, cut.FindAll("[data-slot='cascader-column']").Count);
        Assert.Contains("Japan", cut.Find("[data-slot='cascader-breadcrumb']").TextContent);
        Assert.Contains(cut.FindAll("[data-slot='cascader-item']"), item => item.TextContent.Contains("Tokyo"));
    }

    [Fact]
    public void Cascader_SingleSelectionEmitsTheValueAndClosesThePanel()
    {
        var values = new List<string?>();
        var cut = RenderCascader(parameters => parameters
            .Add(component => component.ValueChanged, (string? value) => values.Add(value)));
        Open(cut);
        ClickRow(cut, "Asia");
        ClickRow(cut, "Japan");

        ClickRow(cut, "Tokyo");

        Assert.Equal("tokyo", cut.Instance.Value);
        Assert.Equal("tokyo", Assert.Single(values));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-slot='cascader-panel']")));
        var trigger = cut.Find("[data-slot='cascader-trigger']").TextContent;
        Assert.Contains("Asia", trigger);
        Assert.Contains("Japan", trigger);
        Assert.Contains("Tokyo", trigger);
    }

    [Fact]
    public void Cascader_ShowPathFalseRendersOnlyTheLeaf()
    {
        var cut = RenderCascader(parameters => parameters
            .Add(component => component.Value, "tokyo")
            .Add(component => component.ShowPath, false));

        var trigger = cut.Find("[data-slot='cascader-trigger']").TextContent;
        Assert.Contains("Tokyo", trigger);
        Assert.DoesNotContain("Asia", trigger);
        Assert.DoesNotContain("Japan", trigger);
    }

    [Fact]
    public void Cascader_BackButtonPopsOneLevel()
    {
        var cut = RenderCascader();
        Open(cut);
        ClickRow(cut, "Asia");

        cut.Find("[data-slot='cascader-back']").Click();

        Assert.Single(cut.FindAll("[data-slot='cascader-column']"));
        Assert.Empty(cut.FindAll("[data-slot='cascader-breadcrumb']"));
    }

    [Fact]
    public void Cascader_BreadcrumbJumpsBackToADepth()
    {
        var cut = RenderCascader();
        Open(cut);
        ClickRow(cut, "Asia");
        ClickRow(cut, "Japan");

        cut.FindAll("[data-slot='cascader-breadcrumb-item']")[0].Click();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='cascader-column']").Count));
        Assert.Contains("Japan", cut.FindAll("[data-slot='cascader-column']")[1].TextContent);
    }

    [Fact]
    public void Cascader_SearchFiltersAndHighlightsMatches()
    {
        var cut = RenderCascader();
        Open(cut);

        cut.Find("[data-slot='cascader-input']").Input(new ChangeEventArgs { Value = "tok" });

        cut.WaitForAssertion(() =>
        {
            var rows = cut.FindAll("[data-slot='cascader-item']");
            Assert.Single(rows);
            Assert.Contains("Tokyo", rows[0].TextContent);
            Assert.NotEmpty(rows[0].QuerySelectorAll("mark"));
            Assert.Equal("Tok", rows[0].QuerySelector("mark")!.TextContent);
        });
    }

    [Fact]
    public void Cascader_SearchResultCommitsAndCloses()
    {
        var values = new List<string?>();
        var cut = RenderCascader(parameters => parameters
            .Add(component => component.ValueChanged, (string? value) => values.Add(value)));
        Open(cut);
        cut.Find("[data-slot='cascader-input']").Input(new ChangeEventArgs { Value = "tok" });

        ClickRow(cut, "Tokyo");

        Assert.Equal("tokyo", Assert.Single(values));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-slot='cascader-panel']")));
        Assert.Contains("Asia", cut.Find("[data-slot='cascader-trigger']").TextContent);
    }

    [Fact]
    public void Cascader_SearchOnABranchDrillsInsteadOfSelecting()
    {
        var cut = RenderCascader();
        Open(cut);
        cut.Find("[data-slot='cascader-input']").Input(new ChangeEventArgs { Value = "japan" });

        ClickRow(cut, "Japan");

        Assert.Null(cut.Instance.Value);
        Assert.Equal(3, cut.FindAll("[data-slot='cascader-column']").Count);
        Assert.DoesNotContain(
            cut.FindAll("[data-slot='cascader-input']"),
            input => input.GetAttribute("value") == "japan");
    }

    [Fact]
    public void Cascader_MultipleSelectionAddsTagsAndEmitsValues()
    {
        var changes = new List<IReadOnlyList<string>>();
        var cut = RenderCascader(parameters => parameters
            .Add(component => component.Multiple, true)
            .Add(component => component.ValuesChanged, (IReadOnlyList<string> values) => changes.Add(values)));
        Open(cut);
        ClickRow(cut, "Asia");
        ClickRow(cut, "Japan");

        ClickRow(cut, "Tokyo");
        ClickRow(cut, "Osaka");

        Assert.Equal(2, cut.FindAll("[data-slot='cascader-chip']").Count);
        Assert.Equal(new[] { "tokyo", "osaka" }, Assert.Single(changes, values => values.Count == 2));
        Assert.Contains("Tokyo", cut.Find("[data-slot='cascader-trigger']").TextContent);
        Assert.Contains("Osaka", cut.Find("[data-slot='cascader-trigger']").TextContent);
    }

    [Fact]
    public void Cascader_MaxTagCountCollapsesTheOverflow()
    {
        var cut = RenderCascader(parameters => parameters
            .Add(component => component.Multiple, true)
            .Add(component => component.Values, new[] { "tokyo", "osaka", "china" })
            .Add(component => component.MaxTagCount, 2));

        Assert.Equal(2, cut.FindAll("[data-slot='cascader-chip']").Count);
        Assert.Contains("+1", cut.Find("[data-slot='cascader-chip-overflow']").TextContent);
    }

    [Fact]
    public void Cascader_RemovingATagUpdatesTheValues()
    {
        var changes = new List<IReadOnlyList<string>>();
        var cut = RenderCascader(parameters => parameters
            .Add(component => component.Multiple, true)
            .Add(component => component.Values, new[] { "tokyo", "osaka" })
            .Add(component => component.ValuesChanged, (IReadOnlyList<string> values) => changes.Add(values)));

        cut.FindAll("[data-slot='cascader-chip-remove']")[0].Click();

        Assert.Equal(new[] { "osaka" }, Assert.Single(changes));
        Assert.Single(cut.FindAll("[data-slot='cascader-chip']"));
    }

    [Fact]
    public void Cascader_ClearResetsASingleValue()
    {
        var values = new List<string?>();
        var cut = RenderCascader(parameters => parameters
            .Add(component => component.Value, "tokyo")
            .Add(component => component.ValueChanged, (string? value) => values.Add(value)));

        cut.Find("[data-slot='cascader-clear']").Click();

        Assert.Null(cut.Instance.Value);
        Assert.Null(Assert.Single(values));
        Assert.Contains("Select option", cut.Find("[data-slot='cascader-trigger']").TextContent);
    }

    [Fact]
    public void Cascader_ClearResetsMultipleValues()
    {
        var changes = new List<IReadOnlyList<string>>();
        var cut = RenderCascader(parameters => parameters
            .Add(component => component.Multiple, true)
            .Add(component => component.Values, new[] { "tokyo", "osaka" })
            .Add(component => component.ValuesChanged, (IReadOnlyList<string> values) => changes.Add(values)));

        cut.Find("[data-slot='cascader-clear']").Click();

        Assert.Empty(Assert.Single(changes));
        Assert.Empty(cut.FindAll("[data-slot='cascader-chip']"));
    }

    [Fact]
    public void Cascader_ChangeOnSelectCommitsABranch()
    {
        var values = new List<string?>();
        var cut = RenderCascader(parameters => parameters
            .Add(component => component.ChangeOnSelect, true)
            .Add(component => component.ValueChanged, (string? value) => values.Add(value)));
        Open(cut);

        ClickRow(cut, "Asia");

        Assert.Equal("asia", Assert.Single(values));
        Assert.Equal("asia", cut.Instance.Value);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-slot='cascader-panel']")));
    }

    [Fact]
    public void Cascader_DisabledRowCannotBeOpenedOrSelected()
    {
        var options = Options().Select(option => new CascaderOption
        {
            Id = option.Id,
            Label = option.Label,
            Value = option.Value,
            Children = option.Id == "asia"
                ? option.Children.Select(child => child.Id == "japan"
                    ? new CascaderOption
                    {
                        Id = child.Id,
                        Label = child.Label,
                        Value = child.Value,
                        Disabled = true,
                        Children = child.Children,
                    }
                    : child).ToList()
                : option.Children,
        }).ToList();

        var cut = Render<Cascader<string>>(parameters => parameters
            .Add(component => component.Options, options));
        Open(cut);
        ClickRow(cut, "Asia");

        var japan = Row(cut, "Japan");
        Assert.NotNull(japan.GetAttribute("disabled"));

        japan.Click();

        Assert.Equal(2, cut.FindAll("[data-slot='cascader-column']").Count);
    }

    [Fact]
    public void Cascader_AsyncLoaderLoadsABranch()
    {
        var loads = 0;
        var options = new List<CascaderOption<string>>
        {
            new CascaderOption
            {
                Id = "asia",
                Label = "Asia",
                Value = "asia",
                HasChildren = true,
            },
        };

        var cut = Render<Cascader<string>>(parameters => parameters
            .Add(component => component.Options, options)
            .Add(component => component.AsyncLoader, (CascaderOption<string> option) =>
            {
                loads++;
                Assert.Equal("asia", option.Key);
                return Task.FromResult<IReadOnlyList<CascaderOption<string>>>(
                [
                    new CascaderOption { Id = "japan", Label = "Japan", Value = "japan" },
                ]);
            }));
        Open(cut);

        ClickRow(cut, "Asia");

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(1, loads);
            Assert.Contains(cut.FindAll("[data-slot='cascader-item']"), item => item.TextContent.Contains("Japan"));
        });
    }

    [Fact]
    public void Cascader_AsyncFailureShowsRetryAndRetryLoads()
    {
        var attempts = 0;
        var options = new List<CascaderOption<string>>
        {
            new CascaderOption { Id = "asia", Label = "Asia", Value = "asia", HasChildren = true },
        };

        var cut = Render<Cascader<string>>(parameters => parameters
            .Add(component => component.Options, options)
            .Add(component => component.LoadData, (CascaderOption<string> _) =>
            {
                attempts++;
                if (attempts == 1)
                {
                    throw new InvalidOperationException("boom");
                }

                return Task.FromResult<IReadOnlyList<CascaderOption<string>>>(
                [
                    new CascaderOption { Id = "japan", Label = "Japan", Value = "japan" },
                ]);
            }));
        Open(cut);

        ClickRow(cut, "Asia");

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='cascader-retry']")));
        cut.Find("[data-slot='cascader-retry']").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(2, attempts);
            Assert.Contains(cut.FindAll("[data-slot='cascader-item']"), item => item.TextContent.Contains("Japan"));
        });
    }

    [Fact]
    public void Cascader_KeyboardDrillsAndBackspacePops()
    {
        var cut = RenderCascader();
        Open(cut);
        var panel = cut.Find("[data-slot='cascader-panel']");

        panel.KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        panel.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='cascader-column']").Count));

        cut.Find("[data-slot='cascader-panel']").KeyDown(new KeyboardEventArgs { Key = "Backspace" });

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='cascader-column']")));
    }

    [Fact]
    public void Cascader_EscapeClosesThePanel()
    {
        var cut = RenderCascader();
        Open(cut);

        cut.Find("[data-slot='cascader-panel']").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-slot='cascader-panel']")));
    }

    [Fact]
    public void Cascader_OpenParameterOpensThePanel()
    {
        var cut = RenderCascader(parameters => parameters
            .Add(component => component.Open, true));

        Assert.NotEmpty(cut.FindAll("[data-slot='cascader-panel']"));
        Assert.Equal("true", cut.Find("[data-slot='cascader-trigger']").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Cascader_NotifiesTheEditFormField()
    {
        var model = new CascaderFormModel { City = "tokyo" };
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        context.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<Cascader<string>>(0);
                builder.AddAttribute(1, "Options", Options());
                builder.AddAttribute(2, "Value", model.City);
                builder.AddAttribute(3, "ValueChanged", EventCallback.Factory.Create<string?>(this, value => model.City = value));
                builder.AddAttribute(4, "ValueExpression", (Expression<Func<string?>>)(() => model.City));
                builder.CloseComponent();
            })));

        Open(cut.FindComponent<Cascader<string>>());
        ClickRow(cut.FindComponent<Cascader<string>>(), "Asia");
        ClickRow(cut.FindComponent<Cascader<string>>(), "Japan");
        ClickRow(cut.FindComponent<Cascader<string>>(), "Tokyo");

        Assert.Equal("tokyo", model.City);
        Assert.NotNull(changed);
        Assert.Equal("City", changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
    }

    [Fact]
    public void Cascader_UsesTheAriaLabelOnTheTrigger()
    {
        var cut = RenderCascader(parameters => parameters
            .Add(component => component.AriaLabel, "Destination"));

        Assert.Equal("Destination", cut.Find("[data-slot='cascader-trigger']").GetAttribute("aria-label"));
    }

    [Fact]
    public void CascaderOption_KeyFallsBackFromIdToValueToLabel()
    {
        Assert.Equal("id", new CascaderOption { Id = "id", Value = "value", Label = "label" }.Key);
        Assert.Equal("value", new CascaderOption { Value = "value", Label = "label" }.Key);
        Assert.Equal("label", new CascaderOption { Label = "label" }.Key);
    }

    [Fact]
    public void Cascader_ReadOnlyDoesNotCommit()
    {
        var values = new List<string?>();
        var cut = RenderCascader(parameters => parameters
            .Add(component => component.ReadOnly, true)
            .Add(component => component.ValueChanged, (string? value) => values.Add(value)));
        Open(cut);
        ClickRow(cut, "Asia");
        ClickRow(cut, "Japan");

        ClickRow(cut, "Tokyo");

        Assert.Empty(values);
        Assert.Null(cut.Instance.Value);
        Assert.NotEmpty(cut.FindAll("[data-slot='cascader-panel']"));
    }

    private sealed class CascaderFormModel
    {
        public string? City { get; set; }
    }
}
