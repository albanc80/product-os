using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductOs.Api.Auth;
using ProductOs.Application.Import;

namespace ProductOs.Api.Controllers;

/// <summary>
/// Workbook import endpoint (§9). Admin-gated multipart upload that reads a Product OS
/// <c>.xlsx</c> and upserts every sheet into the registers, returning a reconciliation report.
/// The importer is idempotent, so re-uploading a revised workbook updates in place — the same
/// engine the startup seeder uses.
/// </summary>
[ApiController]
[Route("api/import")]
[Authorize(Policy = AuthConstants.Policies.Admin)]
public sealed class ImportController(IWorkbookImporter importer) : ControllerBase
{
    private const long MaxUploadBytes = 20 * 1024 * 1024;

    /// <summary>Uploads a workbook (form field <c>file</c>) and returns the import report.</summary>
    [HttpPost("workbook")]
    [RequestSizeLimit(MaxUploadBytes)]
    public async Task<ActionResult<ImportReport>> ImportWorkbook(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest("Attach a .xlsx workbook in the 'file' form field.");
        if (file.Length > MaxUploadBytes)
            return BadRequest("Workbook exceeds the 20 MB upload limit.");

        await using var stream = file.OpenReadStream();
        var report = await importer.ImportAsync(stream, ct);
        return Ok(report);
    }
}
