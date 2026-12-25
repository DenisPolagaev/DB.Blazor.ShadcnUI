using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Demo.Client.Docs;

/// <summary>
/// One row of a generated API table (a parameter, an event or a service property).
/// </summary>
/// <param name="Name">The member name as it is written in Razor.</param>
/// <param name="Type">The friendly C# type (<c>EventCallback&lt;string&gt;</c>, <c>RenderFragment?</c>).</param>
/// <param name="Default">The value a fresh instance reports, or <c>null</c> when it is the type default.</param>
/// <param name="Summary">The XML doc summary, as safe HTML.</param>
/// <param name="Required"><c>true</c> when the parameter is marked <see cref="EditorRequiredAttribute"/>.</param>
/// <param name="Inherited"><c>true</c> when the member is declared by a base class (<c>ShadcnComponent</c>).</param>
public sealed record ApiMember(
    string Name,
    string Type,
    string? Default,
    string? Summary,
    bool Required,
    bool Inherited);

/// <summary>One public method of a service type, with its XML doc summary.</summary>
public sealed record ApiMethod(string Name, string Signature, string? Summary);

/// <summary>
/// The documentation of one public type: a component (its parameters and events) or a service (its
/// properties and methods). Everything is read from the built library — parameters by reflection,
/// descriptions from the library's XML documentation — so a docs page never drifts from the API.
/// </summary>
public sealed record ApiType(
    string Name,
    string DisplayName,
    string? Summary,
    string? Remarks,
    IReadOnlyList<ApiMember> Parameters,
    IReadOnlyList<ApiMember> Events,
    IReadOnlyList<ApiMember> Properties,
    IReadOnlyList<ApiMethod> Methods,
    bool IsComponent)
{
    /// <summary>The number of documented members, used to order the parts of a family.</summary>
    public int MemberCount => Parameters.Count + Events.Count + Properties.Count + Methods.Count;
}

/// <summary>
/// Builds <see cref="ApiType"/> descriptions from the shipped assembly. The type summaries come
/// from <c>DB.Blazor.ShadcnUI.xml</c>, which the demo project embeds at build time (see the
/// <c>EmbedShadcnDocumentation</c> target); when the resource is missing the tables still render,
/// just without prose.
/// </summary>
public static class ComponentApi
{
    private static readonly ConcurrentDictionary<Type, ApiType> Cache = new();

    private static readonly Lazy<IReadOnlyDictionary<string, XElement>> Documentation = new(LoadDocumentation);

    /// <summary>The documented view of <paramref name="type"/>; cached for the lifetime of the app.</summary>
    public static ApiType For(Type type) => Cache.GetOrAdd(type, Build);

    /// <summary>Resolves a component by its simple name (<c>Rating</c>), or <c>null</c>.</summary>
    public static Type? Resolve(string name)
    {
        var library = typeof(ShadcnComponent).Assembly;
        return library.GetType($"DB.Blazor.ShadcnUI.Components.{name}", throwOnError: false)
            ?? library.GetType($"DB.Blazor.ShadcnUI.{name}", throwOnError: false);
    }

    private static ApiType Build(Type type)
    {
        var isComponent = typeof(IComponent).IsAssignableFrom(type);
        var summary = ToHtml(SummaryOf($"T:{DocName(type)}"));
        var remarks = ToHtml(RemarksOf($"T:{DocName(type)}"));

        if (!isComponent)
        {
            var (properties, methods) = BuildService(type);
            return new ApiType(
                type.Name,
                DisplayName(type),
                summary,
                remarks,
                [],
                [],
                properties,
                methods,
                IsComponent: false);
        }

        var instance = CreateInstance(type);
        var parameters = new List<ApiMember>();
        var events = new List<ApiMember>();

        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetCustomAttribute<ParameterAttribute>() is null)
            {
                continue;
            }

            if (property.GetCustomAttribute<CascadingParameterAttribute>() is not null)
            {
                continue;
            }

            // `@bind` plumbing (ValueExpression, CheckedExpression, …) is a compiler detail, not
            // an API a docs reader writes.
            if (property.PropertyType.IsGenericType
                && property.PropertyType.GetGenericTypeDefinition() == typeof(System.Linq.Expressions.Expression<>))
            {
                continue;
            }

