using ProductOs.Application.Abstractions;
using ProductOs.Application.Models;
using ProductOs.Domain.Common;

namespace ProductOs.Application.Search;

/// <summary>
/// Cross-register search (§5.3). MVP does a case-insensitive contains scan across the string
/// fields of every register — adequate for a local project tracker (dozens–hundreds of
/// rows per register). Postgres full-text search (tsvector) is the documented upgrade path.
/// </summary>
public interface ISearchService
{
    Task<IReadOnlyList<SearchHit>> SearchAsync(string term, int max, CancellationToken ct);
}

public sealed class SearchService(Registers.RegisterCatalog catalog, IRegisterRepository repo) : ISearchService
{
    public async Task<IReadOnlyList<SearchHit>> SearchAsync(string term, int max, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(term))
            return Array.Empty<SearchHit>();

        var hits = new List<SearchHit>();
        foreach (var d in catalog.All)
        {
            var rows = await repo.AllAsync(d.ClrType, includeDeleted: false, ct);
            foreach (var entity in rows)
            {
                var match = Registers.EntityReflection.StringFields(entity)
                    .FirstOrDefault(f => f.Value.Contains(term, StringComparison.OrdinalIgnoreCase));

                if (match.Value is null) continue;

                hits.Add(new SearchHit
                {
                    RegisterSlug = d.Slug,
                    RegisterName = d.DisplayName,
                    Layer = d.Layer,
                    EntityId = ((BaseEntity)entity).Id,
                    Title = Registers.EntityReflection.LabelFor(entity),
                    Snippet = Snippet(match.Value, term)
                });

                if (hits.Count >= max) return hits;
            }
        }

        return hits;
    }

    private static string Snippet(string text, string term)
    {
        var idx = text.IndexOf(term, StringComparison.OrdinalIgnoreCase);
        var start = Math.Max(0, idx - 30);
        var len = Math.Min(text.Length - start, term.Length + 60);
        var slice = text.Substring(start, len).Trim();
        return (start > 0 ? "…" : "") + slice + (start + len < text.Length ? "…" : "");
    }
}
