using DB.Blazor.ShadcnUI.Demo.Client.Typeset;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The /typeset designer model: query parsing with default coercion, the URL serializer, the
/// undo/redo history, the generated preset CSS and the Google Fonts link (which the preview page
/// loads and the docs panel shows).
/// </summary>
public class TypesetTests
{
    [Fact]
    public void Parse_EmptyQuery_ReturnsEveryDefault()
    {
        var state = TypesetSearchParams.Parse(null);

        Assert.Equal("geist", state.Body);
        Assert.Equal("inherit", state.Heading);
        Assert.Equal("geist-mono", state.Mono);
        Assert.Equal("15", state.Scale);
        Assert.Equal("80", state.Measure);
        Assert.Equal("1.25em", state.Flow);
        Assert.Equal("1.75", state.Leading);
        Assert.Equal("docs", state.Item);
        Assert.False(state.Dark);
        Assert.Equal("37em", state.MeasureWidth);
    }

    [Fact]
    public void Parse_AcceptsValidValuesAndCoercesTheRest()
    {
        var state = TypesetSearchParams.Parse(
            "?body=inter&heading=not-a-font&mono=instrument-serif&scale=99&measure=70&flow=2em&leading=0.5&item=notes&dark=true");

        Assert.Equal("inter", state.Body);
        // An unknown heading falls back to inherit rather than to a random face.
        Assert.Equal("inherit", state.Heading);
        // The three display faces are excluded from typeset, so instrument-serif is not a valid mono.
        Assert.Equal("geist-mono", state.Mono);
        Assert.Equal("15", state.Scale);
        Assert.Equal("70", state.Measure);
        Assert.Equal("2em", state.Flow);
        Assert.Equal("1.75", state.Leading);
        Assert.Equal("notes", state.Item);
        Assert.True(state.Dark);
    }

    [Fact]
    public void ToQueryString_RoundTripsThroughParse()
    {
        var state = TypesetSearchParams.Default with
        {
            Body = "noto-serif",
            Heading = "lora",
            Mono = "jetbrains-mono",
            Scale = "18",
            Measure = "90",
            Flow = "2em",
            Leading = "1.9",
            Item = "article",
            Dark = true,
        };

        var query = state.ToQueryString();

        Assert.Equal(state, TypesetSearchParams.Parse("?" + query));
        Assert.Contains("item=article", query, StringComparison.Ordinal);
        Assert.Contains("dark=true", query, StringComparison.Ordinal);
    }

    [Fact]
    public void ToPreviewUrl_KeepsTheItemInThePathAndOmitsItFromTheQuery()
    {
        var state = TypesetSearchParams.Default with { Item = "notes", Scale = "18" };

        var url = state.ToPreviewUrl();

        Assert.StartsWith("/preview/typeset/notes?", url, StringComparison.Ordinal);
        Assert.Contains("scale=18", url, StringComparison.Ordinal);
        Assert.DoesNotContain("item=", url, StringComparison.Ordinal);
    }

    [Fact]
    public void History_UndoRedoWalksSnapshotsAndDropsTheRedoTail()
    {
        var initial = TypesetSearchParams.Default;
        var state = new TypesetState(initial);

        Assert.False(state.CanUndo);
        Assert.False(state.CanRedo);

        var sized = initial with { Scale = "18" };
        Assert.True(state.Commit(sized));
        var leading = sized with { Leading = "1.9" };
        Assert.True(state.Commit(leading));

        Assert.True(state.CanUndo);
        Assert.True(state.Undo());
        Assert.Equal(sized, state.Current);
        Assert.True(state.CanRedo);
        Assert.True(state.Undo());
        Assert.Equal(initial, state.Current);
        Assert.False(state.CanUndo);

        Assert.True(state.Redo());
        Assert.Equal(sized, state.Current);

        // A new change after an undo replaces the redo tail.
        var mono = sized with { Mono = "jetbrains-mono" };
        Assert.True(state.Commit(mono));
        Assert.False(state.CanRedo);
        Assert.Equal(mono, state.Current);
    }

    [Fact]
    public void History_IsCappedAtFiftySnapshots()
    {
        var state = new TypesetState(TypesetSearchParams.Default);
        string[] measures = ["60", "70", "80", "90"];

        for (var i = 0; i < 60; i++)
        {
            state.Commit(TypesetSearchParams.Default with { Measure = measures[i % measures.Length], Scale = (14 + (i % 5)).ToString(System.Globalization.CultureInfo.InvariantCulture) });
        }

        Assert.Equal(TypesetState.MaxEntries, state.Count);

        var undoCount = 0;
        while (state.Undo())
        {
            undoCount++;
        }

        Assert.Equal(TypesetState.MaxEntries - 1, undoCount);
        Assert.False(state.CanUndo);
    }

