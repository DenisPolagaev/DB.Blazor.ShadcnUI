using Bunit;
using DB.Blazor.ShadcnUI.Components;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>Shared interactions for the shadcn <c>DataTableColumnHeader</c> dropdown menu.</summary>
internal static class DataTableTestHelpers
{
    public static Task SortAscending<TItem>(IRenderedComponent<DataTable<TItem>> cut, string columnId) =>
        ChooseMenuItemAsync(cut, columnId, "Asc");

    public static Task SortDescending<TItem>(IRenderedComponent<DataTable<TItem>> cut, string columnId) =>
        ChooseMenuItemAsync(cut, columnId, "Desc");

    public static Task HideColumn<TItem>(IRenderedComponent<DataTable<TItem>> cut, string columnId) =>
        ChooseMenuItemAsync(cut, columnId, "Hide");

    private static async Task ChooseMenuItemAsync<TItem>(
        IRenderedComponent<DataTable<TItem>> cut,
        string columnId,
        string label)
    {
        cut.Find($"th[data-column-id='{columnId}'] [data-slot='dropdown-menu-trigger']").Click();
        await cut.FindAll("[data-slot='dropdown-menu-content'] [data-slot='dropdown-menu-item']")
            .First(item => string.Equals(item.TextContent.Trim(), label, StringComparison.Ordinal))
            .ClickAsync();
    }
}
