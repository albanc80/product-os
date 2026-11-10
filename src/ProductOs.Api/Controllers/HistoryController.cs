using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductOs.Api.Auth;
using ProductOs.Application.Abstractions;
using ProductOs.Domain.Entities;

namespace ProductOs.Api.Controllers;

/// <summary>Audit trail read API (§5.7). The write side is automatic via the SaveChanges interceptor.</summary>
[ApiController]
[Route("api/history")]
[Authorize(Policy = AuthConstants.Policies.Read)]
public sealed class HistoryController(IProductOsStore store) : ControllerBase
{
    /// <summary>Change events for a record, newest first.</summary>
    [HttpGet("{entityType}/{entityId:guid}")]
    public async Task<ActionResult<IReadOnlyList<ChangeEvent>>> ForEntity(string entityType, Guid entityId, CancellationToken ct) =>
        Ok(await store.HistoryForAsync(entityType, entityId, ct));
}
