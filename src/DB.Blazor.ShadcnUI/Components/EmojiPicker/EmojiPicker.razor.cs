using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>EmojiPicker</c> (ReUI): a popover trigger that opens a searchable, categorized,
/// virtualized emoji grid with GitHub shortcodes and the five skin tones.
/// </summary>
/// <remarks>
/// <para>
/// The data ships with the component (<see cref="EmojiData"/>): about five hundred common emoji in
/// the nine Unicode categories. Pass <see cref="Categories"/> to replace it with a custom set (a
/// brand image set, a translated list, a smaller palette).
/// </para>
/// <para>
/// The grid is virtualized in C# rather than by a JS module: only the rows inside the viewport (plus
/// <see cref="OverscanRows"/>) are rendered, the wheel moves <see cref="ScrollTop"/>, and
/// <see cref="ItemSize"/> fixes the row height. That keeps a 10 000-emoji custom set responsive
/// without a new browser dependency.
/// </para>
/// <para>
/// <see cref="Value"/> is the selected native glyph (with the chosen tone), or a custom value such
/// as <c>:partyparrot:</c>; <see cref="Placeholder"/> is shown on the trigger while it is empty.
/// Selecting commits the value, notifies <c>EditForm</c> through <see cref="ValueExpression"/> and
/// closes the popover when <see cref="CloseOnSelect"/> is true.
/// </para>
/// </remarks>
public partial class EmojiPicker : ShadcnComponent, IAsyncDisposable
{
    private readonly EditContextValidationWatcher _validationWatcher;
    private string? _internalValue;
    private string? _lastSeenValue;
    private EmojiSkinTone _internalTone;
    private EmojiSkinTone _lastSeenTone;
    private int _lastSeenSkinTone;
    private string _query = string.Empty;
    private string? _activeCategory;
    private IReadOnlyList<EmojiCategory>? _rowsCategories;
    private string? _rowsCategory;
    private string _rowsQuery = string.Empty;
    private int _rowsColumns;
    private IReadOnlyList<Emoji>? _filteredEmojis;
    private IReadOnlyList<IReadOnlyList<Emoji>>? _rows;
    private double _internalScrollTop;
    private double _lastSeenScrollTop;
    private long _lastKeyboardSelectionAt;
    private bool _internalOpen;
    private bool _lastSeenOpen;
    private bool _disposed;

    /// <summary>Creates the picker and its validation-state watcher.</summary>
    public EmojiPicker()
    {
        _validationWatcher = new EditContextValidationWatcher(() => InvokeAsync(StateHasChanged));
    }

    /// <summary>The ambient form context, used only to report selections to <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>The selected value: a native glyph (with the tone), a shortcode wrapper or a custom string.</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Raised with the selected value (<c>@bind-Value</c>), and with <c>null</c> if a host clears it.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>Expression for validation messages when the picker is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<string?>>? ValueExpression { get; set; }

    /// <summary>Controlled open state; pair it with <see cref="OpenChanged"/> to control the popover.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Raised when the popover opens or closes (<c>@bind-Open</c>).</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>Trigger text while <see cref="Value"/> is empty.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Replaces the built-in <see cref="EmojiData.Categories"/> set.</summary>
    [Parameter]
    public IReadOnlyList<EmojiCategory>? Categories { get; set; }

    /// <summary>The tone as the primitive's integer (<c>0</c> default, <c>1</c> light … <c>5</c> dark).</summary>
    [Parameter]
    public int SkinTone { get; set; }

    /// <summary>Raised with the integer tone when a skin-tone button is pressed.</summary>
    [Parameter]
    public EventCallback<int> SkinToneChanged { get; set; }

    /// <summary>The tone as the named enum; when bound it wins over <see cref="SkinTone"/>.</summary>
    [Parameter]
    public EmojiSkinTone Tone { get; set; }

    /// <summary>Raised with the enum tone when a skin-tone button is pressed.</summary>
    [Parameter]
    public EventCallback<EmojiSkinTone> ToneChanged { get; set; }

    /// <summary>Shows the search field (default <c>true</c>).</summary>
    [Parameter]
    public bool ShowSearch { get; set; } = true;

    /// <summary>Shows the skin-tone row (default <c>true</c>).</summary>
    [Parameter]
    public bool ShowSkinTones { get; set; } = true;

    /// <summary>Closes the popover after a pick (default <c>true</c>).</summary>
    [Parameter]
    public bool CloseOnSelect { get; set; } = true;

    /// <summary>Disables the trigger, the search, the grid and the tone buttons.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Keeps the grid browsable but rejects every value change.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Native form field name; a hidden input submits the selected value.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Explicit id of the trigger button; needed by a <c>FieldLabel For</c>.</summary>
    [Parameter]
    public string? Id { get; set; }

