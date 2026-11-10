using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductOs.Api.Auth;
using ProductOs.Application.Models;
using ProductOs.Application.Registers;

namespace ProductOs.Api.Controllers;

/// <summary>
/// The single generic register endpoint (§8). One controller serves all ~16 registers via the
/// <c>{slug}</c> route parameter, delegating to <see cref="IRegisterProcessor"/>. This is the
/// "one register pattern reused" the spec calls for — no per-register controllers.
/// </summary>
[ApiController]
[Route("api/registers")]
[Authorize(Policy = AuthConstants.Policies.Read)]
public sealed class RegistersController(IRegisterProcessor processor) : ControllerBase
{
    /// <summary>Register inventory (metadata) for the SPA nav + config-driven grids.</summary>
    [HttpGet]
    public ActionResult<IReadOnlyList<RegisterDescriptor>> GetRegisters() =>
        Ok(processor.Registers());

    /// <summary>Field metadata for a single register.</summary>
    [HttpGet("{slug}/metadata")]
    public ActionResult<RegisterDescriptor> GetMetadata(string slug) =>
        Ok(processor.Describe(slug));

    /// <summary>Paged, sortable, filterable list of records in a register.</summary>
    [HttpGet("{slug}")]
    public async Task<ActionResult<PagedResult<object>>> List(
        string slug,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        [FromQuery] string? sort = null,
        [FromQuery] bool desc = true,
        [FromQuery] string? q = null,
        [FromQuery] bool includeDeleted = false,
        CancellationToken ct = default)
    {
        if (includeDeleted && !User.IsInRole(AuthConstants.Roles.Admin))
            return Forbid();

        var query = new RegisterQuery
        {
            Skip = Math.Max(0, skip),
            Take = take,
            Sort = sort,
            Desc = desc,
            Search = q,
            IncludeDeleted = includeDeleted
        };
        return Ok(await processor.ListAsync(slug, query, ct));
    }

    [HttpGet("{slug}/{id:guid}")]
    public async Task<ActionResult<object>> Get(string slug, Guid id, CancellationToken ct)
    {
        var entity = await processor.GetAsync(slug, id, ct);
        return entity is null ? NotFound() : Ok(entity);
    }

    [HttpPost("{slug}")]
    [Authorize(Policy = AuthConstants.Policies.Write)]
    public async Task<ActionResult<object>> Create(string slug, [FromBody] System.Text.Json.JsonElement body, CancellationToken ct)
    {
        var created = await processor.CreateAsync(slug, body, ct);
        var id = ((ProductOs.Domain.Common.BaseEntity)created).Id;
        return CreatedAtAction(nameof(Get), new { slug, id }, created);
    }

    [HttpPut("{slug}/{id:guid}")]
    [Authorize(Policy = AuthConstants.Policies.Write)]
    public async Task<ActionResult<object>> Update(string slug, Guid id, [FromBody] System.Text.Json.JsonElement body, CancellationToken ct)
    {
        var updated = await processor.UpdateAsync(slug, id, body, ct);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpDelete("{slug}/{id:guid}")]
    [Authorize(Policy = AuthConstants.Policies.Delete)]
    public async Task<IActionResult> Delete(string slug, Guid id, CancellationToken ct)
    {
        var deleted = await processor.DeleteAsync(slug, id, ct);
        return deleted ? NoContent() : NotFound();
    }
}
