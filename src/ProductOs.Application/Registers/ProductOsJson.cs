using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProductOs.Application.Registers;

/// <summary>Shared JSON options: camelCase, string enums, case-insensitive, ignore nulls on write.</summary>
public static class ProductOsJson
{
    public static readonly JsonSerializerOptions Options = Create();

    private static JsonSerializerOptions Create()
    {
        var o = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
        o.Converters.Add(new JsonStringEnumConverter());
        return o;
    }
}
