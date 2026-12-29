using System.IO.Abstractions;
using Reaparr.Environment;

namespace Reaparr.Settings;

public class ConfigManager : IConfigManager
{
    #region Fields

    private readonly ILogger _log;
    private readonly IPathProvider _pathProvider;

    private readonly IUserSettings _userSettings;
    private readonly IFile _file;
    private readonly IPath _path;
    private readonly IDirectory _directory;

    private bool? _persistedTrustProxyHeaders;
    private List<string>? _persistedAllowedProxyIps;
    private string? _persistedBasePath;
    private bool? _persistedHeaderAuthEnabled;
    private List<string>? _persistedHeaderAuthTrustedProxies;
    private bool? _persistedHeaderAuthRequireHttps;
    private bool? _persistedHeaderAuthMapToFirstUser;

    #endregion

    #region Constructor

    public ConfigManager(
        ILogger log,
        IPathProvider pathProvider,
        IUserSettings userSettings,
        IFile file,
        IPath path,
        IDirectory directory
    )
    {
        _log = log.ForContext<ConfigManager>();
        _pathProvider = pathProvider;
        _userSettings = userSettings;
        _file = file;
        _path = path;
        _directory = directory;
    }

    #endregion

    #region Public Methods

    public Result Setup()
    {
        _log.Here()
            .Information(
                "Checking if {ConfigFileName} exists at {ConfigDirectory}",
                _pathProvider.ConfigFileName,
                _pathProvider.ConfigDirectory
            );

        var configDirectoryExistsResult = Result.Try(() => _directory.Exists(_pathProvider.ConfigDirectory));
        if (configDirectoryExistsResult.IsFailed)
        {
            configDirectoryExistsResult.WithError(
                "Failed to check if config directory exists, ensure it is mounted correctly and has the correct permissions"
            );
            return configDirectoryExistsResult.LogFatal();
        }

        if (configDirectoryExistsResult.Value)
        {
            _log.Here()
                .Information("Config directory exists, will use {ConfigDirectory}", _pathProvider.ConfigDirectory);
            var migrateResult = MigrateLegacyFileNames();
            if (migrateResult.IsFailed)
                return migrateResult.LogFatal();
        }
        else
        {
            _log.Here()
                .Information(
                    "Config directory does not exist, will create now at {ConfigDirectory}",
                    _pathProvider.ConfigDirectory
                );
            var createResult = Result.Try(() => _directory.CreateDirectory(_pathProvider.ConfigDirectory));
            if (createResult.IsFailed)
            {
                _log.Here()
                    .Fatal("Failed to create config directory at {ConfigDirectory}", _pathProvider.ConfigDirectory);
                return createResult.LogFatal();
            }

            _log.Here().Debug("Directory: {ConfigDirectory} created!", _pathProvider.ConfigDirectory);
        }

        _userSettings.SettingsUpdated.Subscribe(_ => SaveConfig());

        if (!ConfigFileExists())
        {
            _log.Here()
                .Information(
                    "{ConfigFileName} doesn't exist, will create new one now in {ConfigDirectory}",
                    _pathProvider.ConfigFileName,
                    _pathProvider.ConfigDirectory
                );
            var saveResult = SaveConfig();
            if (saveResult.IsFailed)
                return saveResult;

            ApplyEnvironmentOverrides();
            return saveResult;
        }

        var loadResult = LoadConfig();
        if (loadResult.IsFailed)
            return loadResult;

        ApplyEnvironmentOverrides();
        return Result.Ok();
    }

    public virtual Result LoadConfig()
    {
        _log.Here().Debug("Loading user config settings now");
        var readResult = ReadFromConfigFile();
        if (readResult.IsFailed)
        {
            _log.Here()
                .Information(
                    "Resetting {ConfigFileName} because it could not be loaded correctly",
                    _pathProvider.ConfigFileName
                );
            return ResetConfig();
        }

        try
        {
            var cleanedJson = readResult.Value.Replace("\r\n", "");
            var loadedSettings = UserSettingsSerializer.Deserialize(cleanedJson);

            SanitizeLoadedSettings(loadedSettings);
            using var suppression = (_userSettings as UserSettings)?.SuppressNotifications();
            _userSettings.UpdateSettings(loadedSettings);

            return Result.Ok().WithSuccess("UserSettings were loaded successfully!").LogInformation();
        }
        catch (Exception e)
        {
            BackupCorruptConfig(readResult.Value);
            _log.Here().Error(e, "Failed to parse {ConfigFileName}; resetting settings", _pathProvider.ConfigFileName);
            return ResetConfig();
        }
    }

