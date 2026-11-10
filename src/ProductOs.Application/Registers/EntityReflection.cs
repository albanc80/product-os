using System.Reflection;
using System.Text.RegularExpressions;

namespace ProductOs.Application.Registers;

/// <summary>Reflection helpers shared by the gap scanner and search (label + string-field access).</summary>
public static partial class EntityReflection
{
    /// <summary>Candidate "title" properties in priority order, used to label a record in lists.</summary>
    private static readonly string[] LabelProps =
        { "Title", "Name", "Statement", "Criterion", "DataDomain", "Area", "DisplayName", "Code" };

    [GeneratedRegex(@"\[[^\]\r\n]{1,60}\]", RegexOptions.Compiled)]
    public static partial Regex MarkerRegex();

    public static string LabelFor(object entity)
    {
        var type = entity.GetType();
        foreach (var name in LabelProps)
        {
            var p = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p?.GetValue(entity) is string s && !string.IsNullOrWhiteSpace(s))
                return s;
        }
        // Fall back to Code + first non-empty string.
        return FirstStringValue(entity) ?? type.Name;
    }

    public static IEnumerable<(string Name, string Value)> StringFields(object entity)
    {
        foreach (var p in entity.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (p.PropertyType != typeof(string) || !p.CanRead) continue;
            if (p.GetValue(entity) is string s && !string.IsNullOrWhiteSpace(s))
                yield return (p.Name, s);
        }
    }

    private static string? FirstStringValue(object entity) =>
        StringFields(entity).Select(f => f.Value).FirstOrDefault();
}