    /// <summary>Marks the trigger <c>aria-required</c> and the hidden form value required.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>Accessible name of the trigger and the popup; localizes to "Pick an emoji" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Cells per row; clamped to <c>1..16</c> (8 by default).</summary>
    [Parameter]
    public int Columns { get; set; } = 8;

    /// <summary>The row height in CSS pixels, also the virtual window's unit (36 by default).</summary>
    [Parameter]
    public double ItemSize { get; set; } = 36;

    /// <summary>The number of rows the viewport shows (6 by default).</summary>
    [Parameter]
    public int VisibleRows { get; set; } = 6;

    /// <summary>Extra rows rendered above and below the viewport (2 by default).</summary>
    [Parameter]
    public int OverscanRows { get; set; } = 2;

    /// <summary>Controlled vertical offset of the virtual grid; bind it with <see cref="ScrollTopChanged"/>.</summary>
    [Parameter]
    public double ScrollTop { get; set; }

    /// <summary>Raised with the new offset when the user scrolls the grid (<c>@bind-ScrollTop</c>).</summary>
    [Parameter]
    public EventCallback<double> ScrollTopChanged { get; set; }

    /// <inheritdoc />
    protected override string SlotName => "emoji-picker";

    private string TriggerId => Id ?? $"{ElementId}-trigger";

    private string ContentId => $"{ElementId}-content";

    /// <summary>Splatted root attributes with the explicit <c>Class</c>/<c>Style</c> winning.</summary>
    private IReadOnlyDictionary<string, object>? RootAttributes => FormAttributeSplat.Root(AdditionalAttributes);

    private bool IsOpen => OpenChanged.HasDelegate ? Open : _internalOpen;

    private IReadOnlyList<EmojiCategory> EffectiveCategories => Categories ?? EmojiData.Categories;

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Pick an emoji");

    private string SearchPlaceholder => ShadcnLocalizer.Get("Search emoji");

    private bool IsEmpty => string.IsNullOrEmpty(CurrentValue);