    public virtual Result ResetConfig()
    {
        _userSettings.Reset();
        var saveResult = SaveConfig();
        if (saveResult.IsFailed)
            saveResult.WithError(new Error("Failed to save a new config after resetting")).LogIfFailed();

        return saveResult;
    }

    public virtual Result SaveConfig()
    {
        _log.Here().Verbose("Saving user config settings now");

        var settingsToPersist = CreateSettingsForPersistence();
        var jsonSettings = UserSettingsSerializer.Serialize(settingsToPersist);

        var writeResult = WriteToConfigFile(jsonSettings);

        if (writeResult.IsFailed)
            return writeResult;

        return Result.Ok().WithSuccess("UserSettings were saved successfully!");
    }

    public virtual bool ConfigFileExists() => _file.Exists(_pathProvider.ConfigFileLocation);

    #endregion

    #region Private Methods

    private Result WriteToConfigFile(string jsonSettingsString)
    {
        var configPath = _pathProvider.ConfigFileLocation;
        var tempPath = _path.Combine(
            _pathProvider.ConfigDirectory,
            string.Concat(_path.GetFileName(configPath), ".tmp")
        );
        var writeResult = Result.Try(() => _file.WriteAllText(tempPath, jsonSettingsString));
        if (writeResult.IsFailed)
            return writeResult.WithError("Failed to write config settings").LogError();

        var moveResult = Result.Try(() => _file.Move(tempPath, configPath, overwrite: true));
        if (moveResult.IsFailed)
        {
            Result.Try(() =>
            {
                if (_file.Exists(tempPath))
                    _file.Delete(tempPath);
            });
            return moveResult.WithError("Failed to replace config settings").LogError();
        }

        return Result.Ok();
    }

    private void BackupCorruptConfig(string contents)
    {
        if (string.IsNullOrWhiteSpace(contents))
            return;

        try
        {
            var backupPath = _path.Combine(
                _pathProvider.ConfigDirectory,
                string.Concat(
                    _pathProvider.ConfigFileName,
                    ".corrupt-",
                    DateTimeOffset.UtcNow.ToString(
                        "yyyyMMddTHHmmssfff",
                        System.Globalization.CultureInfo.InvariantCulture
                    ),
                    ".json"
                )
            );
            _file.WriteAllText(backupPath, contents);
            _log.Here()
                .Warning(
                    "Backed up unreadable {ConfigFileName} to {BackupPath}",
                    _pathProvider.ConfigFileName,
                    backupPath
                );
        }
        catch (Exception e)
        {
            _log.Here().Error(e, "Failed to back up unreadable {ConfigFileName}", _pathProvider.ConfigFileName);
        }
    }

