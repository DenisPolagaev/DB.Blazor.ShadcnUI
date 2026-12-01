namespace DB.Blazor.ShadcnUI;

/// <summary>
/// A focused port of <c>tailwind-merge</c>: it resolves the conflicts that shadcn/ui components
/// actually produce when a consumer overrides a class (<c>h-9</c> vs <c>h-12</c>,
/// <c>px-4</c> vs <c>px-8</c>, <c>bg-primary</c> vs <c>bg-secondary</c>, …).
/// </summary>
/// <remarks>
/// Conflicts are resolved per variant prefix, exactly like <c>tailwind-merge</c>:
/// <c>hover:bg-primary</c> never conflicts with <c>bg-secondary</c>, and <c>p-4</c> removes an
/// earlier <c>px-2</c> (a shorthand beats its longhands). A class the table does not know is
/// kept untouched — an unknown utility can never be dropped.
/// </remarks>
public static class TwMerge
{
    /// <summary>Merges a whitespace-separated class list; later classes win.</summary>
    public static string? Merge(string? classes)
    {
        if (string.IsNullOrWhiteSpace(classes))
        {
            return null;
        }

        var kept = new List<string>(16);
        var indexByGroup = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var token in classes.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var (variants, utility) = SplitVariants(token);
            var group = Classify(utility, out var conflictingGroups);
            var scope = variants.Length == 0 ? string.Empty : variants + "|";

            if (conflictingGroups is not null)
            {
                foreach (var conflicting in conflictingGroups)
                {
                    if (indexByGroup.Remove(scope + conflicting, out var index))
                    {
                        kept[index] = string.Empty;
                    }
                }
            }

            if (indexByGroup.TryGetValue(scope + group, out var previous))
            {
                kept[previous] = string.Empty;
            }

            indexByGroup[scope + group] = kept.Count;
            kept.Add(token);
        }

