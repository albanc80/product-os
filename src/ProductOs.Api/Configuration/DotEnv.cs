namespace ProductOs.Api.Configuration;

/// <summary>
/// Minimal <c>.env</c> loader. .NET has no built-in support for <c>.env</c> files, so this reads a
/// local one at startup and promotes each <c>KEY=VALUE</c> line into a process environment variable
/// — but only when that variable is not already set, so real OS/container environment variables
/// always win. Kept dependency-free on purpose (repo rule: prefer the standard library).
///
/// Call it just after <see cref="WebApplication.CreateBuilder(string[])"/> with the content-root
/// path, then re-add the environment-variable configuration provider
/// (<c>builder.Configuration.AddEnvironmentVariables()</c>) so the promoted values surface in
/// configuration. Assistant settings are read separately so changes apply without a restart.
/// </summary>
public static class DotEnv
{
    /// <summary>Loads <paramref name="path"/> if it exists; a missing or unreadable file is a no-op.</summary>
    public static void Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;

            var separator = line.IndexOf('=');
            if (separator <= 0)
                continue;

            var key = line[..separator].Trim();
            if (key.Length == 0 || key.StartsWith("Assistant__", StringComparison.OrdinalIgnoreCase))
                continue;

            var value = Unquote(line[(separator + 1)..].Trim());

            // Process/OS environment variables take precedence over the file.
            if (Environment.GetEnvironmentVariable(key) is null)
                Environment.SetEnvironmentVariable(key, value);
        }
    }

    /// <summary>Strips a single pair of matching surrounding quotes, if present.</summary>
    internal static string Unquote(string value) =>
        value.Length >= 2 &&
        ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\''))
            ? value[1..^1]
            : value;
}
