using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Modal ARIA wiring of the four modal families (Dialog, AlertDialog, Sheet, Drawer): a panel may
/// reference only parts that are actually mounted. A title that was never rendered must not leave a
/// dangling <c>aria-labelledby</c> (axe <c>aria-valid-attr-value</c>), a mounted description must be
/// referenced, and an explicit <c>aria-label</c> wins over the generated reference.
/// </summary>
public class ModalAriaTests : BunitContext
{
    public ModalAriaTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    /// <summary>The modal families that share <c>ShadcnModalRoot</c> ARIA wiring.</summary>
    public enum Family
    {
        /// <summary><c>Dialog</c>.</summary>
        Dialog,
        /// <summary><c>AlertDialog</c>.</summary>
        AlertDialog,
        /// <summary><c>Sheet</c>.</summary>
        Sheet,
        /// <summary><c>Drawer</c>.</summary>
        Drawer,
    }

    [Theory]
    [InlineData(Family.Dialog)]
    [InlineData(Family.AlertDialog)]
    [InlineData(Family.Sheet)]
    [InlineData(Family.Drawer)]
    public void Modal_WithTitleAndDescription_ReferencesIdsThatExist(Family family)
    {
        var cut = RenderModal(family, title: true, description: true);

        var content = cut.Find(ContentSelector(family));
        var titleId = cut.Find(PartSelector(family, "title")).GetAttribute("id");
        var descriptionId = cut.Find(PartSelector(family, "description")).GetAttribute("id");

        Assert.NotNull(titleId);
        Assert.NotNull(descriptionId);
        Assert.Equal(titleId, content.GetAttribute("aria-labelledby"));
        Assert.Equal(descriptionId, content.GetAttribute("aria-describedby"));
        Assert.Null(content.GetAttribute("aria-label"));

        // Both IDREFs resolve to an element in the rendered document.
        Assert.Single(cut.FindAll($"#{titleId}"));
        Assert.Single(cut.FindAll($"#{descriptionId}"));
    }

    [Theory]
    [InlineData(Family.Dialog)]
    [InlineData(Family.AlertDialog)]
    [InlineData(Family.Sheet)]
    [InlineData(Family.Drawer)]
    public void Modal_WithoutTitleOrDescription_HasNoIdRefs(Family family)
    {
        var cut = RenderModal(family, title: false, description: false);

        var content = cut.Find(ContentSelector(family));

        Assert.Null(content.GetAttribute("aria-labelledby"));
        Assert.Null(content.GetAttribute("aria-describedby"));
        Assert.Null(content.GetAttribute("aria-label"));
    }

    [Theory]
    [InlineData(Family.Dialog)]
    [InlineData(Family.AlertDialog)]
    [InlineData(Family.Sheet)]
    [InlineData(Family.Drawer)]
    public void Modal_WithoutParts_IsNamedByItsAriaLabel(Family family)
    {
        var cut = RenderModal(family, title: false, description: false, ariaLabel: "Account");

        var content = cut.Find(ContentSelector(family));

        Assert.Equal("Account", content.GetAttribute("aria-label"));
        Assert.Null(content.GetAttribute("aria-labelledby"));
        Assert.Null(content.GetAttribute("aria-describedby"));
    }

    [Theory]
    [InlineData(Family.Dialog)]
    [InlineData(Family.AlertDialog)]
    [InlineData(Family.Sheet)]
    [InlineData(Family.Drawer)]
    public void Modal_AriaLabelSuppressesTheTitleReference(Family family)
    {
        var cut = RenderModal(family, title: true, description: true, ariaLabel: "Account");

        var content = cut.Find(ContentSelector(family));

        Assert.Equal("Account", content.GetAttribute("aria-label"));
        Assert.Null(content.GetAttribute("aria-labelledby"));

        // Only the name is overridden: the mounted description is still linked.
        Assert.Equal(
            cut.Find(PartSelector(family, "description")).GetAttribute("id"),
            content.GetAttribute("aria-describedby"));
    }

