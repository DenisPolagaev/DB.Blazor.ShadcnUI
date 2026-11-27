namespace DB.Blazor.ShadcnUI.Components;

/// <summary>React DayPicker's <c>mode</c> — the three selection models the shadcn/ui examples use.</summary>
public enum CalendarMode
{
    /// <summary><c>mode="single"</c>: one date; clicking the selected date clears the selection.</summary>
    Single,
    /// <summary><c>mode="multiple"</c>: a set of dates; clicking a date toggles its membership.</summary>
    Multiple,
    /// <summary><c>mode="range"</c>: a <see cref="CalendarRange"/> picked with two clicks.</summary>
    Range,
}

/// <summary>React DayPicker's <c>captionLayout</c>.</summary>
public enum CalendarCaptionLayout
{
    /// <summary><c>captionLayout="label"</c>: a static month/year label (the shadcn/ui default).</summary>
    Label,
    /// <summary><c>captionLayout="dropdown"</c>: month and year <c>&lt;select&gt;</c>s over that label.</summary>
    Dropdown,
}

/// <summary>
/// React DayPicker's <c>DateRange</c>: <c>From</c> is set alone while the user is picking the second
/// end, so <c>From</c> with a <c>null</c> <c>To</c> is a valid, visible state.
/// </summary>
public readonly record struct CalendarRange(DateOnly? From, DateOnly? To)
{
    /// <summary>An empty range: nothing picked yet.</summary>
    public CalendarRange()
        : this(null, null)
    {
    }

    /// <summary>A range that still waits for its second end.</summary>
    public CalendarRange(DateOnly from)
        : this(from, null)
    {
    }

    /// <summary>True when neither end is set.</summary>
    public bool IsEmpty => From is null && To is null;
}

/// <summary>
/// The C# port of the <c>classNames</c> map in the <c>nova</c> style's <c>calendar.tsx</c>. Every
/// string is copied verbatim from the tsx — including the <c>rdp-*</c> tokens that come from
/// <c>getDefaultClassNames()</c>, because the root's
/// <c>rtl:**:[.rdp-button_next&gt;svg]:rotate-180</c> utilities only match if the nav buttons still
/// carry <c>rdp-button_previous</c>/<c>rdp-button_next</c>.
/// </summary>
public static class CalendarVariants
{
    /// <summary>
    /// The DayPicker root: the <c>className</c> prop of the tsx plus <c>classNames.root</c>
    /// (<c>w-fit</c> and <c>rdp-root</c>).
    /// </summary>
    public const string Root =
        "cn-calendar group/calendar bg-background in-data-[slot=card-content]:bg-transparent " +
        "in-data-[slot=popover-content]:bg-transparent " +
        "rtl:**:[.rdp-button_next>svg]:rotate-180 rtl:**:[.rdp-button_previous>svg]:rotate-180 " +
        "w-fit rdp-root";

    /// <summary><c>classNames.months</c> — one row of 1–2 month grids.</summary>
    public const string Months = "relative flex flex-col gap-4 md:flex-row rdp-months";

    /// <summary><c>classNames.month</c>.</summary>
    public const string Month = "flex w-full flex-col gap-4 rdp-month";

    /// <summary><c>classNames.nav</c> — one previous/next pair spanning every month.</summary>
    public const string Nav = "absolute inset-x-0 top-0 flex w-full items-center justify-between gap-1 rdp-nav";

    /// <summary>The <c>classNames.button_previous</c> tail, appended to <c>buttonVariants({ variant })</c>.</summary>
    public const string PreviousButton = "size-(--cell-size) p-0 select-none aria-disabled:opacity-50 rdp-button_previous";

    /// <summary>The <c>classNames.button_next</c> tail, appended to <c>buttonVariants({ variant })</c>.</summary>
    public const string NextButton = "size-(--cell-size) p-0 select-none aria-disabled:opacity-50 rdp-button_next";

    /// <summary><c>classNames.month_caption</c> — the row the nav buttons float over.</summary>
    public const string MonthCaption =
        "flex h-(--cell-size) w-full items-center justify-center px-(--cell-size) rdp-month_caption";

    /// <summary><c>classNames.dropdowns</c>.</summary>
    public const string Dropdowns =
        "flex h-(--cell-size) w-full items-center justify-center gap-1.5 text-sm font-medium rdp-dropdowns";

    /// <summary><c>classNames.dropdown_root</c> — the positioned wrapper of one invisible select.</summary>
    public const string DropdownRoot = "cn-calendar-dropdown-root relative rounded-(--cell-radius) rdp-dropdown_root";

    /// <summary><c>classNames.dropdown</c> — the transparent native select that covers its root.</summary>
    public const string Dropdown = "absolute inset-0 bg-popover opacity-0 rdp-dropdown";

    /// <summary><c>classNames.caption_label</c> for <c>captionLayout="label"</c>.</summary>
    public const string CaptionLabel = "font-medium select-none cn-calendar-caption text-sm rdp-caption_label";

    /// <summary><c>classNames.caption_label</c> for <c>captionLayout="dropdown"</c>.</summary>
    public const string CaptionLabelDropdown =
        "font-medium select-none cn-calendar-caption-label flex items-center gap-1 rounded-(--cell-radius) text-sm " +
        "[&>svg]:size-3.5 [&>svg]:text-muted-foreground rdp-caption_label";

    /// <summary><c>classNames.month_grid</c> — the <c>role="grid"</c> table.</summary>
    public const string MonthGrid = "w-full border-collapse rdp-month_grid";

    /// <summary><c>classNames.weekdays</c>.</summary>
    public const string Weekdays = "flex rdp-weekdays";

    /// <summary><c>classNames.weekday</c>.</summary>
    public const string Weekday =
        "flex-1 rounded-(--cell-radius) text-[0.8rem] font-normal text-muted-foreground select-none rdp-weekday";

