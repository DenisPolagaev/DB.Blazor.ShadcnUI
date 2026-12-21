using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The typed row-edit half of <see cref="DataTable{TItem}"/>: the <c>EditForm</c>-backed default
/// editor that reads and writes CLR properties, converts values and restores them on cancel.
/// </summary>
public partial class DataTable<TItem>
{
    private readonly Dictionary<string, (PropertyInfo Property, object? Value)> _rowEditOriginalValues =
        new(StringComparer.Ordinal);

    /// <summary>
    /// Uses an <c>EditForm</c> with <c>DataAnnotationsValidator</c> for the default row editor.
    /// The generated editors write the matching CLR property (see
    /// <see cref="DataTableColumn{TItem}.PropertyName"/>, defaulting to <see cref="DataTableColumn{TItem}.Id"/>)
    /// on the row item, so <c>[Required]</c>/<c>[Range]</c>/<c>[EmailAddress]</c> rules block saving
    /// until the model is valid. Cancel restores the captured property values; a validation summary
    /// renders inside the form.
    /// </summary>
    [Parameter]
    public bool UseEditForm { get; set; }

    /// <summary>
    /// Raised after the <c>EditForm</c> of a row was validated; the argument is <see langword="true"/>
    /// when the item is valid and was saved. Only fires when <see cref="UseEditForm"/> is on.
    /// </summary>
    [Parameter]
    public EventCallback<bool> RowEditValidated { get; set; }

    /// <summary>The initial values of a row form, one entry per visible column.</summary>
    private IEnumerable<KeyValuePair<string, string?>> SnapshotRowValues(TItem item)
    {
        foreach (var column in VisibleColumns)
        {
            var text = item is null ? null : RowEditText(column, item);
            if (UseEditForm && item is not null && TryGetRowEditProperty(column, out var property))
            {
                text = FormatTypedValue(column, property.GetValue(item));
            }

            yield return new KeyValuePair<string, string?>(column.Id, text);
        }
    }

    private DataTableRowEdit<TItem> CreateRowEdit(
        TItem item,
        bool isNew,
        IEnumerable<KeyValuePair<string, string?>> values)
    {
        var edit = new DataTableRowEdit<TItem>(item, isNew, values);
        if (UseEditForm && item is not null)
        {
            edit.EditContext = new EditContext(item);
            foreach (var column in VisibleColumns)
            {
                if (TryGetRowEditProperty(column, out var property))
                {
                    _rowEditOriginalValues[column.Id] = (property, property.GetValue(item));
                }
            }
        }

        return edit;
    }

    private async Task OnRowEditValueChangedAsync(string columnId, string? value)
    {
        var edit = _rowEdit;
        if (edit is null)
        {
            return;
        }

        edit.SetValue(columnId, value);

        if (edit.EditContext is not null && edit.Item is not null)
        {
            var column = VisibleColumns.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, columnId, StringComparison.Ordinal));
            if (column is not null && TryGetRowEditProperty(column, out var property))
            {
                if (TryConvertTypedValue(value, property.PropertyType, out var converted))
                {
                    property.SetValue(edit.Item, converted);
                }

                edit.EditContext.NotifyFieldChanged(new FieldIdentifier(edit.Item, property.Name));
            }
        }
    }

    private bool TryGetRowEditProperty(DataTableColumn<TItem> column, [NotNullWhen(true)] out PropertyInfo? property)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase;
        var name = string.IsNullOrWhiteSpace(column.PropertyName) ? column.Id : column.PropertyName;
        property = typeof(TItem).GetProperty(name, flags)
            ?? typeof(TItem).GetProperty(column.Id, flags);
        return property is not null;
    }

    private static string? FormatTypedValue(DataTableColumn<TItem> column, object? value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        if (column.Type == DataTableColumnType.Date)
        {
            if (value is DateTime date)
            {
                return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }

            if (value is DateTimeOffset offset)
            {
                return offset.DateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }

            if (value is DateOnly dateOnly)
            {
                return dateOnly.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
        }

        if (value is bool flag)
        {
            return flag ? "true" : "false";
        }

        if (value is IFormattable formattable)
        {
            return formattable.ToString(null, CultureInfo.InvariantCulture);
        }

        return value.ToString();
    }

    private static bool TryConvertTypedValue(string? value, Type propertyType, out object? converted)
    {
        converted = null;
        var target = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
        if (string.IsNullOrEmpty(value))
        {
            if (!propertyType.IsValueType || Nullable.GetUnderlyingType(propertyType) is not null)
            {
                converted = null;
                return true;
            }

            return false;
        }

        try
        {
            if (target == typeof(string))
            {
                converted = value;
                return true;
            }

            if (target == typeof(bool))
            {
                if (bool.TryParse(value, out var flag))
                {
                    converted = flag;
                    return true;
                }

                if (value is "1" or "on" or "yes")
                {
                    converted = true;
                    return true;
                }

                if (value is "0" or "off" or "no")
                {
                    converted = false;
                    return true;
                }

                return false;
            }

            if (target == typeof(DateTime))
            {
                if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var invariant) ||
                    DateTime.TryParse(value, ShadcnLocalizer.CurrentCulture, DateTimeStyles.None, out invariant))
                {
                    converted = invariant;
                    return true;
                }

                return false;
            }

            if (target == typeof(DateTimeOffset))
            {
                if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var offset))
                {
                    converted = offset;
                    return true;
                }

                return false;
            }

            if (target == typeof(DateOnly))
            {
                if (DateOnly.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateOnly))
                {
                    converted = dateOnly;
                    return true;
                }

                return false;
            }

            if (target == typeof(TimeOnly))
            {
                if (TimeOnly.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var timeOnly))
                {
                    converted = timeOnly;
                    return true;
                }

                return false;
            }

            if (target == typeof(Guid))
            {
                if (Guid.TryParse(value, out var guid))
                {
                    converted = guid;
                    return true;
                }

                return false;
            }

            if (target.IsEnum)
            {
                if (Enum.TryParse(target, value, ignoreCase: true, out var enumValue))
                {
                    converted = enumValue;
                    return true;
                }

                return false;
            }

            converted = Convert.ChangeType(value, target, CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception exception) when (exception is FormatException or InvalidCastException or OverflowException or ArgumentException)
        {
            return false;
        }
    }

    private void RestoreRowEditValues(DataTableRowEdit<TItem> edit)
    {
        if (edit.EditContext is null || edit.Item is null)
        {
            return;
        }

        foreach (var (_, entry) in _rowEditOriginalValues)
        {
            try
            {
                entry.Property.SetValue(edit.Item, entry.Value);
            }
            catch (Exception exception) when (exception is TargetException or TargetInvocationException or ArgumentException or MethodAccessException)
            {
            }
        }

        edit.EditContext.NotifyValidationStateChanged();
    }

    private async Task HandleRowEditValidSubmitAsync(EditContext context) => await SaveRowEditAsync();

    private Task HandleRowEditInvalidSubmitAsync(EditContext context) => RowEditValidated.InvokeAsync(false);
}
