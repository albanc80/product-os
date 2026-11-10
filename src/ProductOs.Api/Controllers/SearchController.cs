using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductOs.Api.Auth;
using ProductOs.Application.Models;
using ProductOs.Application.Search;

namespace ProductOs.Api.Controllers;

/// <summary>Cross-register search (§5.3).</summary>
[ApiController]
[Route("api/search")]
[Authorize(Policy = AuthConstants.Policies.Read)]
public sealed class SearchController(ISearchService search) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SearchHit>>> Search(
        [FromQuery] string q,
        [FromQuery] int max = 50,
        CancellationToken ct = default) =>
        Ok(await search.SearchAsync(q, Math.Clamp(max, 1, 200), ct));
}
