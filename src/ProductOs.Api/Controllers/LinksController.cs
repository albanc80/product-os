using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductOs.Api.Auth;
using ProductOs.Api.Contracts;
using ProductOs.Application.Abstractions;
using ProductOs.Domain.Entities;

namespace ProductOs.Api.Controllers;

/// <summary>The typed relationship graph (§5.2) — the connective tissue between registers.</summary>
[ApiController]
[Route("api/links")]
[Authorize(Policy = AuthConstants.Policies.Read)]
public sealed class LinksController(IProductOsStore store) : ControllerBase
{
    /// <summary>All links touching a given record (either direction).</summary>
    [HttpGet("{entityType}/{entityId:guid}")]
    public async Task<ActionResult<IReadOnlyList<Link>>> ForEntity(string entityType, Guid entityId, CancellationToken ct) =>
        Ok(await store.LinksForAsync(entityType, entityId, ct));

    [HttpPost]
    [Authorize(Policy = AuthConstants.Policies.Write)]
    public async Task<ActionResult<Link>> Create([FromBody] CreateLinkRequest request, CancellationToken ct)
    {
        var link = new Link
        {
            Id = Guid.NewGuid(),
            FromType = request.FromType,
            FromId = request.FromId,
            ToType = request.ToType,
            ToId = request.ToId,
            Type = request.Type,
            Note = request.Note
        };
        var created = await store.AddLinkAsync(link, ct);
        return CreatedAtAction(nameof(ForEntity), new { entityType = created.FromType, entityId = created.FromId }, created);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = AuthConstants.Policies.Delete)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        await store.RemoveLinkAsync(id, ct) ? NoContent() : NotFound();
}
