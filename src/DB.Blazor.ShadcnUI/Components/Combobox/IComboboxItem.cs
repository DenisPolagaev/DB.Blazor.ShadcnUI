namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Non-generic view of a combobox option, used by <see cref="ComboboxGroup"/> to hide a group whose
/// items are all filtered out without knowing the option value type.
/// </summary>
public interface IComboboxItem
{
    /// <summary>True when the item matches the current query.</summary>
    bool Visible { get; }
}
