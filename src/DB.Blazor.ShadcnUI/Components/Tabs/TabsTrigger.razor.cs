using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TabsTrigger<TItem> : ShadcnComponent
{
    [CascadingParameter] private Tabs<TItem>? Owner { get; set; }

    /// <summary>The value this trigger selects.</summary>
    [Parameter] public TItem? Value { get; set; }

    /// <summary>Disables the trigger.</summary>
    [Parameter] public bool Disabled { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private ElementReference _element;

    private bool Active => Owner?.IsActive(Value) ?? false;

    private bool Closed => Owner?.IsClosed(Value) ?? false;

    private bool Hidden => Owner?.IsOverflowHidden(Value) ?? false;

    private int Order => Owner?.OrderOf(Value) ?? -1;

    private bool Reorderable => Owner?.ReorderEnabled ?? false;

    private bool CanClose => Owner?.IsCloseAllowed(Value) ?? false;

    private string? KeyShortcuts => (Reorderable, Owner?.CloseEnabled ?? false) switch
    {
        (true, true) => "Alt+ArrowLeft Alt+ArrowRight Alt+ArrowUp Alt+ArrowDown Delete",
        (true, false) => "Alt+ArrowLeft Alt+ArrowRight Alt+ArrowUp Alt+ArrowDown",
        (false, true) => "Delete",
        _ => null,
    };

    protected override void OnInitialized() => Owner?.Register(this);

    public void Dispose() => Owner?.Unregister(this);

    /// <summary>Selects this tab and moves keyboard focus to it (Radix's roving focus).</summary>
    internal async Task ActivateAsync()
    {
        await Owner!.SelectAsync(Value);
        await _element.FocusAsync();
    }

    private async Task HandleClickAsync()
    {
        if (Owner is not null && !Disabled)
        {
            await Owner.SelectAsync(Value);
        }
    }

    private async Task HandleCloseAsync()
    {
        if (Owner is not null && CanClose && !Disabled)
        {
            await Owner.CloseAsync(Value);
        }
    }

    private Task HandleCloseKeyDownAsync(KeyboardEventArgs args) =>
        args.Key is "Enter" or " " ? HandleCloseAsync() : Task.CompletedTask;

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (Owner is null)
        {
            return;
        }

        if (args.AltKey && Owner.ReorderEnabled)
        {
            var delta = args.Key switch
            {
                "ArrowRight" or "ArrowDown" => 1,
                "ArrowLeft" or "ArrowUp" => -1,
                _ => 0,
            };

            if (delta != 0)
            {
                await Owner.MoveByAsync(Value, delta);
                return;
            }
        }

        if (args.Key is "Delete" or "Backspace" && CanClose && !Disabled)
        {
            await Owner.CloseAsync(Value);
            return;
        }

        switch (args.Key)
        {
            case "ArrowRight" or "ArrowDown":
                await Owner.MoveAsync(Value, 1);
                break;
            case "ArrowLeft" or "ArrowUp":
                await Owner.MoveAsync(Value, -1);
                break;
            case "Home":
                await Owner.MoveToEdgeAsync(last: false);
                break;
            case "End":
                await Owner.MoveToEdgeAsync(last: true);
                break;
        }
    }

    private string? CloseClasses => Cx(
        "cn-tabs-close ml-1 inline-flex size-4 shrink-0 items-center justify-center rounded-sm text-muted-foreground transition-opacity hover:bg-accent hover:text-accent-foreground",
        Owner?.ShowCloseOnHover == true
            ? "opacity-0 group-hover/tabs-trigger:opacity-100 group-focus-visible/tabs-trigger:opacity-100 focus:opacity-100"
            : null,
        CanClose ? null : "pointer-events-none opacity-50");

    private string? Classes => Cn.Join(
        MergeClass("cn-tabs-trigger group/tabs-trigger relative inline-flex h-[calc(100%-1px)] flex-1 items-center justify-center gap-1 whitespace-nowrap text-foreground/60 transition-all group-data-vertical/tabs:w-full group-data-vertical/tabs:justify-start hover:text-foreground focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-1 focus-visible:outline-ring disabled:pointer-events-none disabled:opacity-50 dark:text-muted-foreground dark:hover:text-foreground [&_svg]:pointer-events-none [&_svg]:shrink-0 group-data-[variant=line]/tabs-list:bg-transparent group-data-[variant=line]/tabs-list:data-active:bg-transparent dark:group-data-[variant=line]/tabs-list:data-active:border-transparent dark:group-data-[variant=line]/tabs-list:data-active:bg-transparent data-active:bg-background data-active:text-foreground dark:data-active:border-input dark:data-active:bg-input/30 dark:data-active:text-foreground after:absolute after:bg-foreground after:opacity-0 after:transition-opacity group-data-horizontal/tabs:after:inset-x-0 group-data-horizontal/tabs:after:bottom-[-5px] group-data-horizontal/tabs:after:h-0.5 group-data-vertical/tabs:after:inset-y-0 group-data-vertical/tabs:after:-right-1 group-data-vertical/tabs:after:w-0.5 group-data-[variant=line]/tabs-list:data-active:after:opacity-100"),
        Hidden ? "hidden" : null);
}
