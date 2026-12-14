using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The trigger wrappers keep their widget state in <c>data-a11y-*</c> instead of ARIA. A trigger is a
/// renderless <c>&lt;span class="contents"&gt;</c>: it has no box and no role, so <c>aria-expanded</c>
/// and its siblings are invalid on it (axe: "aria-expanded attribute is not allowed on this
/// element") and assistive technology never reads them. <c>dp-trigger.js</c> maps the data
/// attributes onto the control the consumer rendered, which is the element that actually carries the
/// state — these tests pin the server markup that runs before (and without) that module.
/// </summary>
public class TriggerDataA11yTests : BunitContext
{
    private const string ChildMarkup = "<button type=\"button\" class=\"cn-button\">Open</button>";

    public TriggerDataA11yTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        var triggerModule = JSInterop.SetupModule(TriggerA11y.ModulePath);
        triggerModule.SetupVoid("adoptTrigger");
        triggerModule.SetupVoid("releaseTrigger");
    }

    /// <summary>
    /// Every trigger family with the state it owns on the server: the data slot, the popup role it
    /// announces (an empty string means "no popup role"), whether it exposes an expanded state, and
    /// whether it references the panel.
    /// </summary>
    public static TheoryData<Type, Type, string, string, bool, bool> Triggers => new()
    {
        { typeof(Dialog), typeof(DialogTrigger), "dialog-trigger", "dialog", true, false },
        { typeof(AlertDialog), typeof(AlertDialogTrigger), "alert-dialog-trigger", "dialog", true, false },
        { typeof(Sheet), typeof(SheetTrigger), "sheet-trigger", "dialog", true, false },
        { typeof(Drawer), typeof(DrawerTrigger), "drawer-trigger", "dialog", true, true },
        { typeof(Popover), typeof(PopoverTrigger), "popover-trigger", "dialog", true, true },
        { typeof(DropdownMenu), typeof(DropdownMenuTrigger), "dropdown-menu-trigger", "menu", true, true },
        { typeof(ContextMenu), typeof(ContextMenuTrigger), "context-menu-trigger", "menu", true, true },
        { typeof(HoverCard), typeof(HoverCardTrigger), "hover-card-trigger", "", true, true },
        { typeof(Tooltip), typeof(TooltipTrigger), "tooltip-trigger", "", false, false },
        { typeof(Collapsible), typeof(CollapsibleTrigger), "collapsible-trigger", "", true, true },
    };

    [Theory]
    [MemberData(nameof(Triggers))]
    public void Trigger_KeepsItsWidgetStateInDataA11yAndNotInAria(
        Type root,
        Type trigger,
        string slot,
        string hasPopup,
        bool expanded,
        bool controls)
    {
        var cut = Render(Compose(root, trigger));

        var wrapper = cut.Find($"[data-slot='{slot}']");

        // The server markup never carries widget ARIA. Without a role on the wrapper every `aria-*`
        // it could name would be invalid, which is exactly the markup this contract removes.
        foreach (var attribute in wrapper.Attributes)
        {
            Assert.False(
                attribute.Name.StartsWith("aria-", StringComparison.Ordinal),
                $"{slot} renders the widget attribute {attribute.Name} on its wrapper.");
        }

        if (hasPopup.Length == 0)
        {
            Assert.Null(wrapper.GetAttribute("data-a11y-haspopup"));
        }
        else
        {
            Assert.Equal(hasPopup, wrapper.GetAttribute("data-a11y-haspopup"));
        }

        Assert.Equal(controls, wrapper.HasAttribute("data-a11y-controls"));
        if (controls)
        {
            var contentId = wrapper.GetAttribute("data-a11y-controls");
            Assert.NotNull(contentId);
            Assert.EndsWith("-content", contentId!, StringComparison.Ordinal);
        }

        if (expanded)
        {
            Assert.Equal("false", wrapper.GetAttribute("data-a11y-expanded"));
        }
        else
        {
            // A tooltip has no expanded state: it describes its control instead.
            Assert.Null(wrapper.GetAttribute("data-a11y-expanded"));
        }

        // The button fallback is a browser decision (it depends on whether a focusable child
        // exists); the prerendered wrapper must not pretend to be a button.
        Assert.Null(wrapper.GetAttribute("role"));
        Assert.Null(wrapper.GetAttribute("tabindex"));

        // The control the consumer rendered is handed over exactly as it was written: only the
        // module adds the ARIA, and only in the browser.
        var control = wrapper.QuerySelector("button");
        Assert.NotNull(control);
        Assert.Equal(ChildMarkup, control!.OuterHtml);
    }

    [Fact]
    public void DialogTrigger_KeepsTheWrapperClickableAndRendersTheControlUntouched()
    {
        var cut = Render<Dialog>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<DialogTrigger>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddMarkupContent(0, ChildMarkup)));
            builder.CloseComponent();
            builder.OpenComponent<DialogContent>(10);
            builder.CloseComponent();
        }));

        var wrapper = cut.Find("[data-slot='dialog-trigger']");
        Assert.Equal("span", wrapper.TagName.ToLowerInvariant());
        Assert.Equal("contents", wrapper.ClassName);
        Assert.Equal("dialog", wrapper.GetAttribute("data-a11y-haspopup"));
        Assert.Equal("false", wrapper.GetAttribute("data-a11y-expanded"));
        Assert.Null(wrapper.GetAttribute("aria-haspopup"));
        Assert.Null(wrapper.GetAttribute("aria-expanded"));

        Assert.Empty(cut.FindAll("[data-slot='dialog-content']"));

        // The wrapper still owns the open/close behaviour; the state it flips is the data attribute.
        wrapper.Click();

        Assert.NotNull(cut.Find("[data-slot='dialog-content']"));
        Assert.Equal("true", cut.Find("[data-slot='dialog-trigger']").GetAttribute("data-a11y-expanded"));
    }

    [Fact]
    public void Trigger_RenderingPlainTextStaysANonInteractiveWrapperOnTheServer()
    {
        var cut = Render<Collapsible>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<CollapsibleTrigger>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Advanced")));
            builder.CloseComponent();
        }));

        var wrapper = cut.Find("[data-slot='collapsible-trigger']");
        Assert.Empty(wrapper.QuerySelectorAll("button, a[href], [role='button'], input, select, textarea"));

        // `role="button"` and `tabindex` belong to the module, which adds them only when there is no
        // focusable child to adopt.
        Assert.Null(wrapper.GetAttribute("role"));
        Assert.Null(wrapper.GetAttribute("tabindex"));
        Assert.Equal("false", wrapper.GetAttribute("data-a11y-expanded"));
    }

    /// <summary>Renders <paramref name="root"/> with <paramref name="trigger"/> wrapping a button.</summary>
    private static RenderFragment Compose(Type root, Type trigger) => builder =>
    {
        builder.OpenComponent(0, root);
        builder.AddAttribute(1, "ChildContent", (RenderFragment)(content =>
        {
            content.OpenComponent(0, trigger);
            content.AddAttribute(1, "ChildContent", (RenderFragment)(child => child.AddMarkupContent(0, ChildMarkup)));
            content.CloseComponent();
        }));
        builder.CloseComponent();
    };
}
