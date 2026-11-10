using FluentAssertions;
using ProductOs.Application.Gaps;
using ProductOs.Application.Models;
using ProductOs.Application.Registers;
using ProductOs.Domain.Common;
using ProductOs.Domain.Entities;
using ProductOs.UnitTests.Fakes;

namespace ProductOs.UnitTests;

/// <summary>
/// Unit tests for the Gap Report engine (§5.4) — the flagship "living" feature that turns the
/// workbook's [assign]/[confirm] tags and empty required fields into an ownable backlog.
/// </summary>
public class GapScannerTests
{
    private static GapScanner BuildScanner(params BaseEntity[] rows) =>
        new(new RegisterCatalog(), new FakeRegisterRepository(rows));

    [Fact]
    public async Task Scan_flags_empty_required_fields_and_open_markers()
    {
        // Objective with no Timeframe/OwnerId (both [Gap]) and a lingering "[assign]" marker in the title.
        var objective = new Objective { Id = Guid.NewGuid(), Title = "Grow [assign] adoption" };

        var gaps = await BuildScanner(objective).ScanAsync("objectives", CancellationToken.None);

        gaps.Should().Contain(g => g.Field == "Timeframe" && g.Kind == GapKind.MissingRequired);
        gaps.Should().Contain(g => g.Field == "OwnerId" && g.Kind == GapKind.MissingRequired);
        gaps.Should().Contain(g => g.Field == "Title" && g.Kind == GapKind.OpenMarker && g.Marker == "[assign]");
        gaps.Should().OnlyContain(g => g.RegisterSlug == "objectives" && g.EntityId == objective.Id);
        gaps.Should().OnlyContain(g => g.EntityLabel == "Grow [assign] adoption");
    }

    [Fact]
    public async Task Scan_returns_no_gaps_for_a_complete_record()
    {
        var objective = new Objective
        {
            Id = Guid.NewGuid(),
            Title = "Convert reference customers",
            Timeframe = "2026 H2",
            OwnerId = Guid.NewGuid(),
            Description = "plain, marker-free description"
        };

        var gaps = await BuildScanner(objective).ScanAsync("objectives", CancellationToken.None);

        gaps.Should().BeEmpty();
    }

    [Fact]
    public async Task Scan_populates_the_gap_hint_from_the_attribute()
    {
        var objective = new Objective { Id = Guid.NewGuid(), Title = "Needs a timeframe" };

        var gaps = await BuildScanner(objective).ScanAsync("objectives", CancellationToken.None);

        gaps.Single(g => g.Field == "Timeframe").Hint.Should().Be("set the timeframe, e.g. 2026 H2");
    }

    [Fact]
    public async Task Scan_of_unknown_register_throws()
    {
        var act = async () => await BuildScanner().ScanAsync("does-not-exist", CancellationToken.None);

        await act.Should().ThrowAsync<RegisterNotFoundException>();
    }

    [Fact]
    public async Task ScanAll_includes_gaps_from_populated_registers()
    {
        var objective = new Objective { Id = Guid.NewGuid(), Title = "Grow [assign] adoption" };

        var gaps = await BuildScanner(objective).ScanAllAsync(CancellationToken.None);

        gaps.Should().Contain(g => g.RegisterSlug == "objectives" && g.EntityId == objective.Id);
    }
}
