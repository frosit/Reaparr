using System.Globalization;
using Reaparr.Environment;

namespace Reaparr.AppHost;

/// <summary>
/// Parses startup options and maps them to the environment variables consumed by Reaparr and ASP.NET Core.
/// </summary>
internal sealed class AppCommandLineOptions
{
    private const string LOG_LEVEL_VALUES =
        "Verbose, Debug, Information, Warning, Error, Fatal (aliases: trace, dbg, info, warn, err, critical)";

    private readonly Dictionary<string, string> _environmentOverrides;

    private AppCommandLineOptions()
    {
        _environmentOverrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    public bool ShowHelp { get; private set; }

    public bool ShowVersion { get; private set; }

    public int? Port { get; private set; }

    public string? Host { get; private set; }

    public string? Urls { get; private set; }

    public List<string> RemainingArguments { get; } = [];

    public IReadOnlyDictionary<string, string> EnvironmentOverrides => _environmentOverrides;

    public static Result<AppCommandLineOptions> Parse(IReadOnlyList<string> args)
    {
        var options = new AppCommandLineOptions();
        var hasHostArguments = args.Any(argument =>
            argument.StartsWith("--contentroot", StringComparison.OrdinalIgnoreCase)
        );
        for (var index = 0; index < args.Count; index++)
        {
            var argument = args[index];
            if (argument is "--help" or "-h" or "/?")
            {
                options.ShowHelp = true;
                return Result.Ok(options);
            }

            if (argument is "--version" or "-v")
            {
                options.ShowVersion = true;
                return Result.Ok(options);
            }

            if (argument.StartsWith("--veloapp", StringComparison.OrdinalIgnoreCase))
            {
                options.RemainingArguments.Add(argument);
                continue;
            }

            if (!argument.StartsWith('-') || argument == "-")
                return Result.Fail<AppCommandLineOptions>(
                    $"Unexpected argument '{argument}'. Use --help to list supported options."
                );

            var (name, inlineValue) = SplitOption(argument);
            if (IsHostPassThroughOption(name))
            {
                options.RemainingArguments.Add(argument);
                if (inlineValue is null && index + 1 < args.Count)
                {
                    index++;
                    options.RemainingArguments.Add(args[index]);
                }
                continue;
            }
            if (
                name
                is "--web"
                    or "--server"
                    or "--unmasked"
                    or "--no-mask"
                    or "--no-telemetry"
                    or "--disable-telemetry"
            )
            {
                if (inlineValue is not null)
                    return Result.Fail<AppCommandLineOptions>($"Option '{name}' does not accept a value.");

                switch (name)
                {
                    case "--web":
                    case "--server":
                        options._environmentOverrides[EnvKeys.DesktopWebMode] = "true";
                        break;
                    case "--unmasked":
                    case "--no-mask":
                        options._environmentOverrides[EnvKeys.Unmasked] = "true";
                        break;
                    default:
                        options._environmentOverrides[EnvKeys.DisableTelemetry] = "true";
                        break;
                }
                continue;
            }

            if (name is "--browser" or "--no-window" or "--browser-only")
            {
                if (inlineValue is not null)
                    return Result.Fail<AppCommandLineOptions>($"Option '{name}' does not accept a value.");
                options._environmentOverrides[EnvKeys.DesktopEmbeddedDisabled] = "true";
                continue;
            }

            if (name is "--help" or "-h" or "--version" or "-v")
                continue;

            var readResult = TryReadValue(args, ref index, name, inlineValue);
            if (readResult.Error is not null)
                return Result.Fail<AppCommandLineOptions>(readResult.Error);
            var value = readResult.Value!;
            if (name != "--env" && string.IsNullOrWhiteSpace(value))
                return Result.Fail<AppCommandLineOptions>($"Option '{name}' requires a non-empty value.");

            switch (name)
            {
                case "--environment":
                case "-e":
                    ApplyEnvironment(options, EnvKeys.DotNetEnvironment, value);
                    break;
                case "--port":
                case "-p":
                    if (
                        !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var port)
                        || port is < 1 or > 65535
                    )
                        return Result.Fail<AppCommandLineOptions>("Port must be an integer between 1 and 65535.");
                    options.Port = port;
                    break;
                case "--host":
                    if (string.IsNullOrWhiteSpace(value) || value.Contains("://", StringComparison.Ordinal))
                        return Result.Fail<AppCommandLineOptions>(
                            "Host must be a hostname or bind address such as localhost, 0.0.0.0, or ::."
                        );
                    options.Host = value.Trim();
                    break;
                case "--urls":
                    options.Urls = value;
                    break;
                case "--config-dir":
                case "--config-path":
                case "--config":
                    ApplyEnvironment(options, EnvKeys.ReaparrConfigPath, value);
                    break;
                case "--data-path":
                case "--data-dir":
                    ApplyEnvironment(options, EnvKeys.ReaparrDataPath, value);
                    break;
                case "--downloads-path":
                case "--downloads-dir":
                    ApplyEnvironment(options, EnvKeys.ReaparrDownloadsPath, value);
                    break;
                case "--movies-path":
                    ApplyEnvironment(options, EnvKeys.ReaparrMoviesPath, value);
                    break;
                case "--tvshows-path":
                    ApplyEnvironment(options, EnvKeys.ReaparrTvShowsPath, value);
                    break;
                case "--music-path":
                    ApplyEnvironment(options, EnvKeys.ReaparrMusicPath, value);
                    break;
                case "--photos-path":
                    ApplyEnvironment(options, EnvKeys.ReaparrPhotosPath, value);
                    break;
                case "--other-path":
                    ApplyEnvironment(options, EnvKeys.ReaparrOtherPath, value);
                    break;
                case "--games-path":
                    ApplyEnvironment(options, EnvKeys.ReaparrGamesPath, value);
                    break;
                case "--log-level":
                    if (!IsKnownLogLevel(value))
                        return Result.Fail<AppCommandLineOptions>(
                            $"Unknown log level '{value}'. Supported values: {LOG_LEVEL_VALUES}."
                        );
                    ApplyEnvironment(options, EnvKeys.LogLevel, value);
                    break;
                case "--seq-url":
                    ApplyEnvironment(options, EnvKeys.SeqUrl, value);
                    break;
                case "--seq-api-key":
                    ApplyEnvironment(options, EnvKeys.SeqApiKey, value);
                    break;
                case "--auth-header":
                    ApplyEnvironment(options, EnvKeys.AuthHeaderTokenName, value);
                    break;
                case "--github-token":
                    ApplyEnvironment(options, EnvKeys.GitHubToken, value);
                    break;
                case "--env":
                    var envResult = ApplyKeyValueEnvironment(options, value);
                    if (envResult.IsFailed)
                        return envResult;
                    break;
                default:
                    if (hasHostArguments)
                    {
                        options.RemainingArguments.Add(argument);
                        if (inlineValue is null && index + 1 < args.Count)
                        {
                            index++;
                            options.RemainingArguments.Add(args[index]);
                        }
                        break;
                    }

                    return Result.Fail<AppCommandLineOptions>(
                        $"Unknown option '{name}'. Use --help to list supported options."
                    );
            }
        }

        return Result.Ok(options);
    }

