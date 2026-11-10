using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using ProductOs.Application.Abstractions;
using ProductOs.Application.Models;
using ProductOs.Domain.Common;

namespace ProductOs.Application.Registers;

/// <summary>
/// The Processor layer for registers (§6): validates and binds JSON payloads, applies the
/// uniform CRUD + soft-delete behavior for every register, and delegates persistence to
/// <see cref="IRegisterRepository"/>. One implementation serves all ~16 registers (§4.1).
/// </summary>
public interface IRegisterProcessor
{
    IReadOnlyList<RegisterDescriptor> Registers();
    RegisterDescriptor Describe(string slug);
    Task<PagedResult<object>> ListAsync(string slug, RegisterQuery query, CancellationToken ct);
    Task<object?> GetAsync(string slug, Guid id, CancellationToken ct);
    Task<object> CreateAsync(string slug, JsonElement body, CancellationToken ct);
    Task<object?> UpdateAsync(string slug, Guid id, JsonElement body, CancellationToken ct);
    Task<bool> DeleteAsync(string slug, Guid id, CancellationToken ct);
}

public sealed class RegisterProcessor(RegisterCatalog catalog, IRegisterRepository repo) : IRegisterProcessor
{
    public IReadOnlyList<RegisterDescriptor> Registers() => catalog.All;

    public RegisterDescriptor Describe(string slug) =>
        catalog.Find(slug) ?? throw new RegisterNotFoundException(slug);

    public Task<PagedResult<object>> ListAsync(string slug, RegisterQuery query, CancellationToken ct)
    {
        var type = ResolveType(slug);
        return ListInternalAsync(type, query, ct);
    }

    private async Task<PagedResult<object>> ListInternalAsync(Type type, RegisterQuery query, CancellationToken ct)
    {
        var (items, total) = await repo.ListAsync(type, query, ct);
        return new PagedResult<object> { Items = items, Total = total, Skip = query.Skip, Take = query.Take };
    }

    public Task<object?> GetAsync(string slug, Guid id, CancellationToken ct) =>
        repo.GetAsync(ResolveType(slug), id, ct);

    public async Task<object> CreateAsync(string slug, JsonElement body, CancellationToken ct)
    {
        var type = ResolveType(slug);
        var entity = Deserialize(type, body);
        entity.Id = entity.Id == Guid.Empty ? Guid.NewGuid() : entity.Id;
        Validate(entity);
        await repo.AddAsync(entity, ct);
        return entity;
    }

    public async Task<object?> UpdateAsync(string slug, Guid id, JsonElement body, CancellationToken ct)
    {
        var type = ResolveType(slug);
        var incoming = Deserialize(type, body);
        Validate(incoming);
        return await repo.UpdateAsync(type, id, tracked => EntityBinder.CopyEditable(incoming, tracked), ct);
    }

    public Task<bool> DeleteAsync(string slug, Guid id, CancellationToken ct) =>
        repo.SoftDeleteAsync(ResolveType(slug), id, ct);

    private Type ResolveType(string slug) =>
        catalog.ResolveType(slug) ?? throw new RegisterNotFoundException(slug);

    private static BaseEntity Deserialize(Type type, JsonElement body)
    {
        BaseEntity? obj;
        try
        {
            obj = (BaseEntity?)body.Deserialize(type, ProductOsJson.Options);
        }
        catch (JsonException ex)
        {
            // Malformed field value (e.g. a non-GUID or non-numeric string) → clean 400, not a 500.
            throw new RegisterValidationException(
                new Dictionary<string, string[]> { ["$"] = [$"Request body could not be parsed: {ex.Message}"] });
        }

        return obj
               ?? throw new RegisterValidationException(
                   new Dictionary<string, string[]> { ["$"] = ["Request body could not be parsed."] });
    }

    private static void Validate(object entity)
    {
        var ctx = new ValidationContext(entity);
        var results = new List<ValidationResult>();
        if (Validator.TryValidateObject(entity, ctx, results, validateAllProperties: true))
            return;

        var errors = results
            .SelectMany(r => (r.MemberNames.Any() ? r.MemberNames : new[] { "$" })
                .Select(m => (Member: m, r.ErrorMessage)))
            .GroupBy(x => x.Member)
            .ToDictionary(g => g.Key, g => g.Select(x => x.ErrorMessage ?? "Invalid").ToArray());

        throw new RegisterValidationException(errors);
    }
}
