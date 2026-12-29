using System.Net;
using System.Net.Sockets;

namespace Reaparr.Settings.Contracts;

/// <summary>
/// Shared validation rules for network and header-authentication settings.
/// </summary>
public static class NetworkSettingsValidation
{
    private const string HEADER_NAME_ALLOWED_SYMBOLS = "!#$%&'*+-.^_`|~";

    /// <summary>
    /// Validates an IP address or CIDR range, supporting IPv4 (0-32) and IPv6 (0-128) prefix lengths.
    /// </summary>
    public static bool IsValidIpOrCidr(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return false;

        var value = input.Trim();
        var slashIndex = value.IndexOf('/', StringComparison.Ordinal);
        if (slashIndex < 0)
            return IPAddress.TryParse(value, out _);

        if (value.IndexOf('/', slashIndex + 1) >= 0)
            return false;

        var addressPart = value[..slashIndex];
        var prefixPart = value[(slashIndex + 1)..];
        if (!IPAddress.TryParse(addressPart, out var networkAddress) || !int.TryParse(prefixPart, out var prefix))
            return false;

        var maxPrefix = networkAddress.AddressFamily == AddressFamily.InterNetworkV6 ? 128 : 32;
        return prefix >= 0 && prefix <= maxPrefix;
    }

    /// <summary>
    /// An empty value is allowed; otherwise it must be an absolute HTTP(S) URL.
    /// </summary>
    public static bool IsValidReverseProxyUrl(string? value) =>
        string.IsNullOrWhiteSpace(value)
        || (
            Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && !string.IsNullOrWhiteSpace(uri.Host)
        );

    /// <summary>
    /// An empty value is allowed; otherwise it must be a single rooted path prefix.
    /// </summary>
    public static bool IsValidBasePath(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return true;

        var trimmed = value.Trim();
        return trimmed.StartsWith('/')
            && !trimmed.StartsWith("//", StringComparison.Ordinal)
            && !trimmed.Any(char.IsWhiteSpace)
            && !trimmed.Contains('?')
            && !trimmed.Contains('#');
    }

    /// <summary>
    /// An empty value is allowed; otherwise it must be a valid HTTP header token name.
    /// </summary>
    public static bool IsValidHeaderName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return true;

        var trimmed = value.Trim();
        return trimmed.All(character =>
            char.IsAsciiLetterOrDigit(character) || HEADER_NAME_ALLOWED_SYMBOLS.Contains(character)
        );
    }
}