            var member = BuildMember(type, property, instance);
            if (IsEventCallback(property.PropertyType))
            {
                events.Add(member);
            }
            else
            {
                parameters.Add(member);
            }
        }

        return new ApiType(
            type.Name,
            DisplayName(type),
            summary,
            remarks,
            Order(parameters),
            Order(events),
            [],
            [],
            IsComponent: true);
    }

    private static (IReadOnlyList<ApiMember> Properties, IReadOnlyList<ApiMethod> Methods) BuildService(Type type)
    {
        object? instance = null;
        if (type.IsInterface || type.IsAbstract)
        {
            // The docs map points at the interface (it owns the XML docs); the implementation gives
            // the defaults. Try the conventional `Shadcn<Interface>` name first.
            instance = CreateInstance(Resolve(type.Name.TrimStart('I')) ?? type);
        }
        else
        {
            instance = CreateInstance(type);
        }

        var properties = new List<ApiMember>();
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanRead || property.GetIndexParameters().Length > 0)
            {
                continue;
            }

            properties.Add(BuildMember(type, property, instance, requireParameter: false));
        }

        var methods = new List<ApiMethod>();
        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            if (method.IsSpecialName || method.GetBaseDefinition().DeclaringType == typeof(object))
            {
                continue;
            }

            var signature = $"{FriendlyName(method.ReturnType)} {method.Name}({string.Join(", ", method.GetParameters().Select(FormatParameter))})";
            methods.Add(new ApiMethod(
                method.Name,
                signature,
                ToHtml(SummaryOf($"M:{DocName(type)}.{method.Name}"))));
        }

        return (Order(properties), methods.OrderBy(m => m.Name, StringComparer.Ordinal).ToList());
    }

    private static ApiMember BuildMember(Type declaring, PropertyInfo property, object? instance, bool requireParameter = true)
    {
        var summaryKey = $"P:{DocName(property.DeclaringType ?? declaring)}.{property.Name}";
        var typeName = FriendlyName(property.PropertyType);
        var required = property.GetCustomAttribute<EditorRequiredAttribute>() is not null;
        var inherited = property.DeclaringType is { } owner && owner != declaring;
        var summary = ToHtml(SummaryOf(summaryKey))
            // Every part accepts ChildContent; the XML docs of the parts that just forward it are
            // omitted in the library, and "the content of the card header" is the whole contract.
            ?? (property.Name == "ChildContent"
                ? $"The content rendered inside the <code>{DisplayName(declaring)}</code> part."
                : null);

        return new ApiMember(
            property.Name,
            typeName,
            FormatDefault(property, instance),
            summary,
            required,
            inherited);
    }

    /// <summary>Required parameters first, then the rest in declaration order (base parameters last).</summary>
    private static IReadOnlyList<ApiMember> Order(IEnumerable<ApiMember> members) =>
        members
            .OrderByDescending(member => member.Required)
            .ThenBy(member => member.Inherited)
            .ThenBy(member => member.Name, StringComparer.Ordinal)
            .ToList();

    private static bool IsEventCallback(Type type) =>
        type == typeof(EventCallback)
        || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(EventCallback<>));

    private static object? CreateInstance(Type type)
    {
        try
        {
            var concrete = type;
            if (type.IsGenericTypeDefinition)
            {
                // Every generic family is closed over a string here: that is the shape the docs
                // examples use, and it is enough to read the field initializers.
                concrete = type.MakeGenericType(type.GetGenericArguments().Select(_ => typeof(string)).ToArray());
            }

            return concrete.IsAbstract || concrete.IsInterface ? null : Activator.CreateInstance(concrete);
        }
        catch
        {
            return null;
        }
    }

    private static string? FormatDefault(PropertyInfo property, object? instance)
    {
        if (instance is null || !property.CanRead)
        {
            return null;
        }

        object? value;
        try
        {
            value = property.GetValue(instance);
        }
        catch
        {
            return null;
        }

        return value switch
        {
            null => null,
            bool flag => flag ? "true" : null,
            string text => text.Length == 0 ? null : $"\"{Truncate(text, 42)}\"",
            EventCallback => null,
            Enum enumValue => enumValue.ToString(),
            IFormattable formattable when IsZero(value) => null,
            IFormattable formattable => Truncate(formattable.ToString(null, CultureInfo.InvariantCulture), 42),
            _ => Truncate(value.ToString(), 42),
        };
    }

    private static bool IsZero(object value) => value switch
    {
        int number => number == 0,
        long number => number == 0,
        double number => number == 0d,
        float number => number == 0f,
        decimal number => number == 0m,
        _ => false,
    };

    private static string FormatParameter(ParameterInfo parameter)
    {
        var type = FriendlyName(parameter.ParameterType);
        return parameter.HasDefaultValue && parameter.DefaultValue is not null
            ? $"{type} {parameter.Name} = {parameter.DefaultValue}"
            : $"{type} {parameter.Name}";
    }

    /// <summary>Renders a <see cref="Type"/> the way a consumer writes it in Razor.</summary>
    public static string FriendlyName(Type type)
    {
        if (type.IsByRef)
        {
            return FriendlyName(type.GetElementType()!);
        }

        if (type.IsArray)
        {
            return $"{FriendlyName(type.GetElementType()!)}[]";
        }

        if (type.IsGenericParameter)
        {
            return type.Name;
        }

        var underlying = Nullable.GetUnderlyingType(type);
        if (underlying is not null)
        {
            return $"{FriendlyName(underlying)}?";
        }

        if (!type.IsGenericType)
        {
            return Alias(type) ?? type.Name;
        }

        var definition = type.GetGenericTypeDefinition();
        var name = definition.Name;
        var tick = name.IndexOf('`', StringComparison.Ordinal);
        if (tick >= 0)
        {
            name = name[..tick];
        }

        return $"{name}<{string.Join(", ", type.GetGenericArguments().Select(FriendlyName))}>";
    }

    private static string? Alias(Type type) => type.FullName switch
    {
        "System.String" => "string",
        "System.Boolean" => "bool",
        "System.Int32" => "int",
        "System.Int64" => "long",
        "System.Double" => "double",
        "System.Single" => "float",
        "System.Decimal" => "decimal",
        "System.Object" => "object",
        "System.Void" => "void",
        "System.Char" => "char",
        "System.Guid" => "Guid",
        "System.DateTime" => "DateTime",
        "System.DateOnly" => "DateOnly",
        "System.TimeOnly" => "TimeOnly",
        "System.TimeSpan" => "TimeSpan",
        _ => null,
    };

    private static string DisplayName(Type type)
    {
        var name = type.Name;
        var tick = name.IndexOf('`', StringComparison.Ordinal);
        if (tick < 0)
        {
            return name;
        }

        name = name[..tick];
        var arguments = type.IsGenericTypeDefinition ? type.GetGenericArguments() : [];
        return arguments.Length == 0 ? name : $"{name}<{string.Join(", ", arguments.Select(argument => argument.Name))}>";
    }

    /// <summary>The name the compiler uses for the type's XML documentation members.</summary>
    private static string DocName(Type type)
    {
        if (type.IsGenericType)
        {
            type = type.GetGenericTypeDefinition();
        }

        return type.FullName ?? type.Name;
    }

    private static XElement? SummaryOf(string member) =>
        Documentation.Value.TryGetValue(member, out var element)
            ? element.Element("summary")
            : FindOverload(member)?.Element("summary");

    /// <summary>
    /// Methods are keyed with their parameter list (<c>M:Type.SetAsync(CancellationToken)</c>), so
    /// a lookup by bare name falls back to the first overload that documents it.
    /// </summary>
    private static XElement? FindOverload(string member)
    {
        if (!member.StartsWith("M:", StringComparison.Ordinal))
        {
            return null;
        }

        var prefix = member + "(";
        foreach (var pair in Documentation.Value)
        {
            if (pair.Key.StartsWith(prefix, StringComparison.Ordinal))
            {
                return pair.Value;
            }
        }

        return null;
    }

    private static XElement? RemarksOf(string member) =>
        Documentation.Value.TryGetValue(member, out var element) ? element.Element("remarks") : null;

    /// <summary>One-line summary of the public members of <paramref name="api"/>.</summary>
    public static string MemberLabel(ApiType api)
    {
        var parts = new List<string>();
        if (api.Parameters.Count > 0)
        {
            parts.Add(api.Parameters.Count == 1 ? "1 parameter" : $"{api.Parameters.Count} parameters");
        }

        if (api.Events.Count > 0)
        {
            parts.Add(api.Events.Count == 1 ? "1 event" : $"{api.Events.Count} events");
        }

        if (api.Properties.Count > 0)
        {
            parts.Add(api.Properties.Count == 1 ? "1 property" : $"{api.Properties.Count} properties");
        }

        if (api.Methods.Count > 0)
        {
            parts.Add(api.Methods.Count == 1 ? "1 method" : $"{api.Methods.Count} methods");
        }

        return parts.Count == 0 ? "no public members" : string.Join(" · ", parts);
    }

    private static IReadOnlyDictionary<string, XElement> LoadDocumentation()
    {
        try
        {
            using var stream = typeof(ComponentApi).Assembly.GetManifestResourceStream("DB.Blazor.ShadcnUI.xml");
            if (stream is null)
            {
                return new Dictionary<string, XElement>(StringComparer.Ordinal);
            }

            var document = XDocument.Load(stream);
            return document.Root?
                .Element("members")?
                .Elements("member")
                .Where(member => member.Attribute("name") is not null)
                .GroupBy(member => member.Attribute("name")!.Value, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal)
                ?? new Dictionary<string, XElement>(StringComparer.Ordinal);
        }
        catch
        {
            return new Dictionary<string, XElement>(StringComparer.Ordinal);
        }
    }

    private static string Truncate(string? value, int length) =>
        value is null ? string.Empty
        : value.Length <= length ? value
        : string.Concat(value.AsSpan(0, length - 1), "…");

    // -- XML documentation -> safe HTML -------------------------------------------------------

    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.Compiled);

    /// <summary>
    /// Converts an XML documentation fragment to HTML: paragraphs, <c>&lt;code&gt;</c> for
    /// <c>&lt;c&gt;</c>/<c>&lt;see&gt;</c>, lists and emphasis. The input is the library's own doc
    /// file, and every text node is HTML-encoded, so the result is safe to render as markup.
    /// </summary>
    public static string? ToHtml(XElement? element)
    {
        if (element is null)
        {
            return null;
        }

        try
        {
            var builder = new StringBuilder();
            AppendChildren(element, builder);
            var html = Whitespace.Replace(builder.ToString(), " ");
            html = html.Replace(" <p>", "<p>", StringComparison.Ordinal)
                .Replace("</p> ", "</p>", StringComparison.Ordinal)
                .Replace(" <ul>", "<ul>", StringComparison.Ordinal)
                .Replace("</ul> ", "</ul>", StringComparison.Ordinal);
            return html.Trim();
        }
        catch
        {
            return WebUtility.HtmlEncode(Whitespace.Replace(element.Value, " ").Trim());
        }
    }

    private static void AppendChildren(XElement element, StringBuilder builder)
    {
        foreach (var node in element.Nodes())
        {
            switch (node)
            {
                case XText text:
                    builder.Append(WebUtility.HtmlEncode(Whitespace.Replace(text.Value, " ")));
                    break;
                case XElement child:
                    AppendElement(child, builder);
                    break;
            }
        }
    }

    private static void AppendElement(XElement element, StringBuilder builder)
    {
        switch (element.Name.LocalName)
        {
            case "para":
            case "p":
                builder.Append("<p>");
                AppendChildren(element, builder);
                builder.Append("</p>");
                break;
            case "c":
            case "code":
                builder.Append("<code>").Append(WebUtility.HtmlEncode(element.Value.Trim())).Append("</code>");
                break;
            case "see":
            case "seealso":
                var reference = (string?)element.Attribute("cref");
                var langword = (string?)element.Attribute("langword");
                var href = (string?)element.Attribute("href");
                if (langword is not null)
                {
                    builder.Append("<code>").Append(WebUtility.HtmlEncode(langword)).Append("</code>");
                }
                else if (reference is not null)
                {
                    builder.Append("<code>").Append(WebUtility.HtmlEncode(ShortCref(reference))).Append("</code>");
                }
                else if (href is not null)
                {
                    builder.Append("<a href=\"").Append(WebUtility.HtmlEncode(href)).Append("\">");
                    builder.Append(WebUtility.HtmlEncode(element.Value.Trim()));
                    builder.Append("</a>");
                }
                else
                {
                    builder.Append(WebUtility.HtmlEncode(element.Value.Trim()));
                }

                break;
            case "paramref":
            case "typeparamref":
                builder.Append("<code>").Append(WebUtility.HtmlEncode((string?)element.Attribute("name") ?? string.Empty)).Append("</code>");
                break;
            case "b":
            case "strong":
                builder.Append("<strong>");
                AppendChildren(element, builder);
                builder.Append("</strong>");
                break;
            case "i":
            case "em":
                builder.Append("<em>");
                AppendChildren(element, builder);
                builder.Append("</em>");
                break;
            case "br":
                builder.Append("<br />");
                break;
            case "list":
                builder.Append("<ul>");
                AppendChildren(element, builder);
                builder.Append("</ul>");
                break;
            case "item":
                builder.Append("<li>");
                AppendChildren(element, builder);
                builder.Append("</li>");
                break;
            case "term":
                builder.Append("<strong>");
                AppendChildren(element, builder);
                builder.Append("</strong> ");
                break;
            default:
                AppendChildren(element, builder);
                break;
        }
    }

    /// <summary><c>T:Ns.Components.Button</c> or <c>P:Ns.Button.Value</c> -> the short name.</summary>
    private static string ShortCref(string cref)
    {
        var name = cref.Length > 2 && cref[1] == ':' ? cref[2..] : cref;
        var paren = name.IndexOf('(', StringComparison.Ordinal);
        if (paren >= 0)
        {
            name = name[..paren];
        }

        var dot = name.LastIndexOf('.');
        if (dot >= 0)
        {
            name = name[(dot + 1)..];
        }

        return name.Replace('`', ' ').Trim();
    }
}