    /// <summary>
    /// Applies parsed overrides to the current process environment before runtime info, paths, logging, or the web host read them.
    /// </summary>
    public void ApplyToEnvironment()
    {
        foreach (var (key, value) in _environmentOverrides)
            System.Environment.SetEnvironmentVariable(key, value);

        if (Urls is not null)
        {
            System.Environment.SetEnvironmentVariable(EnvKeys.DotNetUrls, Urls);
            System.Environment.SetEnvironmentVariable(EnvKeys.DotNetHttpPorts, null);
            return;
        }

        if (Port is null && Host is null)
            return;

        var port = Port ?? new AppRuntimeInfo().AppPort;
        var host = string.IsNullOrWhiteSpace(Host) ? "localhost" : Host!;
        var formattedHost = host.Contains(':', StringComparison.Ordinal) && !host.StartsWith('[') ? $"[{host}]" : host;
        var url = $"http://{formattedHost}:{port}";
        System.Environment.SetEnvironmentVariable(EnvKeys.DotNetUrls, url);
        System.Environment.SetEnvironmentVariable(EnvKeys.DotNetHttpPorts, null);
    }

    public static string GetHelpText(IAppBuildInfo buildInfo) => $$"""
        Reaparr {{buildInfo.InformationalVersion}} ({{buildInfo.Version}})

        Usage:
          Reaparr.AppHost [options]
          Reaparr.AppHost --web [--host <host>] [--port <port>]
          Reaparr.AppHost --browser [--port <port>]

        Runtime / networking:
          --environment, -e <name>   Development or Production (sets DOTNET_ENVIRONMENT)
          --host <host>              Bind host: localhost (default), 0.0.0.0, ::, ...
          --port, -p <port>          HTTP port (default 5000 / existing env)
          --urls <urls>              ASP.NET Core listen URLs (semicolon separated)
          --web, --server            Run as a web server only; no desktop window or browser
          --browser, --no-window     Run desktop build in external-browser fallback mode

        Paths:
          --config-dir, --config-path, --config <dir>  Config/database/log root
          --data-path, --data-dir <dir>                Media data root
          --downloads-path <dir>                       Default downloads destination
          --movies-path <dir>                          Default movies destination
          --tvshows-path <dir>                         Default TV shows destination
          --music-path <dir>                           Default music destination
          --photos-path <dir>                          Default photos destination
          --other-path <dir>                           Default other-videos destination
          --games-path <dir>                           Default games destination

        Logging / telemetry / integrations:
          --log-level <level>        Verbose/Debug/Information/Warning/Error/Fatal
          --unmasked                 Disable log masking (development only)
          --no-telemetry             Force telemetry off without changing saved preference
          --seq-url <url>            Enable Serilog Seq sink
          --seq-api-key <key>        Seq API key
          --auth-header <name>       Header used by trusted-proxy header auth (default X-Auth-User)
          --github-token <token>     GitHub API token for update checks/requests
          --env <KEY=VALUE>          Set any environment variable (repeatable)

        General:
          --help, -h                 Show this help
          --version, -v              Show version and runtime metadata

        Notes:
          CLI options override environment variables and persisted settings.
          Relative path overrides are resolved to absolute paths before startup.
          Configuration is read from <config-dir>/ReaparrSettings.json (default: %LOCALAPPDATA%\\Reaparr on Windows, ~/.config/Reaparr on Linux).
        """;

