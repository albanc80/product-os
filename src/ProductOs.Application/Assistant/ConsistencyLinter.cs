using ProductOs.Application.Abstractions;
using ProductOs.Application.Registers;
using ProductOs.Domain.Common;
using ProductOs.Domain.Entities;

namespace ProductOs.Application.Assistant;

/// <summary>
/// Rule-based consistency linter (§5.5 feature #4) — encodes the Product Principles as deterministic
/// cross-entity checks. Runs fully offline (no AI dependency), complementing the field-level gap
/// scanner with relational rules: broken OKR links, bus-factor ownership, and second-source-of-truth
/// violations of Principle #1.
/// </summary>
public interface IConsistencyLinter
{
    Task<IReadOnlyList<LintFinding>> LintAsync(CancellationToken ct);
}

public sealed class ConsistencyLinter(RegisterCatalog catalog, IRegisterRepository repo) : IConsistencyLinter
{
    public async Task<IReadOnlyList<LintFinding>> LintAsync(CancellationToken ct)
    {
        var findings = new List<LintFinding>();

        var components = await LoadAsync<Component>(ct);
        var roadmapItems = await LoadAsync<RoadmapItem>(ct);
        var sotEntries = await LoadAsync<SourceOfTruthEntry>(ct);
        var ownership = await LoadAsync<OwnershipAssignment>(ct);
        var commitments = await LoadAsync<Commitment>(ct);
        var objectives = await LoadAsync<Objective>(ct);

        // R1 — a roadmap item not linked to an OKR objective (strategy ↔ delivery traceability).
        foreach (var r in roadmapItems.Where(r => r.ObjectiveId is null))
        {
            findings.Add(Make("R1-roadmap-no-okr", LintSeverity.Warning, typeof(RoadmapItem), r.Id,
                EntityReflection.LabelFor(r),
                "Roadmap item is not linked to an OKR objective.",
                "Link this item to the objective it advances so strategy and delivery stay traceable."));
        }

        // R2 — bus-factor: a component with no accountable owner (Error) or no backup (Warning).
        foreach (var c in components)
        {
            var label = EntityReflection.LabelFor(c);
            if (c.OwnerId is null)
            {
                findings.Add(Make("R2-component-no-owner", LintSeverity.Error, typeof(Component), c.Id, label,
                    "Component has no accountable owner.",
                    "Assign an accountable owner for this component."));
            }
            else if (c.BackupOwnerId is null)
            {
                findings.Add(Make("R2-component-no-backup", LintSeverity.Warning, typeof(Component), c.Id, label,
                    "Component has an owner but no backup owner.",
                    "Assign a backup owner so knowledge isn't single-threaded."));
            }
        }

        // R3 — Principle #1: exactly one authoritative system per data domain. Flag any domain that
        // names more than one distinct authoritative system across its source-of-truth entries.
        var domainGroups = sotEntries
            .Where(e => !string.IsNullOrWhiteSpace(e.DataDomain))
            .GroupBy(e => e.DataDomain.Trim(), StringComparer.OrdinalIgnoreCase);
        foreach (var group in domainGroups)
        {
            var distinctSystems = group
                .Select(e => e.AuthoritativeSystem?.Trim())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (distinctSystems.Count > 1)
            {
                foreach (var e in group)
                {
                    findings.Add(Make("R3-second-source-of-truth", LintSeverity.Error, typeof(SourceOfTruthEntry),
                        e.Id, EntityReflection.LabelFor(e),
                        $"Data domain '{group.Key}' names {distinctSystems.Count} authoritative systems ({string.Join(", ", distinctSystems)}) — Principle #1 allows only one.",
                        "Reconcile to a single system of record; the others are downstream consumers."));
                }
            }
        }

        // R4 — RACI-lite ownership assignment missing a primary (Error) or backup (Warning) owner.
        foreach (var o in ownership)
        {
            var label = EntityReflection.LabelFor(o);
            if (o.PrimaryOwnerId is null)
            {
                findings.Add(Make("R4-ownership-no-primary", LintSeverity.Error, typeof(OwnershipAssignment), o.Id, label,
                    "Ownership assignment has no primary owner.",
                    "Assign a primary (accountable) owner for this area."));
            }
            else if (o.BackupOwnerId is null)
            {
                findings.Add(Make("R4-ownership-no-backup", LintSeverity.Warning, typeof(OwnershipAssignment), o.Id, label,
                    "Ownership assignment has a primary but no backup owner.",
                    "Assign a backup owner to remove the single point of failure."));
            }
        }

        // R5 — a commitment not tied to a roadmap item (delivery traceability).
        foreach (var c in commitments.Where(c => c.RoadmapItemId is null))
        {
            findings.Add(Make("R5-commitment-no-roadmap", LintSeverity.Info, typeof(Commitment), c.Id,
                EntityReflection.LabelFor(c),
                "Commitment is not linked to a roadmap item.",
                "Link the commitment to the roadmap item it delivers."));
        }

        // R6 — an objective with no key results (an OKR that can't be measured).
        foreach (var o in objectives.Where(o => o.KeyResults.Count == 0))
        {
            findings.Add(Make("R6-objective-no-keyresults", LintSeverity.Warning, typeof(Objective), o.Id,
                EntityReflection.LabelFor(o),
                "Objective has no key results.",
                "Add at least one measurable key result so progress can be tracked."));
        }

        return findings;
    }

    private async Task<List<T>> LoadAsync<T>(CancellationToken ct) where T : BaseEntity
    {
        var rows = await repo.AllAsync(typeof(T), includeDeleted: false, ct);
        return rows.Cast<T>().ToList();
    }

    private LintFinding Make(
        string rule, LintSeverity severity, Type entityType, Guid entityId, string entityLabel,
        string message, string? hint)
    {
        var descriptor = catalog.All.FirstOrDefault(d => d.ClrType == entityType);
        return new LintFinding
        {
            Rule = rule,
            Severity = severity,
            RegisterSlug = descriptor?.Slug ?? entityType.Name.ToLowerInvariant(),
            RegisterName = descriptor?.DisplayName ?? entityType.Name,
            EntityId = entityId,
            EntityLabel = entityLabel,
            Message = message,
            Hint = hint
        };
    }
}