    [Theory]
    [InlineData(Family.Dialog)]
    [InlineData(Family.AlertDialog)]
    [InlineData(Family.Sheet)]
    [InlineData(Family.Drawer)]
    public void Modal_WithDescriptionOnly_DescribesButDoesNotLabel(Family family)
    {
        var cut = RenderModal(family, title: false, description: true);

        var content = cut.Find(ContentSelector(family));

        Assert.Null(content.GetAttribute("aria-labelledby"));
        Assert.Equal(cut.Find(PartSelector(family, "description")).GetAttribute("id"), content.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Dialog_UnmountingTheTitleDropsTheReference()
    {
        var cut = RenderDialog(title: true, description: false);
        Assert.NotNull(cut.Find(ContentSelector(Family.Dialog)).GetAttribute("aria-labelledby"));

        // Replace the body with one that no longer renders a title: the part disposes, unregisters
        // and the panel stops pointing at the id.
        cut.Render(parameters => DialogParameters(parameters, title: false, description: false));

        // A second pass pins the state independently of the render the unregistration itself queues.
        cut.Render(parameters => DialogParameters(parameters, title: false, description: false));

        Assert.Null(cut.Find(ContentSelector(Family.Dialog)).GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Root_RegistersPartsAndRaisesChangedOnlyOnTransitions()
    {
        using var root = new Dialog();
        var changes = 0;
        root.Changed += () => changes++;

        root.RegisterTitle();
        root.RegisterTitle();
        root.RegisterDescription();

        Assert.True(root.HasTitle);
        Assert.True(root.HasDescription);
        Assert.Equal(2, changes);

        root.UnregisterTitle();
        Assert.True(root.HasTitle);
        Assert.Equal(2, changes);

        root.UnregisterTitle();
        root.UnregisterDescription();

        Assert.False(root.HasTitle);
        Assert.False(root.HasDescription);
        Assert.Equal(4, changes);

        // An unpaired unregister is ignored instead of driving the counter negative.
        root.UnregisterDescription();
        Assert.Equal(4, changes);
    }

    // bUnit 2.15 exposes only the generic IRenderedComponent<T> (no common IRenderedFragment), and
    // the four modal families have no common component base. A DynamicComponent host gives the
    // tests one IRenderedComponent type without losing the family-specific parameters.
    private IRenderedComponent<DynamicComponent> RenderModal(
        Family family,
        bool title,
        bool description,
        string? ariaLabel = null) =>
        Render<DynamicComponent>(parameters => parameters
            .Add(host => host.Type, ModalType(family))
            .Add(host => host.Parameters, ModalParameters(family, title, description, ariaLabel)));

    private static Type ModalType(Family family) => family switch
    {
        Family.Dialog => typeof(Dialog),
        Family.AlertDialog => typeof(AlertDialog),
        Family.Sheet => typeof(Sheet),
        _ => typeof(Drawer),
    };

    private static Dictionary<string, object> ModalParameters(
        Family family,
        bool title,
        bool description,
        string? ariaLabel) => new()
    {
        ["DefaultOpen"] = true,
        ["ChildContent"] = ModalContent(family, ariaLabel, Body(family, title, description)),
    };

    private static RenderFragment ModalContent(Family family, string? ariaLabel, RenderFragment body) => builder =>
    {
        switch (family)
        {
            case Family.Dialog:
                AddContent<DialogContent>(builder, ariaLabel, body);
                break;
            case Family.AlertDialog:
                AddContent<AlertDialogContent>(builder, ariaLabel, body);
                break;
            case Family.Sheet:
                AddContent<SheetContent>(builder, ariaLabel, body);
                break;
            default:
                AddContent<DrawerContent>(builder, ariaLabel, body);
                break;
        }
    };

    private IRenderedComponent<Dialog> RenderDialog(bool title, bool description, string? ariaLabel = null) =>
        Render<Dialog>(parameters => DialogParameters(parameters, title, description, ariaLabel));

    private static void DialogParameters(
        ComponentParameterCollectionBuilder<Dialog> parameters,
        bool title,
        bool description,
        string? ariaLabel = null)
    {
        parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
                AddContent<DialogContent>(builder, ariaLabel, Body(Family.Dialog, title, description)));
    }

    private IRenderedComponent<AlertDialog> RenderAlertDialog(bool title, bool description, string? ariaLabel = null) =>
        Render<AlertDialog>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
                AddContent<AlertDialogContent>(builder, ariaLabel, Body(Family.AlertDialog, title, description))));

    private IRenderedComponent<Sheet> RenderSheet(bool title, bool description, string? ariaLabel = null) =>
        Render<Sheet>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
                AddContent<SheetContent>(builder, ariaLabel, Body(Family.Sheet, title, description))));

    private IRenderedComponent<Drawer> RenderDrawer(bool title, bool description, string? ariaLabel = null) =>
        Render<Drawer>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
                AddContent<DrawerContent>(builder, ariaLabel, Body(Family.Drawer, title, description))));

    private static void AddContent<TContent>(RenderTreeBuilder builder, string? ariaLabel, RenderFragment body)
        where TContent : IComponent
    {
        builder.OpenComponent<TContent>(0);
        builder.AddAttribute(1, "AriaLabel", ariaLabel);
        builder.AddAttribute(2, "ChildContent", body);
        builder.CloseComponent();
    }

    private static RenderFragment Body(Family family, bool title, bool description) => builder =>
    {
        if (title)
        {
            AddPart(builder, family, "title", 0);
        }

        if (description)
        {
            AddPart(builder, family, "description", 10);
        }

        builder.AddContent(20, "Body");
    };

    private static void AddPart(RenderTreeBuilder builder, Family family, string part, int sequence)
    {
        switch (family, part)
        {
            case (Family.Dialog, "title"):
                AddPart<DialogTitle>(builder, sequence);
                break;
            case (Family.Dialog, _):
                AddPart<DialogDescription>(builder, sequence);
                break;
            case (Family.AlertDialog, "title"):
                AddPart<AlertDialogTitle>(builder, sequence);
                break;
            case (Family.AlertDialog, _):
                AddPart<AlertDialogDescription>(builder, sequence);
                break;
            case (Family.Sheet, "title"):
                AddPart<SheetTitle>(builder, sequence);
                break;
            case (Family.Sheet, _):
                AddPart<SheetDescription>(builder, sequence);
                break;
            case (Family.Drawer, "title"):
                AddPart<DrawerTitle>(builder, sequence);
                break;
            default:
                AddPart<DrawerDescription>(builder, sequence);
                break;
        }
    }

    private static void AddPart<TPart>(RenderTreeBuilder builder, int sequence)
        where TPart : IComponent
    {
        builder.OpenComponent<TPart>(sequence);
        builder.AddAttribute(sequence + 1, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Text")));
        builder.CloseComponent();
    }

    private static string ContentSelector(Family family) => family switch
    {
        Family.Dialog => "[data-slot='dialog-content']",
        Family.AlertDialog => "[data-slot='alert-dialog-content']",
        Family.Sheet => "[data-slot='sheet-content']",
        _ => "[data-slot='drawer-content']",
    };

    private static string PartSelector(Family family, string part) => family switch
    {
        Family.Dialog => $"[data-slot='dialog-{part}']",
        Family.AlertDialog => $"[data-slot='alert-dialog-{part}']",
        Family.Sheet => $"[data-slot='sheet-{part}']",
        _ => $"[data-slot='drawer-{part}']",
    };
}