    [Fact]
    public void Commit_OfTheCurrentState_IsANoOp()
    {
        var state = new TypesetState(TypesetSearchParams.Default);

        Assert.False(state.Commit(TypesetSearchParams.Default));
        Assert.False(state.CanUndo);
        Assert.Equal(1, state.Count);
    }

    [Fact]
    public void PresetCss_BakesInThePickedTokens()
    {
        var state = TypesetSearchParams.Default with
        {
            Body = "inter",
            Heading = "inherit",
            Mono = "jetbrains-mono",
            Scale = "18",
            Item = "notes",
        };

        var css = TypesetDocsGenerator.PresetCss(state);

        Assert.Contains(".typeset-notes", css, StringComparison.Ordinal);
        Assert.Contains("--typeset-font-body: var(--font-inter);", css, StringComparison.Ordinal);
        Assert.Contains("--typeset-font-heading: var(--font-inter);", css, StringComparison.Ordinal);
        Assert.Contains("--typeset-font-mono: var(--font-jetbrains-mono);", css, StringComparison.Ordinal);
        Assert.Contains("--typeset-size: 18px;", css, StringComparison.Ordinal);
        Assert.Contains("--typeset-leading: 1.75;", css, StringComparison.Ordinal);
        Assert.Contains("--typeset-flow: 1.25em;", css, StringComparison.Ordinal);
    }

    [Fact]
    public void GoogleFontsLink_RequestsEachPickedFamilyOnceAtTheThreeWeights()
    {
        var state = TypesetSearchParams.Default with
        {
            Body = "inter",
            Heading = "inherit",
            Mono = "jetbrains-mono",
        };

        var link = TypesetDocsGenerator.GoogleFontsLink(state);

        Assert.StartsWith("https://fonts.googleapis.com/css2?", link, StringComparison.Ordinal);
        Assert.Contains("family=Inter:wght@400;600;700", link, StringComparison.Ordinal);
        Assert.Contains("family=JetBrains+Mono:wght@400;600;700", link, StringComparison.Ordinal);
        Assert.Contains("display=swap", link, StringComparison.Ordinal);
        // "inherit" resolves to the body font, so Inter appears exactly once.
        Assert.Equal(1, CountOccurrences(link, "family=Inter:"));
    }

    [Fact]
    public void Shuffle_StaysWithinTheAllowedValuesAndKeepsTheFixture()
    {
        var random = new Random(1234);
        var state = new TypesetState(TypesetSearchParams.Default with { Item = "chat" });
        var bodyFonts = TypesetSearchParams.Fonts.Where(font => font.Type != "mono").Select(font => font.Name).ToArray();
        var monoFonts = TypesetSearchParams.Fonts.Where(font => font.Type == "mono").Select(font => font.Name).ToArray();

        var distinct = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < 200; i++)
        {
            state.Shuffle(random);
            var current = state.Current;

            Assert.Contains(current.Body, bodyFonts);
            Assert.True(current.Heading == TypesetSearchParams.Inherit || bodyFonts.Contains(current.Heading, StringComparer.Ordinal));
            Assert.Contains(current.Mono, monoFonts);
            Assert.Contains(TypesetSearchParams.Sizes.Select(option => option.Value), value => value == current.Scale);
            Assert.Contains(TypesetSearchParams.Measures.Select(option => option.Value), value => value == current.Measure);
            Assert.Contains(TypesetSearchParams.Leadings.Select(option => option.Value), value => value == current.Leading);
            Assert.Contains(TypesetSearchParams.Flows.Select(option => option.Value), value => value == current.Flow);
            Assert.Equal("chat", current.Item);

            distinct.Add(current.Body);
        }

        // The shuffle really randomizes instead of pinning one face.
        Assert.True(distinct.Count > 1);
    }

    [Fact]
    public void Reset_ClearsEveryParamAndIsUndoable()
    {
        var custom = TypesetSearchParams.Default with { Body = "lora", Item = "notes", Dark = true };
        var state = new TypesetState(custom);

        Assert.True(state.Reset());
        Assert.Equal(TypesetSearchParams.Default, state.Current);
        Assert.True(state.Undo());
        Assert.Equal(custom, state.Current);
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
}
