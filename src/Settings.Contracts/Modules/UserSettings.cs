using System.Reactive.Linq;
using System.Reactive.Subjects;

namespace Reaparr.Settings.Contracts;

/// <inheritdoc cref="IUserSettings"/>
public class UserSettings : IUserSettings
{
    public AuthenticationModule AuthenticationSettings
    {
        get => _authenticationSettings;
        init => _authenticationSettings = value;
    }

    public GeneralSettingsModule GeneralSettings
    {
        get => _generalSettings;
        init => _generalSettings = value;
    }

    public ConfirmationSettingsModule ConfirmationSettings
    {
        get => _confirmationSettings;
        init => _confirmationSettings = value;
    }

    public DateTimeSettingsModule DateTimeSettings
    {
        get => _dateTimeSettings;
        init => _dateTimeSettings = value;
    }

    public DisplaySettingsModule DisplaySettings
    {
        get => _displaySettings;
        init => _displaySettings = value;
    }

    public DownloadManagerSettingsModule DownloadManagerSettings
    {
        get => _downloadManagerSettings;
        init => _downloadManagerSettings = value;
    }

    public LanguageSettingsModule LanguageSettings
    {
        get => _languageSettings;
        init => _languageSettings = value;
    }

    public DebugSettingsModule DebugSettings
    {
        get => _debugSettings;
        init => _debugSettings = value;
    }

    public PlexServerSettingsModule ServerSettings
    {
        get => _serverSettings;
        init => _serverSettings = value;
    }

    public NetworkSettingsModule NetworkSettings
    {
        get => _networkSettings;
        init => _networkSettings = value;
    }

    public IntegrationsSettings IntegrationsSettings
    {
        get => _integrationsSettings;
        init => _integrationsSettings = value;
    }

    private readonly Subject<UserSettings> _settingsUpdated = new();
    private int _suppressNotifications;

    private GeneralSettingsModule _generalSettings = GeneralSettingsModule.Create();
    private ConfirmationSettingsModule _confirmationSettings = ConfirmationSettingsModule.Create();
    private DateTimeSettingsModule _dateTimeSettings = DateTimeSettingsModule.Create();
    private DisplaySettingsModule _displaySettings = DisplaySettingsModule.Create();
    private DownloadManagerSettingsModule _downloadManagerSettings = DownloadManagerSettingsModule.Create();
    private LanguageSettingsModule _languageSettings = LanguageSettingsModule.Create();
    private DebugSettingsModule _debugSettings = DebugSettingsModule.Create();
    private PlexServerSettingsModule _serverSettings = PlexServerSettingsModule.Create();
    private NetworkSettingsModule _networkSettings = NetworkSettingsModule.Create();
    private AuthenticationModule _authenticationSettings = AuthenticationModule.Create();
    private IntegrationsSettings _integrationsSettings = IntegrationsSettings.Create();

    /// <summary>
    /// The <see cref="UserSettings"/> class is a wrapper class for the individual Settings.
    /// </summary>
    public UserSettings()
    {
        // Alert of any changes
        Observable
            .Merge(
                ConfirmationSettings.HasChanged.Skip(1).Select(_ => 1),
                DateTimeSettings.HasChanged.Skip(1).Select(_ => 1),
                DisplaySettings.HasChanged.Skip(1).Select(_ => 1),
                DownloadManagerSettings.HasChanged.Skip(1).Select(_ => 1),
                GeneralSettings.HasChanged.Skip(1).Select(_ => 1),
                DebugSettings.HasChanged.Skip(1).Select(_ => 1),
                LanguageSettings.HasChanged.Skip(1).Select(_ => 1),
                ServerSettings.HasChanged.Skip(1).Select(_ => 1),
                NetworkSettings.HasChanged.Skip(1).Select(_ => 1),
                AuthenticationSettings.HasChanged.Skip(1).Select(_ => 1),
                IntegrationsSettings.HasChanged.Skip(1).Select(_ => 1)
            )
            .Where(_ => Volatile.Read(ref _suppressNotifications) == 0)
            .Throttle(TimeSpan.FromMilliseconds(500))
            .Subscribe(_ => _settingsUpdated.OnNext(this));
    }

    /// <summary>
    /// Suppresses SettingsUpdated notifications while the returned scope is active.
    /// Used for loading persisted settings and applying runtime-only environment overrides.
    /// </summary>
    public IDisposable SuppressNotifications()
    {
        Interlocked.Increment(ref _suppressNotifications);
        return new NotificationSuppression(this);
    }

    private sealed class NotificationSuppression : IDisposable
    {
        private UserSettings? _owner;

        public NotificationSuppression(UserSettings owner)
        {
            _owner = owner;
        }

        public void Dispose()
        {
            var owner = Interlocked.Exchange(ref _owner, null);
            if (owner is not null)
                Interlocked.Decrement(ref owner._suppressNotifications);
        }
    }

    [JsonIgnore]
    public IObservable<UserSettings> SettingsUpdated => _settingsUpdated.AsObservable();

    public void Reset()
    {
        // Keep the module instances observed by SettingsUpdated and injected into other services.
        _generalSettings.Update(GeneralSettingsModule.Create());
        _confirmationSettings.Update(ConfirmationSettingsModule.Create());
        _dateTimeSettings.Update(DateTimeSettingsModule.Create());
        _displaySettings.Update(DisplaySettingsModule.Create());
        _downloadManagerSettings.Update(DownloadManagerSettingsModule.Create());
        _languageSettings.Update(LanguageSettingsModule.Create());
        _debugSettings.Update(DebugSettingsModule.Create());
        _serverSettings.Update(PlexServerSettingsModule.Create());
        _networkSettings.Update(NetworkSettingsModule.Create());
        _authenticationSettings.Update(AuthenticationModule.Create());
        _integrationsSettings.Update(IntegrationsSettings.Create());
    }

    public UserSettings UpdateSettings(ISettingsModel sourceSettings)
    {
        _confirmationSettings.Update(sourceSettings.ConfirmationSettings);
        _dateTimeSettings.Update(sourceSettings.DateTimeSettings);
        _displaySettings.Update(sourceSettings.DisplaySettings);
        _downloadManagerSettings.Update(sourceSettings.DownloadManagerSettings);
        _generalSettings.Update(sourceSettings.GeneralSettings);
        _debugSettings.Update(sourceSettings.DebugSettings);
        _languageSettings.Update(sourceSettings.LanguageSettings);
        _serverSettings.Update(sourceSettings.ServerSettings);
        _networkSettings.Update(sourceSettings.NetworkSettings);
        _authenticationSettings.Update(sourceSettings.AuthenticationSettings);
        _integrationsSettings.Update(sourceSettings.IntegrationsSettings);

        return this;
    }
}
