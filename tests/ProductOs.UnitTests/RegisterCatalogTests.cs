using FluentAssertions;
using ProductOs.Application.Registers;
using ProductOs.Domain.Entities;

namespace ProductOs.UnitTests;

/// <summary>
/// Unit tests for the register inventory built by reflecting over <c>[Register]</c>-decorated
/// domain entities (§3). This is the single source of truth for slugs consumed by the API
/// router, the SPA nav, and the config-driven grids — so a lost or renamed register is a
/// contract break worth catching here.
/// </summary>
public class RegisterCatalogTests
{
    private static readonly string[] ExpectedSlugs =
    {
        "principles", "objectives", "opportunities", "prototypes", "reference-customers",
        "backlog-items", "commitments", "roadmap-items", "dod-criteria", "source-of-truth",
        "stakeholders", "decisions", "adrs", "components", "ownership", "doc-links", "lessons"
    };

    [Fact]
    public void Catalog_exposes_exactly_the_expected_registers()
    {
        new RegisterCatalog().All.Select(d => d.Slug).Should().BeEquivalentTo(ExpectedSlugs);
    }

    [Fact]
    public void Find_resolves_a_known_slug()
    {
        new RegisterCatalog().Find("principles").Should().NotBeNull();
    }

    [Fact]
    public void Find_is_case_insensitive()
    {
        new RegisterCatalog().Find("PRINCIPLES").Should().NotBeNull();
    }

    [Fact]
    public void Find_returns_null_for_an_unknown_slug()
    {
        new RegisterCatalog().Find("not-a-register").Should().BeNull();
    }

    [Fact]
    public void ResolveType_maps_a_slug_to_its_clr_type()
    {
        new RegisterCatalog().ResolveType("objectives").Should().Be(typeof(Objective));
    }

    [Fact]
    public void Descriptor_reports_the_layer_and_field_metadata()
    {
        var principles = new RegisterCatalog().Find("principles")!;

        principles.Layer.Should().Be(1);
        principles.Fields.Should().Contain(f => f.Name == "Statement" && f.IsRequired);
    }
}