    private bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, ValueExpression);

    private string? CurrentValue => _internalValue ?? Value;

    private Emoji? SelectedEmoji =>
        string.IsNullOrEmpty(CurrentValue)
            ? null
            : EffectiveCategories
                .SelectMany(category => category.Emojis)
                .FirstOrDefault(emoji => MatchesValue(emoji, CurrentValue!));

    private string TriggerText => SelectedEmoji is { } selected
        ? selected.ValueFor(EffectiveTone)
        : CurrentValue ?? Placeholder ?? ShadcnLocalizer.Get("Pick an emoji");

    private EmojiSkinTone EffectiveTone => SkinToneChanged.HasDelegate
        ? ToneFromInt(SkinTone)
        : ToneChanged.HasDelegate
            ? Tone
            : _internalTone;

    private int ColumnCount => Math.Clamp(Columns, 1, 16);

    private double RowHeight => double.IsFinite(ItemSize) && ItemSize > 0 ? ItemSize : 36;

    private int EffectiveVisibleRows => Math.Clamp(VisibleRows, 1, 50);

    private int EffectiveOverscan => Math.Clamp(OverscanRows, 0, 20);

    private string? Classes => MergeClass(
        "cn-emoji-picker relative inline-flex w-fit flex-col gap-2 data-disabled:opacity-50");

    private string? TriggerClasses => Cn.Merge(
        ButtonVariants.Get(ButtonVariant.Outline, ButtonSize.Default),
        "cn-emoji-picker-trigger w-[220px] justify-start gap-2 font-normal");

    private string GridStyle =>
        $"height: {(RowHeight * EffectiveVisibleRows).ToString(CultureInfo.InvariantCulture)}px";

    private string ItemStyle =>
        $"height: {RowHeight.ToString(CultureInfo.InvariantCulture)}px; font-size: {Math.Max(14, RowHeight * 0.55).ToString(CultureInfo.InvariantCulture)}px";

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _internalValue = Value;
        _internalTone = ToneFromInt(SkinTone);
        if (Tone != EmojiSkinTone.None)
        {
            _internalTone = Tone;
        }

        _lastSeenValue = Value;
        _lastSeenTone = Tone;
        _lastSeenSkinTone = SkinTone;
        _internalScrollTop = ScrollTop;
        _lastSeenScrollTop = ScrollTop;
        _internalOpen = Open;
        _lastSeenOpen = Open;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _validationWatcher.Attach(CurrentEditContext);

        if (!string.Equals(Value, _lastSeenValue, StringComparison.Ordinal))
        {
            _internalValue = Value;
            _lastSeenValue = Value;
        }

        if (SkinTone != _lastSeenSkinTone)
        {
            _internalTone = ToneFromInt(SkinTone);
            _lastSeenSkinTone = SkinTone;
        }

        if (Tone != _lastSeenTone)
        {
            _internalTone = Tone;
            _lastSeenTone = Tone;
        }

        if (!ScrollTopChanged.HasDelegate && Math.Abs(ScrollTop - _lastSeenScrollTop) > double.Epsilon)
        {
            _internalScrollTop = ScrollTop;
        }

        _lastSeenScrollTop = ScrollTop;

        if (!OpenChanged.HasDelegate && Open != _lastSeenOpen)
        {
            _internalOpen = Open;
        }

        _lastSeenOpen = Open;
    }

    private async Task SetOpenAsync(bool value)
    {
        if (Disabled && value)
        {
            return;
        }

        _internalOpen = value;
        if (!value)
        {
            _query = string.Empty;
            _activeCategory = null;
            _internalScrollTop = 0;
        }

        if (OpenChanged.HasDelegate)
        {
            Open = value;
        }

        await InvokeAsync(StateHasChanged);
        await OpenChanged.InvokeAsync(value);
    }

    private async Task SetQueryAsync(string? value)
    {
        if (Disabled)
        {
            return;
        }

        _query = value ?? string.Empty;
        _internalScrollTop = 0;
        if (ScrollTopChanged.HasDelegate)
        {
            await ScrollTopChanged.InvokeAsync(0);
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task ClearQueryAsync()
    {
        if (Disabled)
        {
            return;
        }

        _query = string.Empty;
        await InvokeAsync(StateHasChanged);
    }

    private async Task SelectCategoryAsync(string? id)
    {
        if (Disabled)
        {
            return;
        }

        _activeCategory = string.IsNullOrEmpty(id) ? null : id;
        _internalScrollTop = 0;
        if (ScrollTopChanged.HasDelegate)
        {
            await ScrollTopChanged.InvokeAsync(0);
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task SetToneAsync(EmojiSkinTone tone)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        _internalTone = tone;
        await SkinToneChanged.InvokeAsync((int)tone);
        await ToneChanged.InvokeAsync(tone);
        await InvokeAsync(StateHasChanged);
    }

    private async Task SelectAsync(Emoji emoji)
    {
        if (_disposed || Disabled || ReadOnly)
        {
            return;
        }

        if (CloseOnSelect && !IsOpen)
        {
            // A keyboard Enter and the click the browser derives from it both reach the picker;
            // the second one must not commit a second time after the first closed the popover.
            return;
        }

        var value = emoji.ValueFor(EffectiveTone);
        _internalValue = value;
        await ValueChanged.InvokeAsync(value);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
        await InvokeAsync(StateHasChanged);

        if (CloseOnSelect)
        {
            await SetOpenAsync(false);
        }
    }

    private async Task HandleItemClickAsync(Emoji emoji)
    {
        if (Environment.TickCount64 - _lastKeyboardSelectionAt < 350)
        {
            _lastKeyboardSelectionAt = 0;
            return;
        }

        await SelectAsync(emoji);
    }

    private Task HandleItemKeyDownAsync(KeyboardEventArgs args, Emoji emoji)
    {
        if (args.Key is "Enter" or " " or "Spacebar")
        {
            _lastKeyboardSelectionAt = Environment.TickCount64;
            return SelectAsync(emoji);
        }

        return Task.CompletedTask;
    }

    private async Task HandleSearchKeyDownAsync(KeyboardEventArgs args)
    {
        if (Disabled)
        {
            return;
        }

        if (args.Key == "Escape")
        {
            await SetOpenAsync(false);
            return;
        }

        if (args.Key == "Enter")
        {
            var first = FilterEmojis(EffectiveCategories).FirstOrDefault();
            if (first is not null)
            {
                await SelectAsync(first);
            }
        }
    }

    /// <summary>
    /// The visible grid rows. Filtering and chunking are memoized by the inputs that can change
    /// them; the razor used to re-filter the whole emoji set on every render (including while the
    /// popover was closed) and again on every wheel event.
    /// </summary>
    private IReadOnlyList<IReadOnlyList<Emoji>> Rows => GetRows();

    private IReadOnlyList<IReadOnlyList<Emoji>> GetRows()
    {
        var categories = EffectiveCategories;
        var columns = ColumnCount;
        if (_rows is not null
            && ReferenceEquals(_rowsCategories, categories)
            && string.Equals(_rowsCategory, _activeCategory, StringComparison.Ordinal)
            && string.Equals(_rowsQuery, _query, StringComparison.Ordinal)
            && _rowsColumns == columns)
        {
            return _rows;
        }

        _rowsCategories = categories;
        _rowsCategory = _activeCategory;
        _rowsQuery = _query;
        _rowsColumns = columns;
        _filteredEmojis = FilterEmojis(categories);
        _rows = BuildRows(_filteredEmojis);
        return _rows;
    }

    private async Task HandleWheelAsync(WheelEventArgs args)
    {
        var rows = Rows;
        var totalHeight = rows.Count * RowHeight;
        var viewport = RowHeight * EffectiveVisibleRows;
        var maximum = Math.Max(0, totalHeight - viewport);
        var current = EffectiveScrollTop(rows.Count);
        var next = Math.Clamp(current + args.DeltaY, 0, maximum);

        if (Math.Abs(next - current) < 0.5)
        {
            return;
        }

        _internalScrollTop = next;
        if (ScrollTopChanged.HasDelegate)
        {
            await ScrollTopChanged.InvokeAsync(next);
        }

        await InvokeAsync(StateHasChanged);
    }

    private IReadOnlyList<Emoji> FilterEmojis(IReadOnlyList<EmojiCategory> categories)
    {
        var source = new List<Emoji>();
        if (_activeCategory is null)
        {
            foreach (var category in categories)
            {
                source.AddRange(category.Emojis);
            }
        }
        else
        {
            foreach (var category in categories)
            {
                if (string.Equals(category.Id, _activeCategory, StringComparison.Ordinal))
                {
                    source.AddRange(category.Emojis);
                    break;
                }
            }
        }

        var query = _query.Trim();
        if (query.Length == 0)
        {
            return source;
        }

        var terms = query
            .ToLowerInvariant()
            .Replace(':', ' ')
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (terms.Length == 0)
        {
            return source;
        }

        var ranked = new List<(Emoji Emoji, int Score, int Index)>();
        for (var index = 0; index < source.Count; index++)
        {
            var score = ScoreSearch(source[index], terms, query);
            if (score > 0)
            {
                ranked.Add((source[index], score, index));
            }
        }

        ranked.Sort((left, right) =>
        {
            var byScore = right.Score.CompareTo(left.Score);
            return byScore != 0 ? byScore : left.Index.CompareTo(right.Index);
        });

        return ranked.Select(entry => entry.Emoji).ToArray();
    }

    private static int ScoreSearch(Emoji emoji, string[] terms, string rawQuery)
    {
        if (MatchesValue(emoji, rawQuery))
        {
            return 1000;
        }

        var name = emoji.Name.ToLowerInvariant();
        var shortcode = (emoji.Shortcode ?? string.Empty).ToLowerInvariant();
        var keywords = emoji.Keywords.Select(keyword => keyword.ToLowerInvariant()).ToArray();
        var total = 0;

        foreach (var term in terms)
        {
            var best = 0;
            if (name.Equals(term, StringComparison.Ordinal))
            {
                best = 100;
            }
            else if (name.StartsWith(term, StringComparison.Ordinal))
            {
                best = 75;
            }
            else if (name.Contains(term, StringComparison.Ordinal))
            {
                best = 35;
            }

            if (shortcode.Equals(term, StringComparison.Ordinal))
            {
                best = Math.Max(best, 100);
            }
            else if (shortcode.StartsWith(term, StringComparison.Ordinal))
            {
                best = Math.Max(best, 80);
            }
            else if (shortcode.Contains(term, StringComparison.Ordinal))
            {
                best = Math.Max(best, 30);
            }

            foreach (var keyword in keywords)
            {
                if (keyword.Equals(term, StringComparison.Ordinal))
                {
                    best = Math.Max(best, 60);
                }
                else if (keyword.StartsWith(term, StringComparison.Ordinal))
                {
                    best = Math.Max(best, 50);
                }
                else if (keyword.Contains(term, StringComparison.Ordinal))
                {
                    best = Math.Max(best, 20);
                }
            }

            if (best == 0)
            {
                return 0;
            }

            total += best;
        }

        return total;
    }

    private IReadOnlyList<IReadOnlyList<Emoji>> BuildRows(IReadOnlyList<Emoji> emojis)
    {
        var rows = new List<IReadOnlyList<Emoji>>();
        for (var index = 0; index < emojis.Count; index += ColumnCount)
        {
            var count = Math.Min(ColumnCount, emojis.Count - index);
            var row = new Emoji[count];
            for (var cell = 0; cell < count; cell++)
            {
                row[cell] = emojis[index + cell];
            }

            rows.Add(row);
        }

        return rows;
    }

    private double EffectiveScrollTop(int rowCount)
    {
        var maximum = Math.Max(0, (rowCount * RowHeight) - (RowHeight * EffectiveVisibleRows));
        var value = ScrollTopChanged.HasDelegate ? ScrollTop : _internalScrollTop;
        return double.IsFinite(value) ? Math.Clamp(value, 0, maximum) : 0;
    }

    private int FirstVisibleRow(int rowCount, double scroll) =>
        rowCount == 0
            ? 0
            : Math.Clamp((int)Math.Floor(scroll / RowHeight) - EffectiveOverscan, 0, rowCount - 1);

    private int LastVisibleRow(int rowCount, double scroll)
    {
        if (rowCount == 0)
        {
            return 0;
        }

        var visible = (int)Math.Ceiling((scroll + (RowHeight * EffectiveVisibleRows)) / RowHeight) + EffectiveOverscan;
        return Math.Clamp(visible, 0, rowCount - 1);
    }

    private string RowStyle(double top) =>
        string.Concat(
            "top: ",
            top.ToString(CultureInfo.InvariantCulture),
            "px; height: ",
            RowHeight.ToString(CultureInfo.InvariantCulture),
            "px; grid-template-columns: repeat(",
            ColumnCount.ToString(CultureInfo.InvariantCulture),
            ", minmax(0, 1fr));");

    private bool IsCategoryActive(string id) =>
        string.Equals(_activeCategory, id, StringComparison.Ordinal);

    private bool IsSelected(Emoji emoji) =>
        !string.IsNullOrEmpty(CurrentValue) && MatchesValue(emoji, CurrentValue!);

    private static bool MatchesValue(Emoji emoji, string value)
    {
        var normalized = Normalize(value);
        if (string.Equals(Normalize(emoji.Char), normalized, StringComparison.Ordinal))
        {
            return true;
        }

        if (emoji.SkinToneVariants is { } variants &&
            variants.Any(variant => string.Equals(Normalize(variant), normalized, StringComparison.Ordinal)))
        {
            return true;
        }

        return !string.IsNullOrEmpty(emoji.Shortcode) &&
               string.Equals($":{emoji.Shortcode}:", value.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalize(string value) => value.Replace("\uFE0F", string.Empty, StringComparison.Ordinal);

    private static EmojiSkinTone ToneFromInt(int value) => value switch
    {
        <= 0 => EmojiSkinTone.None,
        1 => EmojiSkinTone.Light,
        2 => EmojiSkinTone.MediumLight,
        3 => EmojiSkinTone.Medium,
        4 => EmojiSkinTone.MediumDark,
        _ => EmojiSkinTone.Dark,
    };

    private static string ToneLabel(EmojiSkinTone tone) => tone switch
    {
        EmojiSkinTone.Light => ShadcnLocalizer.Get("Light"),
        EmojiSkinTone.MediumLight => ShadcnLocalizer.Get("Medium-light"),
        EmojiSkinTone.Medium => ShadcnLocalizer.Get("Medium"),
        EmojiSkinTone.MediumDark => ShadcnLocalizer.Get("Medium-dark"),
        EmojiSkinTone.Dark => ShadcnLocalizer.Get("Dark"),
        _ => ShadcnLocalizer.Get("Default"),
    };

    private static string ToneGlyph(EmojiSkinTone tone) => tone switch
    {
        EmojiSkinTone.Light => "✋🏻",
        EmojiSkinTone.MediumLight => "✋🏼",
        EmojiSkinTone.Medium => "✋🏽",
        EmojiSkinTone.MediumDark => "✋🏾",
        EmojiSkinTone.Dark => "✋🏿",
        _ => "✋",
    };

    private string? ItemClasses(Emoji emoji) => Cx(
        "flex items-center justify-center rounded-md leading-none transition-colors",
        "hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring",
        IsSelected(emoji) ? "bg-accent" : null,
        Disabled ? "pointer-events-none opacity-50" : null);

    private static string? CategoryClasses(bool active) => Cx(
        "inline-flex h-7 shrink-0 items-center gap-1 rounded-md px-2 text-xs font-medium transition-colors",
        active ? "bg-muted text-foreground" : "text-muted-foreground hover:bg-accent hover:text-foreground");

    private string? ToneClasses(EmojiSkinTone tone) => Cx(
        "inline-flex size-6 items-center justify-center rounded-full border text-[10px] transition-colors",
        EffectiveTone == tone ? "border-ring bg-accent" : "border-transparent hover:bg-accent");

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _validationWatcher.Dispose();
        await Task.CompletedTask;
        GC.SuppressFinalize(this);
    }
}
