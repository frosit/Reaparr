using System.Collections;
using Serilog.Events;

namespace Reaparr.Environment;

public class AppRuntimeInfo : IAppRuntimeInfo
{
    // Keep the same identifier across all runtime instances in this process.
    private static readonly string _processRunId = Guid.NewGuid().ToString("N");

    /// <inheritdoc/>
    public string AppRunId => _processRunId;

    public string DotnetEnvironment =>
        GetEnvironmentVariable(EnvKeys.DotNetEnvironment)
        ?? GetEnvironmentVariable(EnvKeys.AspNetCoreEnvironment)
        ?? "Production";

    /// <inheritdoc/>
    public bool IsAuthenticationDisabled => IsTrue(GetEnvironmentVariable(EnvKeys.DisableAuthentication));

    /// <inheritdoc/>
    public int AppPort
    {
        get
        {
            var ports = GetEnvironmentVariable(EnvKeys.DotNetHttpPorts);
            if (ports is not null)
            {
                var firstPort = ports.Split(';', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                if (int.TryParse(firstPort, out var parsedPort) && parsedPort is > 0 and <= 65535)
                    return parsedPort;
            }

            var urls =
                GetEnvironmentVariable(EnvKeys.DotNetUrls) ?? GetEnvironmentVariable(EnvKeys.AspNetCoreUrls);
            if (urls is not null)
            {
                foreach (var entry in urls.Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (TryGetUrlPort(entry, out var urlPort))
                        return urlPort;
                }
            }

            return 5000;
        }
    }

    /// <summary>
    /// Gets the configured Serilog log level from <c>LOG_LEVEL</c>. Defaults to Debug in Development and
    /// Information otherwise. Invalid values fall back to the environment default instead of enabling Debug noise.
    /// </summary>
    public LogEventLevel LogLevel
    {
        get
        {
            var configured = GetEnvironmentVariable(EnvKeys.LogLevel);
            if (TryParseLogLevel(configured, out var logLevel))
                return logLevel;

            return IsDevelopmentEnvironment ? LogEventLevel.Debug : LogEventLevel.Information;
        }
    }

    /// <inheritdoc/>
    public bool IsUnmasked => IsTrue(GetEnvironmentVariable(EnvKeys.Unmasked));

    /// <inheritdoc/>
    public bool IsTelemetryDisabled => IsTrue(GetEnvironmentVariable(EnvKeys.DisableTelemetry));

    /// <inheritdoc/>
    public bool IsDevelopmentEnvironment =>
        string.Equals(DotnetEnvironment, "Development", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public bool IsProductionEnvironment =>
        string.Equals(DotnetEnvironment, "Production", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public bool IsIntegrationTestMode => IsTrue(GetEnvironmentVariable(EnvKeys.IntegrationTestMode));

    /// <inheritdoc/>
    public bool IsDesktopEmbeddedDisabled => IsTrue(GetEnvironmentVariable(EnvKeys.DesktopEmbeddedDisabled));

    /// <inheritdoc/>
    public bool IsDesktopWebMode => IsTrue(GetEnvironmentVariable(EnvKeys.DesktopWebMode));

    /// <inheritdoc/>
    public string SEQ_Url => GetEnvironmentVariable(EnvKeys.SeqUrl) ?? string.Empty;

    /// <inheritdoc/>
    public string SEQ_ApiKey => GetEnvironmentVariable(EnvKeys.SeqApiKey) ?? string.Empty;

    /// <inheritdoc/>
    public int PUID => int.TryParse(GetEnvironmentVariable(EnvKeys.Puid), out var puid) ? puid : -1;

    /// <inheritdoc/>
    public int PGID => int.TryParse(GetEnvironmentVariable(EnvKeys.Pgid), out var pgid) ? pgid : -1;

    /// <inheritdoc/>
    public string? GitHubToken => GetEnvironmentVariable(EnvKeys.GitHubToken);

    /// <inheritdoc/>
    public string? AppImage => GetEnvironmentVariable(EnvKeys.AppImage);

    /// <inheritdoc/>
    public bool ShouldLogEnvVars => IsTrue(GetEnvironmentVariable(EnvKeys.LogEnvironmentVariables));

    #region Authentication

    /// <inheritdoc/>
    public string HeaderAuthTokenName => GetEnvironmentVariable(EnvKeys.AuthHeaderTokenName) ?? "X-Auth-User";

    #endregion

    #region Paths

    /// <inheritdoc/>
    public string? DataPath => GetPathVariable(EnvKeys.ReaparrDataPath);

    /// <inheritdoc/>
    public string? ConfigPath => GetPathVariable(EnvKeys.ReaparrConfigPath);

    /// <inheritdoc/>
    public string? DownloadsPath => GetPathVariable(EnvKeys.ReaparrDownloadsPath);

    /// <inheritdoc/>
    public string? MoviesPath => GetPathVariable(EnvKeys.ReaparrMoviesPath);

    /// <inheritdoc/>
    public string? TvShowsPath => GetPathVariable(EnvKeys.ReaparrTvShowsPath);

    /// <inheritdoc/>
    public string? MusicPath => GetPathVariable(EnvKeys.ReaparrMusicPath);

    /// <inheritdoc/>
    public string? PhotosPath => GetPathVariable(EnvKeys.ReaparrPhotosPath);

    /// <inheritdoc/>
    public string? OtherPath => GetPathVariable(EnvKeys.ReaparrOtherPath);

    /// <inheritdoc/>
    public string? GamesPath => GetPathVariable(EnvKeys.ReaparrGamesPath);

    #endregion

    public static string? GetEnvironmentVariable(string key)
    {
        var value = System.Environment.GetEnvironmentVariable(key)?.Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static string? GetPathVariable(string key)
    {
        var value = GetEnvironmentVariable(key);
        if (value is null)
            return null;

        if (
            value == "~"
            || value.StartsWith("~/", StringComparison.Ordinal)
            || value.StartsWith("~\\", StringComparison.Ordinal)
        )
        {
            var userProfile = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(userProfile))
                value = value.Length <= 2 ? userProfile : Path.Combine(userProfile, value[2..]);
        }

        try
        {
            return Path.GetFullPath(value);
        }
        catch (Exception)
        {
            return value;
        }
    }

    private static bool TryParseLogLevel(string? value, out LogEventLevel logLevel)
    {
        logLevel = default;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var normalized = value.Trim();
        switch (normalized.ToUpperInvariant())
        {
            case "TRACE":
            case "VERBOSE":
                logLevel = LogEventLevel.Verbose;
                return true;
            case "DBG":
            case "DEBUG":
                logLevel = LogEventLevel.Debug;
                return true;
            case "INFO":
            case "INFORMATION":
                logLevel = LogEventLevel.Information;
                return true;
            case "WARN":
            case "WARNING":
                logLevel = LogEventLevel.Warning;
                return true;
            case "ERR":
            case "ERROR":
                logLevel = LogEventLevel.Error;
                return true;
            case "FATAL":
            case "CRITICAL":
                logLevel = LogEventLevel.Fatal;
                return true;
        }

        return Enum.TryParse(normalized, true, out logLevel);
    }

    private static bool TryGetUrlPort(string? url, out int port)
    {
        port = 0;
        if (string.IsNullOrWhiteSpace(url))
            return false;

        var trimmed = url.Trim();
        var schemeSeparator = trimmed.IndexOf("://", StringComparison.Ordinal);
        var remainder = schemeSeparator >= 0 ? trimmed[(schemeSeparator + 3)..] : trimmed;
        var pathSeparator = remainder.IndexOfAny(['/', '?', '#']);
        var authority = pathSeparator >= 0 ? remainder[..pathSeparator] : remainder;
        var colonIndex = authority.LastIndexOf(':');
        if (colonIndex < 0)
            return false;

        return int.TryParse(authority[(colonIndex + 1)..], out port) && port is > 0 and <= 65535;
    }

    public IReadOnlyDictionary<string, string?> GetAllEnvironmentVariables =>
        System
            .Environment.GetEnvironmentVariables()
            .Cast<DictionaryEntry>()
            .ToDictionary(entry => entry.Key.ToString()!, entry => entry.Value?.ToString());

    /// <summary>
    /// Determines if the value is true.
    /// </summary>
    /// <param name="value"></param>
    private static bool IsTrue(string? value) =>
        value is not null
        && (string.Equals(value, Convert.ToString(true), StringComparison.OrdinalIgnoreCase) || value == "1");
}
