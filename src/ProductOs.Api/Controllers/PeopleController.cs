using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductOs.Api.Auth;
using ProductOs.Api.Contracts;
using ProductOs.Application.Abstractions;
using ProductOs.Domain.Entities;

namespace ProductOs.Api.Controllers;

/// <summary>The owner directory (§5.1). Ownership fields reference these people, making the RACI real.</summary>
[ApiController]
[Route("api/people")]
[Authorize(Policy = AuthConstants.Policies.Read)]
public sealed class PeopleController(IProductOsStore store) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Person>>> List(
        [FromQuery] bool includeInactive = false,
        CancellationToken ct = default) =>
        Ok(await store.PeopleAsync(includeInactive, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Person>> Get(Guid id, CancellationToken ct)
    {
        var person = await store.PersonAsync(id, ct);
        return person is null ? NotFound() : Ok(person);
    }

    [HttpPost]
    [Authorize(Policy = AuthConstants.Policies.Admin)]
    public async Task<ActionResult<Person>> Create([FromBody] CreatePersonRequest request, CancellationToken ct)
    {
        if (Validate(request.DisplayName, request.Email, request.Title, request.SuggestedArea) is { } error)
            return BadRequest(error);

        var person = new Person
        {
            Id = Guid.NewGuid(),
            DisplayName = request.DisplayName.Trim(),
            Email = request.Email,
            Title = request.Title,
            SuggestedArea = request.SuggestedArea,
            ManagerId = request.ManagerId
        };
        var created = await store.AddPersonAsync(person, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = AuthConstants.Policies.Admin)]
    public async Task<ActionResult<Person>> Update(Guid id, [FromBody] UpdatePersonRequest request, CancellationToken ct)
    {
        if (Validate(request.DisplayName, request.Email, request.Title, request.SuggestedArea) is { } error)
            return BadRequest(error);
        if (request.ManagerId == id)
            return BadRequest("A person cannot be their own manager.");

        var updated = await store.UpdatePersonAsync(id, person =>
        {
            person.DisplayName = request.DisplayName.Trim();
            person.Email = request.Email;
            person.Title = request.Title;
            person.SuggestedArea = request.SuggestedArea;
            person.ManagerId = request.ManagerId;
            person.IsActive = request.IsActive;
        }, ct);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = AuthConstants.Policies.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        await store.SoftDeletePersonAsync(id, ct) ? NoContent() : NotFound();

    private static string? Validate(string displayName, string? email, string? title, string? suggestedArea)
    {
        if (string.IsNullOrWhiteSpace(displayName)) return "DisplayName is required.";
        if (displayName.Length > 200) return "DisplayName must be 200 characters or fewer.";
        if (email?.Length > 256) return "Email must be 256 characters or fewer.";
        if (title?.Length > 200) return "Title must be 200 characters or fewer.";
        if (suggestedArea?.Length > 400) return "Suggested area must be 400 characters or fewer.";
        return null;
    }
}
