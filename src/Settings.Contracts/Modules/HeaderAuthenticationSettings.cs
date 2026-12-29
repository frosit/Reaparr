namespace Reaparr.Settings.Contracts;

/// <summary>
/// Configuration for header-based authentication
/// </summary>
public record HeaderAuthenticationSettings
    : BaseSettingsModule<HeaderAuthenticationSettings>,
        IBaseSettingsModule<HeaderAuthenticationSettings>,
        IHeaderAuthenticationSettings
{
    /// <summary>
    /// Whether header-based authentication is enabled
    /// </summary>
    public required bool Enabled
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>
    /// How to map the header value to a Reaparr user (by username, email, or custom mapping)
    /// </summary>
    public required HeaderMappingType MappingType
    {
        get;
        set => SetProperty(ref field, value);
    } = HeaderMappingType.Username;

    /// <summary>
    /// List of trusted proxy IP addresses or CIDR ranges
    /// </summary>
    public required List<string> TrustedProxies
    {
        get;
        set => SetProperty(ref field, value);
    } = [];

    /// <summary>
    /// Whether to log header-based authentication attempts
    /// </summary>
    public required bool EnableLogging
    {
        get;
        set => SetProperty(ref field, value);
    } = true;

    /// <summary>
    /// Maximum length for header values to prevent abuse
    /// </summary>
    public required int MaxHeaderLength
    {
        get;
        set => SetProperty(ref field, value);
    } = 256;

    /// <summary>
    /// Whether to require HTTPS for header-based authentication
    /// </summary>
    public required bool RequireHttps
    {
        get;
        set => SetProperty(ref field, value);
    } = true;

    /// <summary>
    /// When true, any trusted-proxy header signs in the first existing Reaparr user instead of matching the header value.
    /// </summary>
    public bool MapToFirstUser
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>
    /// Creates a new instance with default values
    /// </summary>
    public static HeaderAuthenticationSettings Create() =>
        new()
        {
            Enabled = false,
            MappingType = HeaderMappingType.Username,
            TrustedProxies = [],
            EnableLogging = true,
            MaxHeaderLength = 256,
            RequireHttps = true,
            MapToFirstUser = false,
        };

    /// <summary>
    /// Validates the configuration settings
    /// </summary>
    public bool IsValid()
    {
        if (!Enabled)
            return true;

        if (MaxHeaderLength <= 0 || !Enum.IsDefined(MappingType))
            return false;

        foreach (var proxy in TrustedProxies)
        {
            if (string.IsNullOrWhiteSpace(proxy) || !NetworkSettingsValidation.IsValidIpOrCidr(proxy))
                return false;
        }

        return true;
    }
}
