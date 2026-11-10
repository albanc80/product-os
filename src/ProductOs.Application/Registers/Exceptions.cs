namespace ProductOs.Application.Registers;

/// <summary>Thrown when a slug does not map to a known register (API → 404).</summary>
public sealed class RegisterNotFoundException(string slug)
    : Exception($"Unknown register '{slug}'.")
{
    public string Slug { get; } = slug;
}

/// <summary>Thrown when a payload fails validation (API → 400).</summary>
public sealed class RegisterValidationException(IReadOnlyDictionary<string, string[]> errors)
    : Exception("One or more validation errors occurred.")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}
