using System.Collections;
using System.Reflection;
using ProductOs.Domain.Common;

namespace ProductOs.Application.Registers;

/// <summary>
/// Copies editable scalar fields from a deserialized payload onto a tracked entity for PUT
/// (full-replace) semantics, while protecting server-owned fields (id + audit) and skipping
/// navigation collections. Child collections are managed through their own endpoints (MVP).
/// </summary>
public static class EntityBinder
{
    private static readonly HashSet<string> Protected = new(StringComparer.Ordinal)
    {
        nameof(BaseEntity.Id),
        nameof(BaseEntity.CreatedBy), nameof(BaseEntity.CreatedAt),
        nameof(BaseEntity.UpdatedBy), nameof(BaseEntity.UpdatedAt),
        nameof(BaseEntity.IsDeleted),
        // Server-owned: workspace scope is stamped from the active workspace context, never
        // set by a client payload. Guards the generic PUT path from cross-workspace moves.
        nameof(ScopedEntity.WorkspaceId)
    };

    public static void CopyEditable(object source, object dest)
    {
        var type = source.GetType();
        foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!p.CanRead || !p.CanWrite) continue;
            if (Protected.Contains(p.Name)) continue;
            if (IsCollection(p.PropertyType)) continue;

            p.SetValue(dest, p.GetValue(source));
        }
    }

    private static bool IsCollection(Type t) =>
        t != typeof(string) && typeof(IEnumerable).IsAssignableFrom(t);
}
