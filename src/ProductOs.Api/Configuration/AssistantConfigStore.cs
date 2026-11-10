using System.Globalization;
using System.Text;
using ProductOs.Api.Auth;
using ProductOs.Infrastructure.Assistant;

namespace ProductOs.Api.Configuration;

/// <summary>Reads one active connection from the local settings file without promoting its secrets to process variables.</summary>
public sealed class AssistantConfigStore(IWebHostEnvironment environment, IConfiguration configuration)
{
    private readonly string _path = ResolvePath(environment, configuration);
    private readonly object _gate = new();
    public bool UsesDockerHost => environment.IsEnvironment("Local");

    public static string ResolvePath(IHostEnvironment environment, IConfiguration configuration) =>
        Path.Combine(configuration["LocalSettings:Directory"] ?? environment.ContentRootPath, ".env");

    public AssistantOptions Resolve()
    {
        lock (_gate)
        {
            return AssistantOptions.FromConfiguration(configuration,
                AuthenticationSetup.IsLocalEnvironment(environment) ? ReadValues() : null, UsesDockerHost);
        }
    }

    public AssistantOptions Save(Func<AssistantOptions, AssistantOptions> edit)
    {
        lock (_gate)
        {
            var values = ReadValues();
            var next = edit(AssistantOptions.FromConfiguration(configuration, values, UsesDockerHost));
            values["Assistant__Provider"] = next.Provider.Id;
            values["Assistant__Endpoint"] = next.Endpoint?.AbsoluteUri ?? "";
            values["Assistant__Deployment"] = next.Deployment ?? "";
            values["Assistant__ApiKey"] = next.ApiKey ?? "";
            values["Assistant__Temperature"] = next.Temperature.ToString(CultureInfo.InvariantCulture);
            values["Assistant__MaxOutputTokens"] = next.MaxOutputTokens.ToString(CultureInfo.InvariantCulture);
            WriteValues(values);
            return next;
        }
    }

    private Dictionary<string, string> ReadValues()
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(_path))
            return values;

        foreach (var raw in File.ReadLines(_path))
        {
            var line = raw.Trim();
            var separator = line.IndexOf('=');
            if (separator <= 0 || line[0] == '#')
                continue;
            values[line[..separator].Trim()] = DotEnv.Unquote(line[(separator + 1)..].Trim());
        }

        return values;
    }

    private void WriteValues(Dictionary<string, string> values)
    {
        var temporary = $"{_path}.{Guid.NewGuid():N}.tmp";
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var writer = new StreamWriter(new FileStream(temporary, options), new UTF8Encoding(false)))
            {
                writer.WriteLine("# Product OS local settings. Keep this file private.");
                foreach (var (key, value) in values)
                    writer.WriteLine($"{key}=\"{value}\"");
            }
            File.Move(temporary, _path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