    public static string GetVersionText(IAppBuildInfo buildInfo) =>
        $"Reaparr {buildInfo.InformationalVersion} (version {buildInfo.Version}, mode {buildInfo.RuntimeMode}, rid {buildInfo.RuntimeIdentifier}, os {buildInfo.CurrentOS})";

    private static void ApplyEnvironment(AppCommandLineOptions options, string key, string value)
    {
        options._environmentOverrides[key] = value.Trim();
    }

    private static Result ApplyKeyValueEnvironment(AppCommandLineOptions options, string value)
    {
        var equalsIndex = value.IndexOf('=', StringComparison.Ordinal);
        if (equalsIndex <= 0)
            return Result.Fail("--env expects KEY=VALUE.");

        var key = value[..equalsIndex].Trim();
        var envValue = value[(equalsIndex + 1)..].Trim();
        if (!IsValidEnvironmentKey(key))
            return Result.Fail($"Invalid environment variable name '{key}'.");

        options._environmentOverrides[key] = envValue;
        return Result.Ok();
    }

    private static bool IsValidEnvironmentKey(string key)
    {
        if (key.Length == 0)
            return false;

        if (!(char.IsAsciiLetter(key[0]) || key[0] == '_'))
            return false;

        return key.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');
    }

    private static bool IsHostPassThroughOption(string name) =>
        name
            is "--contentroot"
                or "--applicationname"
                or "--webroot"
                or "--startupassembly"
                or "--hostingstartupassemblies"
                or "--hostingstartupexcludeassemblies"
                or "--detailederrors"
                or "--capturestartuperrors"
                or "--preventhostingstartup"
                or "--suppressstatusmessages"
                or "--shutdowntimeoutseconds";

    private static bool IsKnownLogLevel(string value)
    {
        switch (value.Trim().ToUpperInvariant())
        {
            case "TRACE":
            case "VERBOSE":
            case "DBG":
            case "DEBUG":
            case "INFO":
            case "INFORMATION":
            case "WARN":
            case "WARNING":
            case "ERR":
            case "ERROR":
            case "FATAL":
            case "CRITICAL":
                return true;
            default:
                return false;
        }
    }

    private static (string Name, string? InlineValue) SplitOption(string argument)
    {
        var equalsIndex = argument.IndexOf('=', StringComparison.Ordinal);
        if (equalsIndex < 0)
            return (argument.ToLowerInvariant(), null);

        return (argument[..equalsIndex].ToLowerInvariant(), argument[(equalsIndex + 1)..]);
    }

    private static (string? Value, string? Error) TryReadValue(
        IReadOnlyList<string> args,
        ref int index,
        string name,
        string? inlineValue
    )
    {
        if (inlineValue is not null)
            return (inlineValue, null);

        if (index + 1 >= args.Count)
            return (null, $"Option '{name}' requires a value.");

        index++;
        return (args[index], null);
    }
}
