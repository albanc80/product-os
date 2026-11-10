using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using ProductOs.Application.Models;
using ProductOs.Domain.Common;

namespace ProductOs.Application.Registers;

/// <summary>
/// Builds the register inventory by reflecting over <c>[Register]</c>-decorated entities in the
/// Domain assembly (§3). One source of truth for slugs, layers, module grouping, and field
/// metadata — consumed by the API router, the SPA nav, and the config-driven grids.
/// </summary>
public sealed class RegisterCatalog
{
    private readonly IReadOnlyList<RegisterDescriptor> _descriptors;
    private readonly Dictionary<string, RegisterDescriptor> _bySlug;

    public RegisterCatalog()
    {
        _descriptors = typeof(RegisterAttribute).Assembly
            .GetTypes()
            .Select(t => new { Type = t, Attr = t.GetCustomAttribute<RegisterAttribute>() })
            .Where(x => x.Attr is not null)
            .Select(x => Describe(x.Type, x.Attr!))
            .OrderBy(d => d.Layer).ThenBy(d => d.DisplayName)
            .ToList();

        _bySlug = _descriptors.ToDictionary(d => d.Slug, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<RegisterDescriptor> All => _descriptors;

    public RegisterDescriptor? Find(string slug) =>
        _bySlug.TryGetValue(slug, out var d) ? d : null;

    public Type? ResolveType(string slug) => Find(slug)?.ClrType;

    private static RegisterDescriptor Describe(Type type, RegisterAttribute attr)
    {
        var fields = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.CanWrite)
            .Where(p => !IsCollection(p.PropertyType))
            .Select(ToFieldDescriptor)
            .ToList();

        return new RegisterDescriptor
        {
            Slug = attr.Slug,
            DisplayName = attr.DisplayName,
            Layer = attr.Layer,
            Module = attr.Module,
            ClrType = type,
            Fields = fields
        };
    }

    private static FieldDescriptor ToFieldDescriptor(PropertyInfo p)
    {
        var gap = p.GetCustomAttribute<GapAttribute>();
        var underlying = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
        var isOwnerRef = p.Name.EndsWith("OwnerId", StringComparison.Ordinal)
                         || p.Name is "OwnerId" or "PrimaryOwnerId" or "BackupOwnerId" or "DecidedById" or "ReviewerId" or "PersonId";

        return new FieldDescriptor
        {
            Name = p.Name,
            ClrType = underlying.Name,
            IsRequired = p.GetCustomAttribute<RequiredAttribute>() is not null,
            IsGap = gap is not null,
            GapHint = gap?.Hint,
            IsOwnerRef = isOwnerRef,
            EnumValues = underlying.IsEnum ? Enum.GetNames(underlying) : null
        };
    }

    private static bool IsCollection(Type t) =>
        t != typeof(string) && typeof(IEnumerable).IsAssignableFrom(t);
}
