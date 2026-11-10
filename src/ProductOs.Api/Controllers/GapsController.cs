using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductOs.Api.Auth;
using ProductOs.Application.Gaps;
using ProductOs.Application.Models;

namespace ProductOs.Api.Controllers;

/// <summary>
/// The Gap Report (§5.4) — the flagship "living" feature. Surfaces every incomplete record
/// (empty required field) and every lingering workbook marker ("[assign]", "[confirm]", …) as a
/// live, ownable backlog so the artifacts stop rotting and ownership moves off one person.
/// </summary>
[ApiController]
[Route("api/gaps")]
[Authorize(Policy = AuthConstants.Policies.Read)]
public sealed class GapsController(IGapScanner scanner) : ControllerBase
{
    /// <summary>All open gaps across every register.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<GapItem>>> All(CancellationToken ct) =>
        Ok(await scanner.ScanAllAsync(ct));

    /// <summary>Open gaps for a single register.</summary>
    [HttpGet("{slug}")]
    public async Task<ActionResult<IReadOnlyList<GapItem>>> ForRegister(string slug, CancellationToken ct) =>
        Ok(await scanner.ScanAsync(slug, ct));
}
