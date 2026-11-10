using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductOs.Api.Auth;
using ProductOs.Api.Contracts;
using ProductOs.Application.Abstractions;
using ProductOs.Domain.Entities;

namespace ProductOs.Api.Controllers;

/// <summary>OKR rollup (§4.2) — objectives with their key results, for the strategy dashboard.</summary>
[ApiController]
[Route("api/okrs")]
[Authorize(Policy = AuthConstants.Policies.Read)]
public sealed class OkrsController(IProductOsStore store) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Objective>>> List(CancellationToken ct) =>
        Ok(await store.ObjectivesWithKeyResultsAsync(ct));

    /// <summary>Add a key result under an objective. The objective must be in the active workspace.</summary>
    [HttpPost("objectives/{objectiveId:guid}/key-results")]
    [Authorize(Policy = AuthConstants.Policies.Write)]
    public async Task<ActionResult<KeyResult>> CreateKeyResult(
        Guid objectiveId, [FromBody] KeyResultRequest request, CancellationToken ct)
    {
        if (Validate(request) is { } error) return BadRequest(error);

        // Objectives carry the active-workspace filter, so this is null for out-of-scope objectives.
        if (await store.ObjectiveAsync(objectiveId, ct) is null)
            return NotFound($"Objective '{objectiveId}' was not found in the active workspace.");

        var kr = new KeyResult { Id = Guid.NewGuid(), ObjectiveId = objectiveId };
        Apply(kr, request);
        var created = await store.AddKeyResultAsync(kr, ct);
        return CreatedAtAction(nameof(List), null, created);
    }

    /// <summary>Update a key result. Scope is enforced through its parent objective.</summary>
    [HttpPut("key-results/{id:guid}")]
    [Authorize(Policy = AuthConstants.Policies.Write)]
    public async Task<ActionResult<KeyResult>> UpdateKeyResult(
        Guid id, [FromBody] KeyResultRequest request, CancellationToken ct)
    {
        if (Validate(request) is { } error) return BadRequest(error);

        var updated = await store.UpdateKeyResultAsync(id, kr => Apply(kr, request), ct);
        return updated is null ? NotFound() : Ok(updated);
    }

    /// <summary>Soft-delete a key result. Scope is enforced through its parent objective.</summary>
    [HttpDelete("key-results/{id:guid}")]
    [Authorize(Policy = AuthConstants.Policies.Delete)]
    public async Task<IActionResult> DeleteKeyResult(Guid id, CancellationToken ct) =>
        await store.SoftDeleteKeyResultAsync(id, ct) ? NoContent() : NotFound();

    private static string? Validate(KeyResultRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Description)) return "Description is required.";
        if (request.Description.Length > 400) return "Description must be 400 characters or fewer.";
        if (request.Baseline?.Length > 120) return "Baseline must be 120 characters or fewer.";
        if (request.Target?.Length > 120) return "Target must be 120 characters or fewer.";
        if (request.Current?.Length > 120) return "Current must be 120 characters or fewer.";
        if (request.Unit?.Length > 40) return "Unit must be 40 characters or fewer.";
        if (request.LinkedOutcome?.Length > 200) return "Linked outcome must be 200 characters or fewer.";
        return null;
    }

    private static void Apply(KeyResult kr, KeyResultRequest request)
    {
        kr.Description = request.Description.Trim();
        kr.Baseline = request.Baseline;
        kr.Target = request.Target;
        kr.Current = request.Current;
        kr.Unit = request.Unit;
        kr.LinkedOutcome = request.LinkedOutcome;
        kr.OwnerId = request.OwnerId;
        kr.Status = request.Status;
    }
}
