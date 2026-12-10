using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>
/// Reads and writes <see cref="PageDocument"/> as JSON.
/// </summary>
/// <remarks>
/// The options are shared with the block parameter conversion, so a document written by the builder
/// and a document written by hand behave the same: camelCase property names, case-insensitive reads
/// and enums as names. Non-ASCII text is not escaped, so an exported page stays readable and
/// diff-friendly in source control.
/// </remarks>
public static class PageDocumentJson
{
    /// <summary>The serializer settings of the document format.</summary>
    public static JsonSerializerOptions Options { get; } = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Serializes <paramref name="document"/>.</summary>
    /// <param name="document">The page to write.</param>
    public static string Serialize(PageDocument document) =>
        JsonSerializer.Serialize(document, Options);

    /// <summary>Deserializes a page or throws.</summary>
    /// <param name="json">The document JSON.</param>
    /// <exception cref="JsonException">The JSON is not a page document.</exception>
    public static PageDocument Deserialize(string json) =>
        JsonSerializer.Deserialize<PageDocument>(json, Options)
        ?? throw new JsonException("The JSON does not contain a page document.");

    /// <summary>Deserializes a page, returning <c>false</c> instead of throwing.</summary>
    /// <param name="json">The document JSON, possibly <c>null</c> or empty.</param>
    /// <param name="document">The page that was read, or <c>null</c>.</param>
    public static bool TryDeserialize(string? json, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out PageDocument? document)
    {
        document = null;

        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            document = Deserialize(json);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
