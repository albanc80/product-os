using System.Reflection;
using ProductOs.Application.Abstractions;
using ProductOs.Application.Models;
using ProductOs.Domain.Common;

namespace ProductOs.Application.Gaps;

/// <summary>
/// Produces the Gap Report (§5.4): every record that is incomplete because a required
/// (<c>[Gap]</c>) field is empty, or still carries a workbook-style "[assign]/[confirm]" marker.
/// This is the feature that turns the artifacts' open items into a live, ownable backlog.
/// </summary>
public interface IGapScanner
{
    Task<IReadOnlyList<GapItem>> ScanAllAsync(CancellationToken ct);
    Task<IReadOnlyList<GapItem>> ScanAsync(string slug, CancellationToken ct);
}

public sealed class GapScanner(Registers.RegisterCatalog catalog, IRegisterRepository repo) : IGapScanner
{
    public async Task<IReadOnlyList<GapItem>> ScanAllAsync(CancellationToken ct)
    {
        var gaps = new List<GapItem>();
        foreach (var d in catalog.All)
            gaps.AddRange(await ScanDescriptorAsync(d, ct));
        return gaps;
    }

    public async Task<IReadOnlyList<GapItem>> ScanAsync(string slug, CancellationToken ct)
    {
        var d = catalog.Find(slug) ?? throw new Registers.RegisterNotFoundException(slug);
        return await ScanDescriptorAsync(d, ct);
    }

    private async Task<IReadOnlyList<GapItem>> ScanDescriptorAsync(RegisterDescriptor d, CancellationToken ct)
    {
        var rows = await repo.AllAsync(d.ClrType, includeDeleted: false, ct);
        var gaps = new List<GapItem>();

        foreach (var entity in rows)
        {
            var id = ((BaseEntity)entity).Id;
            var label = Registers.EntityReflection.LabelFor(entity);

            foreach (var p in entity.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                // 1) Required-for-completeness fields that are empty.
                var gapAttr = p.GetCustomAttribute<GapAttribute>();
                if (gapAttr is not null && IsEmpty(p.GetValue(entity)))
                {
                    gaps.Add(new GapItem
                    {
                        RegisterSlug = d.Slug, RegisterName = d.DisplayName, Layer = d.Layer,
                        EntityId = id, EntityLabel = label, Field = p.Name,
                        Kind = GapKind.MissingRequired, Hint = gapAttr.Hint
                    });
                }

                // 2) String fields still carrying an open marker like "[assign]".
                if (p.PropertyType == typeof(string) && p.GetValue(entity) is string s && !string.IsNullOrEmpty(s))
                {
                    foreach (System.Text.RegularExpressions.Match m in Registers.EntityReflection.MarkerRegex().Matches(s))
                    {
                        gaps.Add(new GapItem
                        {
                            RegisterSlug = d.Slug, RegisterName = d.DisplayName, Layer = d.Layer,
                            EntityId = id, EntityLabel = label, Field = p.Name,
                            Kind = GapKind.OpenMarker, Marker = m.Value
                        });
                    }
                }
            }
        }

        return gaps;
    }

    private static bool IsEmpty(object? value) => value switch
    {
        null => true,
        string s => string.IsNullOrWhiteSpace(s),
        Guid g => g == Guid.Empty,
        _ => false
    };
}
