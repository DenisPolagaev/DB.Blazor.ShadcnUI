using System.Linq.Expressions;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>Rating</c> contract: five (or <c>Max</c>) radio stars, full/partial/empty fill,
/// half-precision hit testing, click-to-clear, hover preview without a value change, keyboard
/// stepping, read-only/disabled behaviour, custom icons and the <c>EditForm</c> notification.
/// </summary>
public class RatingTests : BunitContext
{
    public RatingTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    private IRenderedComponent<Rating> RenderRating(
        Action<ComponentParameterCollectionBuilder<Rating>>? configure = null) =>
        Render<Rating>(parameters => configure?.Invoke(parameters));

    private static IReadOnlyList<AngleSharp.Dom.IElement> Stars(IRenderedComponent<Rating> cut) =>
        cut.FindAll("[data-slot='rating-item']").ToList();

    private static void ClickStar(IRenderedComponent<Rating> cut, int index, double offsetX = 15d) =>
        Stars(cut)[index - 1].TriggerEvent("onclick", new MouseEventArgs { OffsetX = offsetX });

    private static void HoverStar(IRenderedComponent<Rating> cut, int index, double offsetX = 15d) =>
        Stars(cut)[index - 1].TriggerEvent("onmouseenter", new MouseEventArgs { OffsetX = offsetX });

    private static void KeyStar(IRenderedComponent<Rating> cut, int index, string key) =>
        Stars(cut)[index - 1].TriggerEvent("onkeydown", new KeyboardEventArgs { Key = key });

    private static string State(IRenderedComponent<Rating> cut, int index) =>
        Stars(cut)[index - 1].GetAttribute("data-state")!;

    [Fact]
    public void Rating_RendersARadiogroupWithOneRadioPerStar()
    {
        var cut = RenderRating(parameters => parameters
            .Add(p => p.Value, 2d)
            .Add(p => p.AriaLabel, "Quality"));

        var root = cut.Find("[data-slot='rating']");
        Assert.Contains("cn-rating", root.ClassName);
        Assert.Equal("radiogroup", root.GetAttribute("role"));
        Assert.Equal("Quality", root.GetAttribute("aria-label"));
        Assert.Equal("0", root.GetAttribute("aria-valuemin"));
        Assert.Equal("2", root.GetAttribute("aria-valuenow"));
        Assert.Equal("5", root.GetAttribute("aria-valuemax"));

        var stars = Stars(cut);
        Assert.Equal(5, stars.Count);
        Assert.All(stars, star => Assert.Equal("radio", star.GetAttribute("role")));
        Assert.Equal("Rate 1 of 5", stars[0].GetAttribute("aria-label"));
        Assert.Equal("Rate 5 of 5", stars[4].GetAttribute("aria-label"));
        Assert.Equal("1", stars[0].GetAttribute("aria-posinset"));
        Assert.Equal("5", stars[0].GetAttribute("aria-setsize"));
        Assert.Equal("true", stars[0].GetAttribute("aria-checked"));
        Assert.Equal("true", stars[1].GetAttribute("aria-checked"));
        Assert.Equal("false", stars[2].GetAttribute("aria-checked"));
    }

    [Fact]
    public void Rating_UsesTheConfiguredMaximum()
    {
        var cut = RenderRating(parameters => parameters.Add(p => p.Max, 10d).Add(p => p.Value, 7d));

        Assert.Equal(10, Stars(cut).Count);
        Assert.Equal("10", cut.Find("[data-slot='rating']").GetAttribute("aria-valuemax"));
        Assert.Equal("Rate 7 of 10", Stars(cut)[6].GetAttribute("aria-label"));
        Assert.Equal("10", Stars(cut)[0].GetAttribute("aria-setsize"));
        Assert.Equal(7, Stars(cut).Count(star => star.GetAttribute("data-state") == "full"));
    }

    [Fact]
    public void Rating_PaintsFullPartialAndEmptyStars()
    {
        var cut = RenderRating(parameters => parameters
            .Add(p => p.Value, 2.5d)
            .Add(p => p.Precision, 0.5d));

        Assert.Equal("full", State(cut, 1));
        Assert.Equal("full", State(cut, 2));
        Assert.Equal("partial", State(cut, 3));
        Assert.Equal("empty", State(cut, 4));
        Assert.Equal("empty", State(cut, 5));

        var overlay = Stars(cut)[2].QuerySelector("[data-slot='rating-star-filled-wrap']");
        Assert.NotNull(overlay);
        Assert.Contains("width: 50%", overlay!.GetAttribute("style"));
        Assert.Single(cut.FindAll("[data-slot='rating-item'][data-state='partial']"));
    }

    [Fact]
    public void Rating_HalfPrecisionSplitsTheStarBox()
    {
        var changes = new List<double>();
        var cut = RenderRating(parameters => parameters
            .Add(p => p.Precision, 0.5d)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<double>(this, next => changes.Add(next))));

