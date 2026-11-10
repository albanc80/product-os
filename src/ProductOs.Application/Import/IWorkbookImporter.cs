namespace ProductOs.Application.Import;

/// <summary>
/// Reads a Product OS workbook (.xlsx) and upserts its rows into the register model.
/// Implemented in Infrastructure (ClosedXML). Used by both the admin upload endpoint and the
/// config-gated startup seeder, so first-run data comes straight from the source file with no
/// transcription drift and stays re-importable.
/// </summary>
public interface IWorkbookImporter
{
    Task<ImportReport> ImportAsync(Stream workbook, CancellationToken ct = default);
}
