namespace ProductOs.Application.Import;

/// <summary>
/// Outcome of a workbook import (§4 ingestion, §9 import/export). Reports per-register
/// insert/update/skip counts, roster people created, and any owner cells that could not be
/// resolved to a person (they stay as open <c>[assign]</c> gaps). The importer is idempotent:
/// re-running the same workbook yields updates (or no-ops), never duplicates.
/// </summary>
public sealed class ImportReport
{
    public DateTimeOffset StartedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset CompletedAt { get; set; }

    public List<RegisterImportResult> Registers { get; } = new();

    /// <summary>Distinct marker tokens seen in owner cells that resolved to no person (e.g. <c>[assign]</c>).</summary>
    public List<string> UnresolvedOwners { get; } = new();

    /// <summary>Non-fatal notes (approximate mappings, sheets skipped, deferred cross-links).</summary>
    public List<string> Warnings { get; } = new();

    public int PeopleCreated { get; set; }

    public int TotalInserted => Registers.Sum(r => r.Inserted);
    public int TotalUpdated => Registers.Sum(r => r.Updated);
    public int TotalSkipped => Registers.Sum(r => r.Skipped);

    /// <summary>Starts (and registers) a per-sheet result the caller mutates as it imports.</summary>
    public RegisterImportResult ForSheet(string sheet, string register)
    {
        var result = new RegisterImportResult { Sheet = sheet, Register = register };
        Registers.Add(result);
        return result;
    }

    public void NoteUnresolvedOwner(string marker)
    {
        var trimmed = marker.Trim();
        if (trimmed.Length > 0 && !UnresolvedOwners.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
            UnresolvedOwners.Add(trimmed);
    }
}

/// <summary>Per-sheet / per-register tally within an <see cref="ImportReport"/>.</summary>
public sealed class RegisterImportResult
{
    public required string Sheet { get; init; }
    public required string Register { get; init; }
    public int Inserted { get; set; }
    public int Updated { get; set; }
    public int Skipped { get; set; }
}
