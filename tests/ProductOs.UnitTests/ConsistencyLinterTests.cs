using FluentAssertions;
using ProductOs.Application.Assistant;
using ProductOs.Application.Registers;
using ProductOs.Domain.Common;
using ProductOs.Domain.Entities;
using ProductOs.UnitTests.Fakes;

namespace ProductOs.UnitTests;

/// <summary>
/// Unit tests for the rule-based consistency linter (§5.5 feature #4). The linter encodes the
/// Product Principles as deterministic cross-entity checks and runs fully offline (no AI), so these
/// tests pin the exact rules: bus-factor ownership, Principle #1 single-source-of-truth, and
/// strategy↔delivery traceability.
/// </summary>
public class ConsistencyLinterTests
{
    private static ConsistencyLinter BuildLinter(params BaseEntity[] rows) =>
        new(new RegisterCatalog(), new FakeRegisterRepository(rows));

    [Fact]
    public async Task Component_with_no_owner_is_an_error()
    {
        var component = new Component { Id = Guid.NewGuid(), Name = "Reporting Service" };

        var findings = await BuildLinter(component).LintAsync(CancellationToken.None);

        findings.Should().ContainSingle(f => f.Rule == "R2-component-no-owner")
            .Which.Severity.Should().Be(LintSeverity.Error);
    }

    [Fact]
    public async Task Component_with_owner_but_no_backup_is_a_warning()
    {
        var component = new Component { Id = Guid.NewGuid(), Name = "Customer Portal API", OwnerId = Guid.NewGuid() };

        var findings = await BuildLinter(component).LintAsync(CancellationToken.None);

        findings.Should().NotContain(f => f.Rule == "R2-component-no-owner");
        findings.Should().ContainSingle(f => f.Rule == "R2-component-no-backup")
            .Which.Severity.Should().Be(LintSeverity.Warning);
    }

    [Fact]
    public async Task Component_with_owner_and_backup_raises_no_ownership_finding()
    {
        var component = new Component
        {
            Id = Guid.NewGuid(),
            Name = "Customer Portal",
            OwnerId = Guid.NewGuid(),
            BackupOwnerId = Guid.NewGuid()
        };

        var findings = await BuildLinter(component).LintAsync(CancellationToken.None);

        findings.Should().NotContain(f => f.Rule.StartsWith("R2-"));
    }

    [Fact]
    public async Task Two_authoritative_systems_for_one_data_domain_violate_principle_one()
    {
        // Same data domain, two different systems of record — the exact Principle #1 violation.
        var a = new SourceOfTruthEntry { Id = Guid.NewGuid(), DataDomain = "Wells", AuthoritativeSystem = "OpenWells" };
        var b = new SourceOfTruthEntry { Id = Guid.NewGuid(), DataDomain = "Wells", AuthoritativeSystem = "EDM" };

        var findings = await BuildLinter(a, b).LintAsync(CancellationToken.None);

        var sot = findings.Where(f => f.Rule == "R3-second-source-of-truth").ToList();
        sot.Should().HaveCount(2);
        sot.Should().OnlyContain(f => f.Severity == LintSeverity.Error);
    }

    [Fact]
    public async Task One_authoritative_system_per_domain_is_clean()
    {
        var a = new SourceOfTruthEntry { Id = Guid.NewGuid(), DataDomain = "Wells", AuthoritativeSystem = "OpenWells" };
        var b = new SourceOfTruthEntry { Id = Guid.NewGuid(), DataDomain = "Rigs", AuthoritativeSystem = "RigManager" };

        var findings = await BuildLinter(a, b).LintAsync(CancellationToken.None);

        findings.Should().NotContain(f => f.Rule == "R3-second-source-of-truth");
    }

    [Fact]
    public async Task Roadmap_item_without_an_objective_is_flagged()
    {
        var item = new RoadmapItem { Id = Guid.NewGuid(), Title = "Ship RTQoS dashboard" };

        var findings = await BuildLinter(item).LintAsync(CancellationToken.None);

        findings.Should().ContainSingle(f => f.Rule == "R1-roadmap-no-okr")
            .Which.Severity.Should().Be(LintSeverity.Warning);
    }

    [Fact]
    public async Task Objective_with_no_key_results_is_flagged()
    {
        var objective = new Objective { Id = Guid.NewGuid(), Title = "Earn RTQoS trust" };

        var findings = await BuildLinter(objective).LintAsync(CancellationToken.None);

        findings.Should().ContainSingle(f => f.Rule == "R6-objective-no-keyresults")
            .Which.Severity.Should().Be(LintSeverity.Warning);
    }

    [Fact]
    public async Task Empty_corpus_produces_no_findings()
    {
        var findings = await BuildLinter().LintAsync(CancellationToken.None);

        findings.Should().BeEmpty();
    }

    [Fact]
    public async Task Findings_carry_the_register_slug_and_entity_label()
    {
        var component = new Component { Id = Guid.NewGuid(), Name = "Account Directory" };

        var finding = (await BuildLinter(component).LintAsync(CancellationToken.None))
            .Single(f => f.Rule == "R2-component-no-owner");

        finding.RegisterSlug.Should().NotBeNullOrWhiteSpace();
        finding.EntityId.Should().Be(component.Id);
        finding.EntityLabel.Should().Be("Account Directory");
    }
}
