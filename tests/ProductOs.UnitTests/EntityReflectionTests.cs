using System.Text.RegularExpressions;
using FluentAssertions;
using ProductOs.Application.Registers;
using ProductOs.Domain.Entities;

namespace ProductOs.UnitTests;

/// <summary>
/// Unit tests for the reflection helpers shared by the gap scanner and search: the workbook
/// marker regex and the record-labelling fallback chain.
/// </summary>
public class EntityReflectionTests
{
    [Fact]
    public void MarkerRegex_matches_every_open_marker()
    {
        var matches = EntityReflection.MarkerRegex().Matches("Grow [assign] then [confirm owner]");

        matches.Cast<Match>().Select(m => m.Value)
            .Should().BeEquivalentTo("[assign]", "[confirm owner]");
    }

    [Fact]
    public void MarkerRegex_ignores_text_without_markers()
    {
        EntityReflection.MarkerRegex().Matches("no markers in this sentence").Count.Should().Be(0);
    }

    [Fact]
    public void MarkerRegex_ignores_brackets_longer_than_60_chars()
    {
        var overlong = "[" + new string('x', 61) + "]";

        EntityReflection.MarkerRegex().Matches(overlong).Count.Should().Be(0);
    }

    [Fact]
    public void LabelFor_prefers_title()
    {
        EntityReflection.LabelFor(new Objective { Title = "Grow adoption" }).Should().Be("Grow adoption");
    }

    [Fact]
    public void LabelFor_uses_statement_when_no_title_property()
    {
        EntityReflection.LabelFor(new Principle { Statement = "One source of truth" }).Should().Be("One source of truth");
    }

    [Fact]
    public void LabelFor_falls_back_to_first_non_empty_string()
    {
        // KeyResult has none of the priority label properties, so it falls back to Description.
        EntityReflection.LabelFor(new KeyResult { Description = "Reduce p95 latency" }).Should().Be("Reduce p95 latency");
    }

    [Fact]
    public void LabelFor_falls_back_to_type_name_when_no_strings_present()
    {
        EntityReflection.LabelFor(new MarketFitStep { Description = "" }).Should().Be(nameof(MarketFitStep));
    }
}