        return string.Join(' ', kept.Where(static value => value.Length > 0));
    }

    private static (string Variants, string Utility) SplitVariants(string token)
    {
        var depth = 0;
        for (var i = token.Length - 1; i >= 0; i--)
        {
            var c = token[i];
            if (c is ']' or ')')
            {
                depth++;
            }
            else if (c is '[' or '(')
            {
                depth--;
            }
            else if (c == ':' && depth == 0)
            {
                return (token[..i], token[(i + 1)..]);
            }
        }

        return (string.Empty, token);
    }

    /// <summary>
    /// Matches <c>prefix</c> or <c>prefix-…</c> without allocating: the previous implementation
    /// built <c>prefix + "-"</c> for every probe, which is the single largest source of garbage in
    /// the merge (a component class list probes this method dozens of times per token).
    /// </summary>
    private static bool HasPrefix(string value, string prefix)
    {
        var span = value.AsSpan();
        return span.StartsWith(prefix.AsSpan(), StringComparison.Ordinal)
            && (span.Length == prefix.Length || span[prefix.Length] == '-');
    }

    /// <summary>
    /// Returns the part after <c>prefix-</c>, or <see langword="null"/> when the token is the bare
    /// <paramref name="prefix"/> (for example <c>ring</c>). Slicing a bare prefix used to throw
    /// <see cref="ArgumentOutOfRangeException"/>.
    /// </summary>
    private static string? Rest(string value, string prefix) =>
        value.Length > prefix.Length ? value[(prefix.Length + 1)..] : null;

    /// <summary>True for the shadow utilities that set a size rather than a colour.</summary>
    private static bool IsShadowSize(string rest) =>
        rest is "2xs" or "xs" or "sm" or "md" or "lg" or "xl" or "2xl" or "none" or "inner"
        || (rest.StartsWith('[') && !rest.Contains("color", StringComparison.Ordinal));

    private static string Classify(string utility, out string[]? conflicts)
    {
        conflicts = null;

        var value = utility;
        if (value.EndsWith('!'))
        {
            value = value[..^1];
        }

        if (value.StartsWith('-'))
        {
            value = value[1..];
        }

        // ---- exact utilities: display, position, visibility -------------------------------
        switch (value)
        {
            case "flex":
            case "grid":
            case "block":
            case "inline":
            case "inline-block":
            case "inline-flex":
            case "inline-grid":
            case "inline-table":
            case "table":
            case "table-row":
            case "table-cell":
            case "table-caption":
            case "flow-root":
            case "contents":
            case "hidden":
                return "display";
            case "static":
            case "fixed":
            case "absolute":
            case "relative":
            case "sticky":
                return "position";
            case "visible":
            case "invisible":
            case "collapse":
                return "visibility";
            case "sr-only":
            case "not-sr-only":
                return "sr";
            case "truncate":
                return "text-overflow";
            case "container":
                return "container";
            case "antialiased":
            case "subpixel-antialiased":
                return "font-smoothing";
            case "transform":
            case "transform-cpu":
            case "transform-gpu":
            case "transform-none":
                return "transform";
            case "filter":
            case "filter-none":
                return "filter";
            case "border":
                conflicts = ["border-w-x", "border-w-y", "border-w-t", "border-w-r", "border-w-b", "border-w-l", "border-w-s", "border-w-e"];
                return "border-width";
        }

        // ---- border ------------------------------------------------------------------------
        if (HasPrefix(value, "border"))
        {
            var rest = Rest(value, "border") ?? string.Empty;
            return ClassifyBorder(rest, out conflicts);
        }

        // ---- divide ------------------------------------------------------------------------
        if (HasPrefix(value, "divide"))
        {
            var rest = Rest(value, "divide");
            if (rest is null)
            {
                return "u:" + value;
            }

            if (rest is "solid" or "dashed" or "dotted" or "double" or "none")
            {
                return "divide-style";
            }

            if (rest is "x" or "y" || rest.StartsWith('x') || rest.StartsWith('y') || int.TryParse(rest, out _))
            {
                return rest.StartsWith('x') ? "divide-x" : rest.StartsWith('y') ? "divide-y" : "divide-width";
            }

            return "divide-color";
        }

        // ---- text --------------------------------------------------------------------------
        if (HasPrefix(value, "text"))
        {
            var rest = Rest(value, "text");
            if (rest is null)
            {
                return "u:" + value;
            }

            return rest switch
            {
                "xs" or "sm" or "base" or "lg" or "xl" or "2xl" or "3xl" or "4xl" or "5xl" or "6xl" or "7xl" or "8xl" or "9xl" => "text-size",
                "left" or "center" or "right" or "justify" or "start" or "end" => "text-align",
                "wrap" or "nowrap" or "balance" or "pretty" => "text-wrap",
                "ellipsis" or "clip" => "text-overflow",
                _ when rest.StartsWith('[') && !rest.Contains("color", StringComparison.Ordinal) => "text-size",
                _ => "text-color",
            };
        }

        // ---- font / leading / tracking -------------------------------------------------------
        if (HasPrefix(value, "font"))
        {
            var rest = Rest(value, "font");
            if (rest is null)
            {
                return "u:" + value;
            }

            return rest is "thin" or "extralight" or "light" or "normal" or "medium" or "semibold" or "bold" or "extrabold" or "black"
                ? "font-weight"
                : "font-family";
        }

        if (HasPrefix(value, "leading"))
        {
            return "leading";
        }

        if (HasPrefix(value, "tracking"))
        {
            return "tracking";
        }

        // ---- backgrounds ---------------------------------------------------------------------
        if (HasPrefix(value, "bg"))
        {
            var rest = Rest(value, "bg");
            if (rest is null)
            {
                return "u:" + value;
            }

            if (rest is "fixed" or "local" or "scroll")
            {
                return "bg-attachment";
            }

            if (rest is "cover" or "contain" or "auto")
            {
                return "bg-size";
            }

            if (rest is "bottom" or "center" or "left" or "right" or "top" or "left-bottom" or "left-top" or "right-bottom" or "right-top")
            {
                return "bg-position";
            }

            if (rest.StartsWith("no-repeat", StringComparison.Ordinal) || rest is "repeat" or "repeat-x" or "repeat-y" or "repeat-round" or "repeat-space")
            {
                return "bg-repeat";
            }

            if (rest is "none" || rest.StartsWith("gradient-", StringComparison.Ordinal))
            {
                return "bg-image";
            }

            if (rest.StartsWith("clip-", StringComparison.Ordinal))
            {
                return "bg-clip";
            }

            if (rest.StartsWith("origin-", StringComparison.Ordinal))
            {
                return "bg-origin";
            }

            if (rest.StartsWith("blend-", StringComparison.Ordinal))
            {
                return "bg-blend";
            }

            if (rest.StartsWith("[url", StringComparison.Ordinal) || rest.StartsWith("image-", StringComparison.Ordinal))
            {
                return "bg-image";
            }

            if (rest.StartsWith("[length", StringComparison.Ordinal) || rest.StartsWith("[size", StringComparison.Ordinal))
            {
                return "bg-size";
            }

            if (rest.StartsWith("[position", StringComparison.Ordinal))
            {
                return "bg-position";
            }

            return "bg-color";
        }

        // ---- rounding ----------------------------------------------------------------------
        if (value == "rounded")
        {
            conflicts = ["rounded-t", "rounded-r", "rounded-b", "rounded-l", "rounded-tl", "rounded-tr", "rounded-br", "rounded-bl", "rounded-s", "rounded-e", "rounded-ss", "rounded-se", "rounded-es", "rounded-ee"];
            return "rounded";
        }

        if (HasPrefix(value, "rounded"))
        {
            var rest = Rest(value, "rounded") ?? string.Empty;
            if (rest is "t" or "r" or "b" or "l" or "tl" or "tr" or "br" or "bl" or "s" or "e" or "ss" or "se" or "es" or "ee")
            {
                return "rounded-" + rest;
            }

            return "rounded";
        }

        // ---- elevation, focus rings, outline ------------------------------------------------
        if (HasPrefix(value, "shadow"))
        {
            // tailwind-merge keeps the shadow size and the shadow colour in separate groups:
            // `shadow-sm shadow-red-500` must keep both declarations.
            if (value == "shadow")
            {
                return "shadow";
            }

            var rest = Rest(value, "shadow");
            return rest is not null && IsShadowSize(rest) ? "shadow" : "shadow-color";
        }

        if (HasPrefix(value, "ring-offset"))
        {
            var rest = Rest(value, "ring-offset");
            if (rest is null)
            {
                return "u:" + value;
            }

            return int.TryParse(rest, out _) || rest.StartsWith('[') && !rest.Contains("color", StringComparison.Ordinal)
                ? "ring-offset-width"
                : "ring-offset-color";
        }

        if (HasPrefix(value, "ring"))
        {
            // A bare `ring` is a valid Tailwind v4 utility (1px width); the old code sliced past
            // the end of the string. `ring-inset` is its own group, not a width.
            if (value == "ring")
            {
                return "ring-width";
            }

            var rest = Rest(value, "ring");
            if (rest is null)
            {
                return "u:" + value;
            }

            if (rest == "inset")
            {
                return "ring-inset";
            }

            if (rest is "0" or "1" or "2" or "4" or "8" || int.TryParse(rest, out _))
            {
                return "ring-width";
            }

            if (rest.StartsWith('[') && !rest.Contains("color", StringComparison.Ordinal))
            {
                return "ring-width";
            }

            return "ring-color";
        }

        if (HasPrefix(value, "outline"))
        {
            // Bare `outline` is valid in Tailwind v4 (solid outline style); `outline-offset-*`
            // is a separate group from the outline colour.
            if (value == "outline")
            {
                return "outline-style";
            }

            var rest = Rest(value, "outline");
            if (rest is null)
            {
                return "u:" + value;
            }

            if (rest.StartsWith("offset-", StringComparison.Ordinal))
            {
                return "outline-offset";
            }

            if (rest is "none" or "hidden" or "dashed" or "dotted" or "double" or "solid")
            {
                return "outline-style";
            }

            if (int.TryParse(rest, out _) || rest.StartsWith('[') && !rest.Contains("color", StringComparison.Ordinal))
            {
                return "outline-width";
            }

            return "outline-color";
        }

        // ---- layout -------------------------------------------------------------------------
        if (HasPrefix(value, "inset"))
        {
            // All-sides and per-axis inset are distinct groups: a later `inset-*` replaces the
            // axes, while a later `inset-x-*` only overrides the x half and both stay.
            var rest = Rest(value, "inset");
            if (rest is null)
            {
                return "u:" + value;
            }

            if (rest.StartsWith("x-", StringComparison.Ordinal))
            {
                return "inset-x";
            }

            if (rest.StartsWith("y-", StringComparison.Ordinal))
            {
                return "inset-y";
            }

            conflicts = ["inset-x", "inset-y"];
            return "inset";
        }

        if (HasPrefix(value, "translate"))
        {
            var rest = Rest(value, "translate");
            if (rest is null)
            {
                return "u:" + value;
            }

            return rest.StartsWith('x') ? "translate-x" : rest.StartsWith('y') ? "translate-y" : "translate";
        }

        if (HasPrefix(value, "scale"))
        {
            var rest = Rest(value, "scale");
            if (rest is null)
            {
                return "u:" + value;
            }

            return rest.StartsWith('x') ? "scale-x" : rest.StartsWith('y') ? "scale-y" : "scale";
        }

        if (HasPrefix(value, "skew"))
        {
            var rest = Rest(value, "skew");
            if (rest is null)
            {
                return "u:" + value;
            }

            return rest.StartsWith('x') ? "skew-x" : rest.StartsWith('y') ? "skew-y" : "skew";
        }

        if (HasPrefix(value, "flex"))
        {
            var rest = Rest(value, "flex") ?? string.Empty;
            return rest is "row" or "row-reverse" or "col" or "col-reverse"
                ? "flex-direction"
                : rest is "wrap" or "wrap-reverse" or "nowrap"
                    ? "flex-wrap"
                    : "flex";
        }

        if (HasPrefix(value, "grow"))
        {
            return "grow";
        }

        if (HasPrefix(value, "shrink"))
        {
            return "shrink";
        }

        if (HasPrefix(value, "grid-cols"))
        {
            return "grid-cols";
        }

        if (HasPrefix(value, "grid-rows"))
        {
            return "grid-rows";
        }

        if (HasPrefix(value, "grid-flow"))
        {
            return "grid-flow";
        }

        if (HasPrefix(value, "auto-cols"))
        {
            return "auto-cols";
        }

        if (HasPrefix(value, "auto-rows"))
        {
            return "auto-rows";
        }

        if (HasPrefix(value, "col"))
        {
            return value.StartsWith("col-start", StringComparison.Ordinal) ? "col-start"
                : value.StartsWith("col-end", StringComparison.Ordinal) ? "col-end"
                : "col";
        }

        if (HasPrefix(value, "row"))
        {
            return value.StartsWith("row-start", StringComparison.Ordinal) ? "row-start"
                : value.StartsWith("row-end", StringComparison.Ordinal) ? "row-end"
                : "row";
        }

        if (HasPrefix(value, "gap"))
        {
            var rest = Rest(value, "gap");
            if (rest is null)
            {
                return "u:" + value;
            }

            if (rest.StartsWith('x'))
            {
                return "gap-x";
            }

            if (rest.StartsWith('y'))
            {
                return "gap-y";
            }

            conflicts = ["gap-x", "gap-y"];
            return "gap";
        }

        if (HasPrefix(value, "space-x"))
        {
            return "space-x";
        }

        if (HasPrefix(value, "space-y"))
        {
            return "space-y";
        }

        if (HasPrefix(value, "items"))
        {
            return "items";
        }

        if (HasPrefix(value, "justify-items"))
        {
            return "justify-items";
        }

        if (HasPrefix(value, "justify-self"))
        {
            return "justify-self";
        }

        if (HasPrefix(value, "justify"))
        {
            return "justify";
        }

        if (HasPrefix(value, "place-items"))
        {
            return "place-items";
        }

        if (HasPrefix(value, "place-content"))
        {
            return "place-content";
        }

        if (HasPrefix(value, "place-self"))
        {
            return "place-self";
        }

        if (HasPrefix(value, "content"))
        {
            return "content";
        }

        if (HasPrefix(value, "self"))
        {
            return "self";
        }

        if (HasPrefix(value, "order"))
        {
            return "order";
        }

        if (HasPrefix(value, "overflow"))
        {
            return value.StartsWith("overflow-x", StringComparison.Ordinal) ? "overflow-x"
                : value.StartsWith("overflow-y", StringComparison.Ordinal) ? "overflow-y"
                : "overflow";
        }

        if (HasPrefix(value, "overscroll"))
        {
            return "overscroll";
        }

        if (HasPrefix(value, "object"))
        {
            var rest = Rest(value, "object");
            if (rest is null)
            {
                return "u:" + value;
            }

            return rest is "contain" or "cover" or "fill" or "none" or "scale-down" ? "object-fit" : "object-position";
        }

        if (HasPrefix(value, "whitespace"))
        {
            return "whitespace";
        }

        if (HasPrefix(value, "break"))
        {
            return value.StartsWith("break-inside", StringComparison.Ordinal) ? "break-inside"
                : value.StartsWith("break-before", StringComparison.Ordinal) ? "break-before"
                : value.StartsWith("break-after", StringComparison.Ordinal) ? "break-after"
                : "word-break";
        }

        if (HasPrefix(value, "align"))
        {
            return "vertical-align";
        }

        if (HasPrefix(value, "table"))
        {
            return "table-layout";
        }

        if (HasPrefix(value, "line-clamp"))
        {
            return "line-clamp";
        }

        if (HasPrefix(value, "aspect"))
        {
            return "aspect";
        }

        if (HasPrefix(value, "cursor"))
        {
            return "cursor";
        }

        if (HasPrefix(value, "select"))
        {
            return "user-select";
        }

        if (HasPrefix(value, "pointer-events"))
        {
            return "pointer-events";
        }

        if (HasPrefix(value, "resize"))
        {
            return "resize";
        }

        if (HasPrefix(value, "appearance"))
        {
            return "appearance";
        }

        if (HasPrefix(value, "touch"))
        {
            return "touch";
        }

        if (HasPrefix(value, "will-change"))
        {
            return "will-change";
        }

        if (HasPrefix(value, "fill"))
        {
            return "fill";
        }

        if (HasPrefix(value, "stroke"))
        {
            var rest = Rest(value, "stroke");
            if (rest is null)
            {
                return "u:" + value;
            }

            return int.TryParse(rest, out _) ? "stroke-width" : "stroke";
        }

        if (HasPrefix(value, "list"))
        {
            var rest = Rest(value, "list");
            if (rest is null)
            {
                return "u:" + value;
            }

            return rest is "none" or "disc" or "decimal" ? "list-style" : "list-position";
        }

        if (HasPrefix(value, "animate"))
        {
            return "animate";
        }

        if (HasPrefix(value, "transition"))
        {
            return "transition";
        }

        if (HasPrefix(value, "duration"))
        {
            return "duration";
        }

        if (HasPrefix(value, "delay"))
        {
            return "delay";
        }

        if (HasPrefix(value, "ease"))
        {
            return "ease";
        }

        if (HasPrefix(value, "opacity"))
        {
            return "opacity";
        }

        if (HasPrefix(value, "z"))
        {
            return "z-index";
        }

        if (HasPrefix(value, "origin"))
        {
            return "transform-origin";
        }

        if (HasPrefix(value, "rotate"))
        {
            return "rotate";
        }

        if (HasPrefix(value, "columns"))
        {
            return "columns";
        }

        if (HasPrefix(value, "float"))
        {
            return "float";
        }

        if (HasPrefix(value, "clear"))
        {
            return "clear";
        }

        if (HasPrefix(value, "top") || HasPrefix(value, "right") || HasPrefix(value, "bottom")
            || HasPrefix(value, "left") || HasPrefix(value, "start") || HasPrefix(value, "end"))
        {
            return "position-" + value.Split('-')[0];
        }

        // ---- spacing scale -----------------------------------------------------------------
        if (value is "p" or "m"
            || (value.Length > 2 && value[0] is 'p' or 'm' && value[1] == '-'))
        {
            conflicts = value[0] == 'p'
                ? ["px", "py", "pt", "pr", "pb", "pl", "ps", "pe"]
                : ["mx", "my", "mt", "mr", "mb", "ml", "ms", "me"];
            return value[0] == 'p' ? "p" : "m";
        }

        if (value.Length >= 2
            && value[0] is 'p' or 'm'
            && value[1] is 'x' or 'y' or 't' or 'r' or 'b' or 'l' or 's' or 'e'
            && (value.Length == 2 || value[2] is '-' or '['))
        {
            var kind = value[0] == 'p' ? "p" : "m";
            var side = value[1].ToString();
            conflicts = (kind, value[1]) switch
            {
                ("p", 'x') => ["pl", "pr", "ps", "pe"],
                ("p", 'y') => ["pt", "pb"],
                ("m", 'x') => ["ml", "mr", "ms", "me"],
                ("m", 'y') => ["mt", "mb"],
                _ => null,
            };

            return kind + side;
        }

        if (HasPrefix(value, "w"))
        {
            return "w";
        }

        if (HasPrefix(value, "h"))
        {
            return "h";
        }

        if (HasPrefix(value, "size"))
        {
            return "size";
        }

        if (HasPrefix(value, "min-w"))
        {
            return "min-w";
        }

        if (HasPrefix(value, "min-h"))
        {
            return "min-h";
        }

        if (HasPrefix(value, "max-w"))
        {
            return "max-w";
        }

        if (HasPrefix(value, "max-h"))
        {
            return "max-h";
        }

        if (HasPrefix(value, "basis"))
        {
            return "basis";
        }

        if (HasPrefix(value, "sr"))
        {
            return "sr";
        }

        return "u:" + value;
    }

    private static string ClassifyBorder(string rest, out string[]? conflicts)
    {
        conflicts = null;

        if (rest.Length == 0)
        {
            conflicts = ["border-w-x", "border-w-y", "border-w-t", "border-w-r", "border-w-b", "border-w-l", "border-w-s", "border-w-e"];
            return "border-width";
        }

        if (int.TryParse(rest, out _) || rest.StartsWith('[') && !rest.Contains("color", StringComparison.Ordinal))
        {
            conflicts = ["border-w-x", "border-w-y", "border-w-t", "border-w-r", "border-w-b", "border-w-l", "border-w-s", "border-w-e"];
            return "border-width";
        }

        if (rest is "solid" or "dashed" or "dotted" or "double" or "hidden" or "none")
        {
            return "border-style";
        }

        var side = rest[0];
        if (side is 'x' or 'y' or 't' or 'r' or 'b' or 'l' or 's' or 'e')
        {
            if (rest.Length == 1 || char.IsDigit(rest[1]) || rest[1] == '[')
            {
                return "border-w-" + side;
            }
        }

        return "border-color";
    }
}