        ClickStar(cut, 4, offsetX: 3d);
        Assert.Equal(3.5d, changes[^1]);

        ClickStar(cut, 4, offsetX: 15d);
        Assert.Equal(4d, changes[^1]);
    }

    [Fact]
    public void Rating_IntegerPrecisionIgnoresThePointerOffset()
    {
        var changes = new List<double>();
        var cut = RenderRating(parameters => parameters
            .Add(p => p.Precision, 1d)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<double>(this, next => changes.Add(next))));

        ClickStar(cut, 2, offsetX: 1d);

        Assert.Equal(2d, changes[^1]);
    }

    [Fact]
    public void Rating_ClickingTheCurrentValueClearsIt()
    {
        var changes = new List<double>();
        var cut = RenderRating(parameters => parameters
            .Add(p => p.Value, 3d)
            .Add(p => p.AllowClear, true)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<double>(this, next => changes.Add(next))));

        ClickStar(cut, 3);
        Assert.Equal(0d, changes[^1]);

        var noClear = RenderRating(parameters => parameters
            .Add(p => p.Value, 3d)
            .Add(p => p.AllowClear, false)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<double>(this, next => changes.Add(next))));

        var before = changes.Count;
        ClickStar(noClear, 3);
        Assert.Equal(before, changes.Count);
    }

    [Fact]
    public void Rating_HoverPreviewsWithoutChangingTheValue()
    {
        var changes = new List<double>();
        var cut = RenderRating(parameters => parameters
            .Add(p => p.Value, 2d)
            .Add(p => p.Precision, 0.5d)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<double>(this, next => changes.Add(next))));

        Assert.Equal("empty", State(cut, 3));

        HoverStar(cut, 4, offsetX: 3d);
        Assert.Equal("full", State(cut, 3));
        Assert.Equal("partial", State(cut, 4));
        Assert.Empty(changes);
        Assert.Equal("2", cut.Find("[data-slot='rating']").GetAttribute("aria-valuenow"));

        Stars(cut)[3].TriggerEvent("onmouseleave", new MouseEventArgs());
        Assert.Equal("empty", State(cut, 3));
        Assert.Equal("empty", State(cut, 4));
        Assert.Empty(changes);
    }

    [Fact]
    public void Rating_ArrowKeysStepByThePrecision()
    {
        var changes = new List<double>();
        var cut = RenderRating(parameters => parameters
            .Add(p => p.Value, 2d)
            .Add(p => p.Precision, 0.5d)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<double>(this, next => changes.Add(next))));

        KeyStar(cut, 3, "ArrowRight");
        Assert.Equal(2.5d, changes[^1]);

        KeyStar(cut, 3, "ArrowLeft");
        Assert.Equal(2d, changes[^1]);

        KeyStar(cut, 3, "ArrowUp");
        Assert.Equal(2.5d, changes[^1]);

        KeyStar(cut, 3, "ArrowDown");
        Assert.Equal(2d, changes[^1]);
    }

    [Fact]
    public void Rating_HomeAndEndGoToTheBounds()
    {
        var changes = new List<double>();
        var cut = RenderRating(parameters => parameters
            .Add(p => p.Value, 3d)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<double>(this, next => changes.Add(next))));

        KeyStar(cut, 3, "Home");
        Assert.Equal(0d, changes[^1]);

        KeyStar(cut, 1, "End");
        Assert.Equal(5d, changes[^1]);
    }

    [Fact]
    public void Rating_EnterAndSpaceSelectTheFocusedStar()
    {
        var changes = new List<double>();
        var cut = RenderRating(parameters => parameters
            .Add(p => p.Value, 0d)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<double>(this, next => changes.Add(next))));

        KeyStar(cut, 3, "Enter");
        Assert.Equal(3d, changes[^1]);

        KeyStar(cut, 4, " ");
        Assert.Equal(4d, changes[^1]);
    }

    [Fact]
    public void Rating_ReadOnlyKeepsTheStarsFocusableButBlocksChanges()
    {
        var changes = new List<double>();
        var cut = RenderRating(parameters => parameters
            .Add(p => p.Value, 2d)
            .Add(p => p.ReadOnly, true)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<double>(this, next => changes.Add(next))));

        ClickStar(cut, 4);
        KeyStar(cut, 4, "ArrowRight");

        Assert.Empty(changes);
        Assert.Equal("true", cut.Find("[data-slot='rating']").GetAttribute("data-readonly"));
        Assert.Equal("true", cut.Find("[data-slot='rating']").GetAttribute("aria-readonly"));
        Assert.False(Stars(cut)[3].HasAttribute("disabled"));
    }

    [Fact]
    public void Rating_DisabledDisablesEveryStar()
    {
        var changes = new List<double>();
        var cut = RenderRating(parameters => parameters
            .Add(p => p.Value, 2d)
            .Add(p => p.Disabled, true)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<double>(this, next => changes.Add(next))));

        ClickStar(cut, 4);
        KeyStar(cut, 4, "ArrowRight");

        Assert.Empty(changes);
        Assert.Equal("true", cut.Find("[data-slot='rating']").GetAttribute("data-disabled"));
        Assert.All(Stars(cut), star => Assert.True(star.HasAttribute("disabled")));
    }

    [Fact]
    public void Rating_ClampsTheValueAndNormalizesThePrecision()
    {
        var cut = RenderRating(parameters => parameters.Add(p => p.Value, 9d).Add(p => p.Max, 5d));

        Assert.Equal("5", cut.Find("[data-slot='rating']").GetAttribute("aria-valuenow"));
        Assert.Equal(5, Stars(cut).Count(star => star.GetAttribute("data-state") == "full"));

        var changes = new List<double>();
        var half = RenderRating(parameters => parameters
            .Add(p => p.Precision, 0.25d)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<double>(this, next => changes.Add(next))));

        ClickStar(half, 2, offsetX: 1d);
        Assert.Equal(1.5d, changes[^1]);

        var whole = RenderRating(parameters => parameters
            .Add(p => p.Precision, 3d)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<double>(this, next => changes.Add(next))));

        ClickStar(whole, 2, offsetX: 1d);
        Assert.Equal(2d, changes[^1]);
    }

    [Fact]
    public void Rating_ShowsTheValueWhenRequested()
    {
        var cut = RenderRating(parameters => parameters
            .Add(p => p.Value, 3.5d)
            .Add(p => p.Precision, 0.5d)
            .Add(p => p.ShowValue, true));

        Assert.Equal("3.5", cut.Find("[data-slot='rating-value']").TextContent.Trim());
    }

    [Fact]
    public void Rating_RendersCustomIconsForFilledAndEmptyStars()
    {
        var cut = RenderRating(parameters => parameters
            .Add(p => p.Value, 1d)
            .Add(p => p.EmptyIcon, (RenderFragment)(builder => builder.AddMarkupContent(0, "<span class='empty-icon'>E</span>")))
            .Add(p => p.Icon, (RenderFragment)(builder => builder.AddMarkupContent(0, "<span class='filled-icon'>F</span>"))));

        Assert.Equal(5, cut.FindAll(".empty-icon").Count);
        Assert.Single(cut.FindAll(".filled-icon"));
    }

    [Fact]
    public void Rating_NotifiesTheEditFormFieldAfterTheModelChanged()
    {
        var model = new RatingModel { Score = 1d };
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        var updatedWhenNotified = false;
        context.OnFieldChanged += (_, args) =>
        {
            changed = args.FieldIdentifier;
            updatedWhenNotified = model.Score == 4d;
        };

        var cut = Render<EditForm>(parameters => parameters
            .Add(p => p.EditContext, context)
            .Add(p => p.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<Rating>(0);
                builder.AddAttribute(1, "Value", model.Score);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<double>(this, next => model.Score = next));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<double>>)(() => model.Score));
                builder.CloseComponent();
            })));

        cut.FindAll("[data-slot='rating-item']")[3].TriggerEvent("onclick", new MouseEventArgs { OffsetX = 15d });

        Assert.Equal(4d, model.Score);
        Assert.NotNull(changed);
        Assert.Equal(nameof(RatingModel.Score), changed!.Value.FieldName);
        Assert.Same(model, changed.Value.Model);
        Assert.True(updatedWhenNotified, "the model must be updated before the field notification");
    }

    [Fact]
    public void Rating_FlagsInvalidFieldsForTheSkin()
    {
        var model = new RatingModel { Score = 1d };
        var context = new EditContext(model);
        var messages = new ValidationMessageStore(context);
        var field = FieldIdentifier.Create(() => model.Score);
        messages.Add(field, "Pick at least 3");
        context.NotifyValidationStateChanged();

        var cut = Render<EditForm>(parameters => parameters
            .Add(p => p.EditContext, context)
            .Add(p => p.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<Rating>(0);
                builder.AddAttribute(1, "Value", model.Score);
                builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<double>(this, next => model.Score = next));
                builder.AddAttribute(3, "ValueExpression", (Expression<Func<double>>)(() => model.Score));
                builder.CloseComponent();
            })));

        Assert.Equal("true", cut.Find("[data-slot='rating']").GetAttribute("data-invalid"));
    }

    [Fact]
    public void Rating_UsesARovingTabStopOnTheSelectedStar()
    {
        var cut = RenderRating(parameters => parameters.Add(p => p.Value, 3d));

        var tabStops = Stars(cut).Where(star => star.GetAttribute("tabindex") == "0").ToList();
        Assert.Single(tabStops);
        Assert.Equal("3", tabStops[0].GetAttribute("data-value"));
        Assert.All(Stars(cut).Where(star => star.GetAttribute("data-value") != "3"),
            star => Assert.Equal("-1", star.GetAttribute("tabindex")));
    }

    private sealed class RatingModel
    {
        public double Score { get; set; }
    }
}
