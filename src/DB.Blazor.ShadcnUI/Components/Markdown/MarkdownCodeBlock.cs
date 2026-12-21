using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>One fenced code block extracted from a <see cref="Markdown"/> document.</summary>
/// <param name="Code">The code text.</param>
/// <param name="Language">The info-string language, or <see langword="null"/> when none was given.</param>
public sealed record MarkdownCodeBlock(string Code, string? Language = null);