    private void SanitizeLoadedSettings(UserSettings settings)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(settings.DateTimeSettings.TimeZone, out _))
        {
            _log.Here()
                .Warning(
                    "Invalid time zone {TimeZone} in {ConfigFileName}; falling back to UTC",
                    settings.DateTimeSettings.TimeZone,
                    _pathProvider.ConfigFileName
                );
            settings.DateTimeSettings.TimeZone = "UTC";
        }

        if (settings.DownloadManagerSettings.DownloadSegments <= 0)
        {
            _log.Here()
                .Warning(
                    "Invalid DownloadSegments value {DownloadSegments} in {ConfigFileName}; falling back to {DefaultSegments}",
                    settings.DownloadManagerSettings.DownloadSegments,
                    _pathProvider.ConfigFileName,
                    DownloadManagerSettingsModule.Create().DownloadSegments
                );
            settings.DownloadManagerSettings.DownloadSegments = DownloadManagerSettingsModule.Create().DownloadSegments;
        }

        if (!DownloadSchedule.IsValidDays(settings.DownloadManagerSettings.DownloadSchedule.Days))
        {
            _log.Here()
                .Warning(
                    "Invalid global download schedule in {ConfigFileName}; disabling schedule and clearing days",
                    _pathProvider.ConfigFileName
                );
            settings.DownloadManagerSettings.DownloadSchedule = new DownloadSchedule { Enabled = false, Days = [] };
        }

        for (var index = 0; index < settings.ServerSettings.Data.Count; index++)
        {
            var server = settings.ServerSettings.Data[index];
            if (server.DownloadSchedule is not null && !ServerDownloadSchedule.IsValid(server.DownloadSchedule))
            {
                _log.Here()
                    .Warning(
                        "Invalid download schedule for server {MachineIdentifier} in {ConfigFileName}; clearing schedule",
                        server.MachineIdentifier,
                        _pathProvider.ConfigFileName
                    );
                settings.ServerSettings.Data[index] = server with { DownloadSchedule = null };
            }
        }

        var network = settings.NetworkSettings;
        if (!NetworkSettingsValidation.IsValidReverseProxyUrl(network.ReverseProxyUrl))
        {
            _log.Here()
                .Warning("Invalid ReverseProxyUrl in {ConfigFileName}; clearing value", _pathProvider.ConfigFileName);
            network.ReverseProxyUrl = string.Empty;
        }

        if (!NetworkSettingsValidation.IsValidBasePath(network.BasePath))
        {
            _log.Here().Warning("Invalid BasePath in {ConfigFileName}; clearing value", _pathProvider.ConfigFileName);
            network.BasePath = string.Empty;
        }

        if (!NetworkSettingsValidation.IsValidHeaderName(network.ForwardedHostHeader))
        {
            _log.Here()
                .Warning(
                    "Invalid ForwardedHostHeader in {ConfigFileName}; clearing value",
                    _pathProvider.ConfigFileName
                );
            network.ForwardedHostHeader = string.Empty;
        }

        if (!NetworkSettingsValidation.IsValidHeaderName(network.ForwardedPathHeader))
        {
            _log.Here()
                .Warning(
                    "Invalid ForwardedPathHeader in {ConfigFileName}; clearing value",
                    _pathProvider.ConfigFileName
                );
            network.ForwardedPathHeader = string.Empty;
        }

        var validProxyIps = network
            .AllowedProxyIps.Where(NetworkSettingsValidation.IsValidIpOrCidr)
            .Select(value => value.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (validProxyIps.Count != network.AllowedProxyIps.Count)
        {
            _log.Here()
                .Warning(
                    "Removed {RemovedCount} invalid AllowedProxyIps entries from {ConfigFileName}",
                    network.AllowedProxyIps.Count - validProxyIps.Count,
                    _pathProvider.ConfigFileName
                );
            network.AllowedProxyIps = validProxyIps;
        }

        var headerAuthentication = settings.AuthenticationSettings.HeaderAuthentication;
        if (!headerAuthentication.IsValid())
        {
            _log.Here()
                .Warning(
                    "Invalid header authentication settings in {ConfigFileName}; disabling header authentication",
                    _pathProvider.ConfigFileName
                );
            headerAuthentication.Enabled = false;
        }
    }

    private void ApplyEnvironmentOverrides()
    {
        var network = _userSettings.NetworkSettings;
        var headerAuthentication = _userSettings.AuthenticationSettings.HeaderAuthentication;
        var applied = false;

        using var suppression = (_userSettings as UserSettings)?.SuppressNotifications();
        try
        {
            if (TryGetEnvironmentBool(EnvKeys.TrustProxyHeaders, out var trustProxyHeaders))
            {
                _persistedTrustProxyHeaders ??= network.TrustProxyHeaders;
                network.TrustProxyHeaders = trustProxyHeaders;
                applied = true;
                _log.Here().Information("Applied environment override TrustProxyHeaders={Value}", trustProxyHeaders);
            }

            var allowedProxyIps = GetEnvironmentList(EnvKeys.AllowedProxyIps);
            if (allowedProxyIps is not null)
            {
                _persistedAllowedProxyIps ??= [.. network.AllowedProxyIps];
                network.AllowedProxyIps = FilterValidProxyEntries(allowedProxyIps, EnvKeys.AllowedProxyIps);
                applied = true;
                _log.Here()
                    .Information(
                        "Applied environment override AllowedProxyIps={Entries}",
                        string.Join(",", network.AllowedProxyIps)
                    );
            }

            var basePath = AppRuntimeInfo.GetEnvironmentVariable(EnvKeys.BasePath);
            if (basePath is not null)
            {
                if (NetworkSettingsValidation.IsValidBasePath(basePath))
                {
                    _persistedBasePath ??= network.BasePath;
                    network.BasePath = basePath;
                    applied = true;
                    _log.Here().Information("Applied environment override BasePath={BasePath}", basePath);
                }
                else
                {
                    _log.Here().Warning("Ignoring invalid {EnvVar} value for BasePath", EnvKeys.BasePath);
                }
            }

            if (TryGetEnvironmentBool(EnvKeys.HeaderAuthEnabled, out var headerAuthEnabled))
            {
                _persistedHeaderAuthEnabled ??= headerAuthentication.Enabled;
                headerAuthentication.Enabled = headerAuthEnabled;
                applied = true;
                _log.Here()
                    .Information(
                        "Applied environment override HeaderAuthentication.Enabled={Value}",
                        headerAuthEnabled
                    );
            }

            var headerAuthTrustedProxies = GetEnvironmentList(EnvKeys.HeaderAuthTrustedProxies);
            if (headerAuthTrustedProxies is not null)
            {
                _persistedHeaderAuthTrustedProxies ??= [.. headerAuthentication.TrustedProxies];
                headerAuthentication.TrustedProxies = FilterValidProxyEntries(
                    headerAuthTrustedProxies,
                    EnvKeys.HeaderAuthTrustedProxies
                );
                applied = true;
                _log.Here()
                    .Information(
                        "Applied environment override HeaderAuthentication.TrustedProxies={Entries}",
                        string.Join(",", headerAuthentication.TrustedProxies)
                    );
            }

            if (TryGetEnvironmentBool(EnvKeys.HeaderAuthRequireHttps, out var requireHttps))
            {
                _persistedHeaderAuthRequireHttps ??= headerAuthentication.RequireHttps;
                headerAuthentication.RequireHttps = requireHttps;
                applied = true;
                _log.Here()
                    .Information(
                        "Applied environment override HeaderAuthentication.RequireHttps={Value}",
                        requireHttps
                    );
            }

            if (TryGetEnvironmentBool(EnvKeys.HeaderAuthMapToFirstUser, out var mapToFirstUser))
            {
                _persistedHeaderAuthMapToFirstUser ??= headerAuthentication.MapToFirstUser;
                headerAuthentication.MapToFirstUser = mapToFirstUser;
                applied = true;
                _log.Here()
                    .Information(
                        "Applied environment override HeaderAuthentication.MapToFirstUser={Value}",
                        mapToFirstUser
                    );
            }

            if (headerAuthentication.Enabled)
            {
                if (!headerAuthentication.IsValid())
                {
                    _log.Here()
                        .Warning(
                            "Header authentication settings from environment are invalid; disabling header authentication"
                        );
                    headerAuthentication.Enabled = false;
                }
                else if (headerAuthentication.TrustedProxies.Count == 0)
                {
                    _log.Here()
                        .Warning(
                            "Header authentication is enabled but no trusted proxies are configured; header requests will be rejected"
                        );
                }
            }
        }
        finally
        {
            // Suppression scope disposed after the finally block; notifications were dropped before throttling.
        }

        if (applied)
            _log.Here().Debug("Applied environment overrides to runtime settings without persisting them");
    }

    private IUserSettings CreateSettingsForPersistence()
    {
        if (_userSettings is not UserSettings userSettings || !HasPersistedEnvironmentOverrides())
            return _userSettings;

        var snapshot = UserSettingsSerializer.Deserialize(UserSettingsSerializer.Serialize(userSettings));
        if (_persistedTrustProxyHeaders.HasValue)
            snapshot.NetworkSettings.TrustProxyHeaders = _persistedTrustProxyHeaders.Value;
        if (_persistedAllowedProxyIps is not null)
            snapshot.NetworkSettings.AllowedProxyIps = [.. _persistedAllowedProxyIps];
        if (_persistedBasePath is not null)
            snapshot.NetworkSettings.BasePath = _persistedBasePath;
        if (_persistedHeaderAuthEnabled.HasValue)
            snapshot.AuthenticationSettings.HeaderAuthentication.Enabled = _persistedHeaderAuthEnabled.Value;
        if (_persistedHeaderAuthTrustedProxies is not null)
            snapshot.AuthenticationSettings.HeaderAuthentication.TrustedProxies =
            [
                .. _persistedHeaderAuthTrustedProxies,
            ];
        if (_persistedHeaderAuthRequireHttps.HasValue)
            snapshot.AuthenticationSettings.HeaderAuthentication.RequireHttps = _persistedHeaderAuthRequireHttps.Value;
        if (_persistedHeaderAuthMapToFirstUser.HasValue)
            snapshot.AuthenticationSettings.HeaderAuthentication.MapToFirstUser =
                _persistedHeaderAuthMapToFirstUser.Value;

        return snapshot;
    }

    private bool HasPersistedEnvironmentOverrides() =>
        _persistedTrustProxyHeaders.HasValue
        || _persistedAllowedProxyIps is not null
        || _persistedBasePath is not null
        || _persistedHeaderAuthEnabled.HasValue
        || _persistedHeaderAuthTrustedProxies is not null
        || _persistedHeaderAuthRequireHttps.HasValue
        || _persistedHeaderAuthMapToFirstUser.HasValue;

    private List<string> FilterValidProxyEntries(IEnumerable<string> entries, string envKey)
    {
        var result = new List<string>();
        foreach (var entry in entries)
        {
            var trimmed = entry.Trim();
            if (trimmed.Length == 0)
                continue;

            if (!NetworkSettingsValidation.IsValidIpOrCidr(trimmed))
            {
                _log.Here().Warning("Ignoring invalid proxy entry {Entry} from {EnvVar}", trimmed, envKey);
                continue;
            }

            if (!result.Contains(trimmed, StringComparer.Ordinal))
                result.Add(trimmed);
        }

        return result;
    }

    private static bool TryGetEnvironmentBool(string key, out bool value)
    {
        var raw = AppRuntimeInfo.GetEnvironmentVariable(key);
        if (raw is null)
        {
            value = false;
            return false;
        }

        if (bool.TryParse(raw, out value))
            return true;

        if (raw == "1")
        {
            value = true;
            return true;
        }

        if (raw == "0")
        {
            value = false;
            return true;
        }

        value = false;
        return false;
    }

    private static List<string>? GetEnvironmentList(string key)
    {
        var raw = AppRuntimeInfo.GetEnvironmentVariable(key);
        if (raw is null)
            return null;

        return raw.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }

    private Result<string> ReadFromConfigFile()
    {
        var readResult = Result.Try(() => _file.ReadAllText(_pathProvider.ConfigFileLocation));
        if (readResult.IsFailed)
        {
            _log.Here()
                .Error(
                    "Failed to read {ConfigFileName} from {ConfigDirectory}",
                    _pathProvider.ConfigFileName,
                    _pathProvider.ConfigDirectory
                );
            readResult.LogError();
        }

        return readResult;
    }

    private Result MigrateLegacyFileNames() =>
        Result.Try(
            () =>
            {
                var configDirectory = _pathProvider.ConfigDirectory;

                if (!_directory.Exists(configDirectory))
                    return Result.Fail("Config directory does not exist").LogFatal();

                var oldConfigPath = _path.Combine(configDirectory, "PlexRipperSettings.json");
                var newConfigPath = _pathProvider.ConfigFileLocation;

                if (_file.Exists(oldConfigPath) && !_file.Exists(newConfigPath))
                {
                    _log.Here().Information("Renaming legacy config file {Old} -> {New}", oldConfigPath, newConfigPath);
                    _file.Move(oldConfigPath, newConfigPath);
                }

                var oldDbPath = _path.Combine(configDirectory, "PlexRipperDB.db");
                var newDbPath = _pathProvider.DatabasePath;

                if (_file.Exists(oldDbPath))
                {
                    // A separate active database must never inherit the legacy database's journal.
                    if (_file.Exists(newDbPath))
                        return Result.Ok();

                    _log.Here().Information("Renaming legacy database file {Old} -> {New}", oldDbPath, newDbPath);
                    _file.Move(oldDbPath, newDbPath);
                }

                var oldWalPath = oldDbPath + "-wal";
                var newWalPath = _pathProvider.DatabasePath + "-wal";
                if (_file.Exists(oldWalPath) && !_file.Exists(newWalPath))
                {
                    _log.Here().Information("Renaming legacy database WAL file {Old} -> {New}", oldWalPath, newWalPath);
                    _file.Move(oldWalPath, newWalPath);
                }

                var oldShmPath = oldDbPath + "-shm";
                var newShmPath = _pathProvider.DatabasePath + "-shm";
                if (_file.Exists(oldShmPath) && !_file.Exists(newShmPath))
                {
                    _log.Here().Information("Renaming legacy database SHM file {Old} -> {New}", oldShmPath, newShmPath);
                    _file.Move(oldShmPath, newShmPath);
                }

                return Result.Ok();
            },
            e =>
            {
                _log.Here().Error(e, "Failed legacy file rename: {Message}", e.Message);
                return new ExceptionalError(e);
            }
        );

    #endregion
}