    /// <summary><c>classNames.week</c>.</summary>
    public const string Week = "mt-2 flex w-full rdp-week";

    /// <summary><c>classNames.week_number_header</c>.</summary>
    public const string WeekNumberHeader = "w-(--cell-size) select-none rdp-week_number_header";

    /// <summary><c>classNames.week_number</c>.</summary>
    public const string WeekNumber = "text-[0.8rem] text-muted-foreground select-none rdp-week_number";

    /// <summary><c>classNames.range_start</c>.</summary>
    public const string RangeStart =
        "relative isolate z-0 rounded-l-(--cell-radius) bg-muted after:absolute after:inset-y-0 after:right-0 " +
        "after:w-4 after:bg-muted rdp-range_start";

    /// <summary><c>classNames.range_middle</c>.</summary>
    public const string RangeMiddle = "rounded-none rdp-range_middle";

    /// <summary><c>classNames.range_end</c>.</summary>
    public const string RangeEnd =
        "relative isolate z-0 rounded-r-(--cell-radius) bg-muted after:absolute after:inset-y-0 after:left-0 " +
        "after:w-4 after:bg-muted rdp-range_end";

    /// <summary><c>classNames.today</c>.</summary>
    public const string Today =
        "rounded-(--cell-radius) bg-muted text-foreground data-[selected=true]:rounded-none rdp-today";

    /// <summary><c>classNames.outside</c>.</summary>
    public const string Outside = "text-muted-foreground aria-selected:text-muted-foreground rdp-outside";

    /// <summary><c>classNames.disabled</c>.</summary>
    public const string Disabled = "text-muted-foreground opacity-50 rdp-disabled";

    /// <summary><c>classNames.hidden</c> — an outside day with <c>showOutsideDays={false}</c>.</summary>
    public const string Hidden = "invisible rdp-hidden";

    /// <summary>DayPicker's default <c>selected</c> class; the tsx does not override it.</summary>
    public const string SelectedDay = "rdp-selected";

    /// <summary>DayPicker's default <c>focused</c> class, consumed by <c>group-data-[focused=true]/day</c>.</summary>
    public const string FocusedDay = "rdp-focused";

    private const string DayBase =
        "group/day relative aspect-square h-full w-full rounded-(--cell-radius) p-0 text-center select-none " +
        "[&:last-child[data-selected=true]_button]:rounded-r-(--cell-radius) ";

    /// <summary>
    /// <c>classNames.day</c> — the <c>&lt;td&gt;</c>. The first/last rounding of a multi-day range
    /// depends on whether the week-number column takes the first cell, exactly like the tsx.
    /// </summary>
    public static string Day(bool showWeekNumber) => Cn.Join(
        DayBase,
        showWeekNumber
            ? "[&:nth-child(2)[data-selected=true]_button]:rounded-l-(--cell-radius)"
            : "[&:first-child[data-selected=true]_button]:rounded-l-(--cell-radius)",
        "rdp-day")!;

    /// <summary>
    /// The <c>CalendarDayButton</c> class list: the tsx's long conditional list plus the
    /// <c>defaultClassNames.day</c> and <c>rdp-day_button</c> tokens DayPicker passes to its
    /// <c>DayButton</c>. Rendered through the shadcn <c>Button</c> (<c>ghost</c>/<c>icon</c>).
    /// </summary>
    /// <remarks>
    /// The generic <c>rounded-(--cell-radius)</c> follows its side-specific twin in each
    /// <c>data-[range-*]</c> scope on purpose: the port's <c>TwMerge</c> classifies
    /// <c>rounded-r-(--cell-radius)</c> as the generic <c>rounded</c> group (the parenthesised value
    /// is not a side), so writing them in the tsx order would drop the generic token and leave the
    /// inner corners of a range end square. Both radius values are identical, so this order renders
    /// exactly what the tsx renders.
    /// </remarks>
    public const string DayButton =
        "cn-calendar-day-button relative isolate z-10 flex aspect-square size-auto w-full min-w-(--cell-size) " +
        "flex-col gap-1 border-0 leading-none font-normal " +
        "group-data-[focused=true]/day:relative group-data-[focused=true]/day:z-10 " +
        "group-data-[focused=true]/day:border-ring group-data-[focused=true]/day:ring-[3px] " +
        "group-data-[focused=true]/day:ring-ring/50 " +
        "data-[range-end=true]:rounded-r-(--cell-radius) data-[range-end=true]:rounded-(--cell-radius) " +
        "data-[range-end=true]:bg-primary data-[range-end=true]:text-primary-foreground " +
        "data-[range-middle=true]:rounded-none data-[range-middle=true]:bg-muted " +
        "data-[range-middle=true]:text-foreground " +
        "data-[range-start=true]:rounded-l-(--cell-radius) data-[range-start=true]:rounded-(--cell-radius) " +
        "data-[range-start=true]:bg-primary data-[range-start=true]:text-primary-foreground " +
        "data-[selected-single=true]:bg-primary data-[selected-single=true]:text-primary-foreground " +
        "dark:hover:text-foreground [&>span]:text-xs [&>span]:opacity-70 " +
        "rdp-day rdp-day_button";
}

/// <summary>The lowercase <c>data-mode</c> values DayPicker writes on its root element.</summary>
public static class CalendarModeExtensions
{
    /// <summary>Returns DayPicker's <c>mode</c> value: <c>single</c>, <c>multiple</c> or <c>range</c>.</summary>
    /// <param name="mode">The selection model.</param>
    public static string ToDataValue(this CalendarMode mode) => mode switch
    {
        CalendarMode.Multiple => "multiple",
        CalendarMode.Range => "range",
        _ => "single",
    };
}
