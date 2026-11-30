using System.Linq.Expressions;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>Stepper</c>/<c>StepperItem</c> contract: the compound markup (root, trigger, indicator,
/// title/description, separator), the active/completed/error states, the click and keyboard rules,
/// the linear/disabled gates and the EditForm notification.
/// </summary>
public class StepperTests : BunitContext
{
    public StepperTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<Stepper> RenderStepper(
        int count = 3,
        Action<ComponentParameterCollectionBuilder<Stepper>>? configure = null,
        Func<int, bool>? disabled = null,
        Func<int, bool>? completed = null,
        RenderFragment? customContent = null)
    {
        return Render<Stepper>(parameters =>
        {
            parameters.Add(stepper => stepper.StepCount, count);
            configure?.Invoke(parameters);
            parameters.AddChildContent(builder =>
            {
                for (var index = 0; index < count; index++)
                {
                    builder.OpenComponent<StepperItem>(index * 10);
                    builder.AddAttribute((index * 10) + 1, nameof(StepperItem.Index), index);
                    builder.AddAttribute((index * 10) + 2, nameof(StepperItem.Title), $"Step {index + 1}");
                    if (disabled?.Invoke(index) == true)
                    {
                        builder.AddAttribute((index * 10) + 3, nameof(StepperItem.Disabled), true);
                    }

                    if (completed?.Invoke(index) == true)
                    {
                        builder.AddAttribute((index * 10) + 4, nameof(StepperItem.Completed), true);
                    }

                    if (customContent is not null && index == 0)
                    {
                        builder.AddAttribute((index * 10) + 5, nameof(StepperItem.ChildContent), customContent);
                    }

                    builder.CloseComponent();
                }
            });
        });
    }

    [Fact]
    public void Stepper_RendersTheRootAndEveryItem()
    {
        var cut = RenderStepper();

        var root = cut.Find("[data-slot='stepper']");
        Assert.Equal("tablist", root.GetAttribute("role"));
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        Assert.Equal("horizontal", root.GetAttribute("aria-orientation"));
        Assert.Equal(3, cut.FindAll("[data-slot='stepper-item']").Count);
        Assert.Equal(3, cut.FindAll("[data-slot='stepper-trigger']").Count);
        Assert.Equal(3, cut.FindAll("[data-slot='stepper-indicator']").Count);
    }

    [Fact]
    public void Stepper_MarksTheActiveStepAndEverythingBeforeItCompleted()
    {
        var cut = RenderStepper(configure: parameters => parameters.Add(stepper => stepper.Step, 1));

        var items = cut.FindAll("[data-slot='stepper-item']");
        Assert.Equal("completed", items[0].GetAttribute("data-state"));
        Assert.Equal("active", items[1].GetAttribute("data-state"));
        Assert.Equal("inactive", items[2].GetAttribute("data-state"));

        var triggers = cut.FindAll("[data-slot='stepper-trigger']");
        Assert.Equal("step", triggers[1].GetAttribute("aria-current"));
        Assert.Null(triggers[0].GetAttribute("aria-current"));
        Assert.Equal("false", triggers[0].GetAttribute("aria-selected"));
        Assert.Equal("true", triggers[1].GetAttribute("aria-selected"));
    }

    [Fact]
    public void Stepper_ClickChangesTheStepAndRaisesTheCallbackOnce()
    {
        var changes = new List<int>();
        var cut = RenderStepper(configure: parameters =>
            parameters.Add(stepper => stepper.StepChanged, value => changes.Add(value)));

        cut.FindAll("[data-slot='stepper-trigger']")[2].Click();

        Assert.Equal(new[] { 2 }, changes);
        Assert.Equal(2, cut.Instance.ActiveIndex);
        Assert.Equal("active", cut.FindAll("[data-slot='stepper-item']")[2].GetAttribute("data-state"));
    }

    [Fact]
    public void Stepper_DisabledItemIsNotActivated()
    {
        var changes = new List<int>();
        var cut = RenderStepper(
            disabled: index => index == 1,
            configure: parameters => parameters.Add(stepper => stepper.StepChanged, value => changes.Add(value)));

        var triggers = cut.FindAll("[data-slot='stepper-trigger']");
        Assert.True(triggers[1].HasAttribute("disabled"));
        Assert.Equal("true", triggers[1].GetAttribute("aria-disabled"));
        Assert.Equal("-1", triggers[1].GetAttribute("tabindex"));

        triggers[1].Click();

        Assert.Empty(changes);
        Assert.Equal(0, cut.Instance.ActiveIndex);
    }

    [Fact]
    public void Stepper_LinearBlocksJumpingAheadOfTheFurthestVisitedStep()
    {
        var changes = new List<int>();
        var cut = RenderStepper(configure: parameters =>
        {
            parameters.Add(stepper => stepper.Linear, true);
            parameters.Add(stepper => stepper.StepChanged, value => changes.Add(value));
        });

        var triggers = cut.FindAll("[data-slot='stepper-trigger']");
        triggers[2].Click();
        Assert.Empty(changes);
        Assert.Equal(0, cut.Instance.ActiveIndex);

        triggers[1].Click();
        Assert.Equal(new[] { 1 }, changes);

        triggers[2].Click();
        Assert.Equal(new[] { 1, 2 }, changes);
        Assert.Equal(2, cut.Instance.ActiveIndex);
    }

    [Fact]
    public void Stepper_NonLinearAllowsAnyStep()
    {
        var changes = new List<int>();
        var cut = RenderStepper(configure: parameters =>
            parameters.Add(stepper => stepper.StepChanged, value => changes.Add(value)));

        cut.FindAll("[data-slot='stepper-trigger']")[2].Click();

        Assert.Equal(new[] { 2 }, changes);
    }

    [Fact]
    public void Stepper_VerticalOrientationIsRenderedOnTheRootAndTheItems()
    {
        var cut = RenderStepper(configure: parameters =>
            parameters.Add(stepper => stepper.Orientation, ShadcnOrientation.Vertical));

        Assert.Equal("vertical", cut.Find("[data-slot='stepper']").GetAttribute("data-orientation"));
        Assert.All(
            cut.FindAll("[data-slot='stepper-item']"),
            item => Assert.Equal("vertical", item.GetAttribute("data-orientation")));
        Assert.Contains("data-[orientation=vertical]:flex-col", cut.Find("[data-slot='stepper-item']").ClassName);
    }

    [Fact]
    public void Stepper_RendersTitleDescriptionAndTheOptionalHint()
    {
        var cut = Render<Stepper>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<StepperItem>(0);
            builder.AddAttribute(1, nameof(StepperItem.Index), 0);
            builder.AddAttribute(2, nameof(StepperItem.Title), "Account");
            builder.AddAttribute(3, nameof(StepperItem.Description), "Your details");
            builder.AddAttribute(4, nameof(StepperItem.Optional), true);
            builder.CloseComponent();
        }));

        Assert.Equal("Account", cut.Find("[data-slot='stepper-title']").TextContent.Trim());
        Assert.Equal("Your details", cut.Find("[data-slot='stepper-description']").TextContent.Trim());
        Assert.Contains("Optional", cut.Find("[data-slot='stepper-optional']").TextContent);
    }

    [Fact]
    public void Stepper_ArrowKeysActivateTheNextStepInTheCurrentOrientation()
    {
        var changes = new List<int>();
        var cut = RenderStepper(configure: parameters =>
            parameters.Add(stepper => stepper.StepChanged, value => changes.Add(value)));

        cut.FindAll("[data-slot='stepper-trigger']")[0]
            .TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "ArrowRight" });

        Assert.Equal(new[] { 1 }, changes);

        var vertical = RenderStepper(configure: parameters =>
        {
            parameters.Add(stepper => stepper.Orientation, ShadcnOrientation.Vertical);
            parameters.Add(stepper => stepper.StepChanged, value => changes.Add(value));
        });

        vertical.FindAll("[data-slot='stepper-trigger']")[0]
            .TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "ArrowDown" });

        Assert.Equal(new[] { 1, 1 }, changes);
    }

    [Fact]
    public void Stepper_ArrowKeysInTheOtherAxisDoNotMove()
    {
        var changes = new List<int>();
        var cut = RenderStepper(configure: parameters =>
            parameters.Add(stepper => stepper.StepChanged, value => changes.Add(value)));

        cut.FindAll("[data-slot='stepper-trigger']")[0]
            .TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "ArrowDown" });

        Assert.Empty(changes);
    }

    [Fact]
    public void Stepper_HomeAndEndMoveToTheFirstOrLastEnabledStep()
    {
        var changes = new List<int>();
        var cut = RenderStepper(configure: parameters =>
        {
            parameters.Add(stepper => stepper.Step, 1);
            parameters.Add(stepper => stepper.StepChanged, value => changes.Add(value));
        });

        cut.FindAll("[data-slot='stepper-trigger']")[1]
            .TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Home" });
        Assert.Equal(new[] { 0 }, changes);

        var end = RenderStepper(configure: parameters =>
            parameters.Add(stepper => stepper.StepChanged, value => changes.Add(value)));

        end.FindAll("[data-slot='stepper-trigger']")[0]
            .TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "End" });
        Assert.Equal(new[] { 0, 2 }, changes);
    }

    [Fact]
    public void Stepper_EnterAndSpaceActivateTheFocusedStep()
    {
        var changes = new List<int>();
        var cut = RenderStepper(configure: parameters =>
            parameters.Add(stepper => stepper.StepChanged, value => changes.Add(value)));

        cut.FindAll("[data-slot='stepper-trigger']")[1]
            .TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Enter" });
        cut.FindAll("[data-slot='stepper-trigger']")[2]
            .TriggerEvent("onkeydown", new KeyboardEventArgs { Key = " " });

        Assert.Equal(new[] { 1, 2 }, changes);
    }

    [Fact]
    public void Stepper_ClickableFalseBlocksClicksAndKeyboard()
    {
        var changes = new List<int>();
        var cut = RenderStepper(configure: parameters =>
        {
            parameters.Add(stepper => stepper.Clickable, false);
            parameters.Add(stepper => stepper.StepChanged, value => changes.Add(value));
        });

        var trigger = cut.FindAll("[data-slot='stepper-trigger']")[1];
        trigger.Click();
        trigger.TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "ArrowRight" });

        Assert.Empty(changes);
        Assert.Equal(0, cut.Instance.ActiveIndex);
    }

    [Fact]
    public void Stepper_EditFormIsNotifiedAfterTheModelChanged()
    {
        var model = new StepModel { Step = 0 };
        var context = new EditContext(model);
        FieldIdentifier? changed = null;
        var updatedWhenNotified = false;
        context.OnFieldChanged += (_, args) =>
        {
            changed = args.FieldIdentifier;
            updatedWhenNotified = model.Step == 1;
        };

        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, _ => (RenderFragment)(builder =>
            {
                builder.OpenComponent<Stepper>(0);
                builder.AddAttribute(1, nameof(Stepper.StepCount), 3);
                builder.AddAttribute(2, nameof(Stepper.Step), model.Step);
                builder.AddAttribute(3, nameof(Stepper.StepChanged), EventCallback.Factory.Create<int>(this, value => model.Step = value));
                builder.AddAttribute(4, nameof(Stepper.ValueExpression), (Expression<Func<int>>)(() => model.Step));
                builder.AddAttribute(5, nameof(Stepper.ChildContent), (RenderFragment)(items =>
                {
                    for (var index = 0; index < 3; index++)
                    {
                        items.OpenComponent<StepperItem>(index * 10);
                        items.AddAttribute((index * 10) + 1, nameof(StepperItem.Index), index);
                        items.CloseComponent();
                    }
                }));
                builder.CloseComponent();
            })));

        cut.FindAll("[data-slot='stepper-trigger']")[1].Click();

        Assert.Equal(1, model.Step);
        Assert.NotNull(changed);
        Assert.Equal("Step", changed!.Value.FieldName);
        Assert.True(updatedWhenNotified);
    }

    [Fact]
    public void Stepper_RendersOneSeparatorBetweenItems()
    {
        var cut = RenderStepper(count: 4);

        Assert.Equal(3, cut.FindAll("[data-slot='stepper-separator']").Count);
        Assert.All(
            cut.FindAll("[data-slot='stepper-separator']"),
            separator => Assert.Equal("horizontal", separator.GetAttribute("data-orientation")));
    }

    [Fact]
    public void Stepper_ShowSeparatorFalseHidesEverySeparator()
    {
        var cut = RenderStepper(configure: parameters => parameters.Add(stepper => stepper.ShowSeparator, false));

        Assert.Empty(cut.FindAll("[data-slot='stepper-separator']"));
    }

    [Fact]
    public void Stepper_CustomChildContentRendersInsideTheTrigger()
    {
        var cut = RenderStepper(count: 1, customContent: builder => builder.AddContent(0, "Custom content"));

        Assert.Contains("Custom content", cut.Find("[data-slot='stepper-trigger']").TextContent);
    }

    [Fact]
    public void Stepper_CompletedAndErrorParametersWinOverTheDerivedState()
    {
        var completed = RenderStepper(completed: index => index == 0);
        Assert.Equal("completed", completed.FindAll("[data-slot='stepper-item']")[0].GetAttribute("data-state"));
        Assert.NotNull(completed.FindAll("[data-slot='stepper-trigger']")[0].QuerySelector("svg"));

        var cut = Render<Stepper>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<StepperItem>(0);
            builder.AddAttribute(1, nameof(StepperItem.Index), 0);
            builder.AddAttribute(2, nameof(StepperItem.Error), true);
            builder.CloseComponent();
        }));

        Assert.Equal("error", cut.Find("[data-slot='stepper-item']").GetAttribute("data-state"));
        Assert.Equal("error", cut.Find("[data-slot='stepper-indicator']").GetAttribute("data-state"));
    }

    [Fact]
    public void Stepper_AriaPositionAndSetSizeDescribeTheItem()
    {
        var cut = RenderStepper(count: 3);

        var triggers = cut.FindAll("[data-slot='stepper-trigger']");
        Assert.Equal("1", triggers[0].GetAttribute("aria-posinset"));
        Assert.Equal("3", triggers[0].GetAttribute("aria-setsize"));
        Assert.Equal("3", triggers[2].GetAttribute("aria-posinset"));
    }

    private sealed class StepModel
    {
        public int Step { get; set; }
    }
}

