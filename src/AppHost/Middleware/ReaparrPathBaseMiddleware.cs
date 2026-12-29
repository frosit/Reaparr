using System.Net;
using Reaparr.Settings.Contracts;

namespace Reaparr.AppHost;

/// <summary>
/// Normalizes and validates forwarded path-base prefixes supplied by trusted reverse proxies.
/// </summary>
internal static class ReaparrPathBaseUtility
{
    private const int MAX_PATH_BASE_LENGTH = 512;
    private const string ALLOWED_PATH_CHARACTERS = "-._~:@!$()*+,;=%/";

    public static string? NormalizePathBase(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var value = raw.Trim();
        if (!value.StartsWith('/'))
            value = "/" + value;

        if (value == "/")
            return null;

        if (
            value.Length > MAX_PATH_BASE_LENGTH
            || value.Contains("//", StringComparison.Ordinal)
            || value.Contains("..", StringComparison.Ordinal)
            || value.Contains('\\')
            || value.Contains('?')
            || value.Contains('#')
            || value.Any(char.IsWhiteSpace)
            || value.Any(character =>
                !char.IsAsciiLetterOrDigit(character) && !ALLOWED_PATH_CHARACTERS.Contains(character)
            )
        )
            return null;

        value = value.TrimEnd('/');
        return value.Length == 0 ? null : value;
    }
}

/// <summary>
/// Applies the trusted reverse-proxy path prefix (X-Forwarded-Prefix, X-Ingress-Path fallback, or manual BasePath)
/// to PathBase and strips it from the request path before routing.
/// </summary>
public class ReaparrPathBaseMiddleware
{
    private const string FORWARDED_PATH_HEADER_DEFAULT = "X-Forwarded-Prefix";
    private const string INGRESS_PATH_HEADER = "X-Ingress-Path";

    private readonly RequestDelegate _next;

    /// <summary>
    /// Initializes a new instance of <see cref="ReaparrPathBaseMiddleware"/>.
    /// </summary>
    public ReaparrPathBaseMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    /// <summary>
    /// Applies the resolved path base to the request and invokes the next middleware.
    /// </summary>
    public async Task InvokeAsync(HttpContext context)
    {
        var networkSettings = context.RequestServices.GetService<INetworkSettings>();
        if (networkSettings is null)
        {
            await _next(context);
            return;
        }

        var builtInPathBase = context.Request.PathBase.Value;
        var prefix = ReaparrPathBaseUtility.NormalizePathBase(builtInPathBase);
        if (prefix is null && !string.IsNullOrEmpty(builtInPathBase))
            context.Request.PathBase = PathString.Empty;

        if (prefix is null && networkSettings.TrustProxyHeaders)
        {
            var originalRemoteIp =
                context.Items.TryGetValue(INetworkSettingsExtensions.OriginalRemoteIpItemKey, out var storedIp)
                && storedIp is IPAddress storedAddress
                    ? storedAddress
                    : context.Connection.RemoteIpAddress;

            if (IsTrustedProxy(originalRemoteIp, networkSettings.AllowedProxyIps))
            {
                var configuredHeaderName = string.IsNullOrWhiteSpace(networkSettings.ForwardedPathHeader)
                    ? FORWARDED_PATH_HEADER_DEFAULT
                    : networkSettings.ForwardedPathHeader;
                var primaryHeader = context.Request.Headers[configuredHeaderName].FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(primaryHeader))
                {
                    prefix = ReaparrPathBaseUtility.NormalizePathBase(primaryHeader);
                }
                else
                {
                    var ingressPath = context.Request.Headers[INGRESS_PATH_HEADER].FirstOrDefault();
                    prefix = ReaparrPathBaseUtility.NormalizePathBase(ingressPath);
                }
            }
        }

        prefix ??= ReaparrPathBaseUtility.NormalizePathBase(networkSettings.BasePath);
        if (prefix is null)
        {
            await _next(context);
            return;
        }

        var path = context.Request.Path;
        if (path.StartsWithSegments(prefix, out var remaining))
        {
            context.Request.PathBase = new PathString(prefix);
            context.Request.Path = remaining.HasValue ? remaining : PathString.Empty;
        }
        else
        {
            // Proxies may either keep the prefix in the path or strip it before forwarding.
            context.Request.PathBase = new PathString(prefix);
        }

        await _next(context);
    }

    private static bool IsTrustedProxy(IPAddress? remoteIp, IReadOnlyList<string> allowedProxyIps)
    {
        if (remoteIp is null)
            return false;

        if (remoteIp.IsIPv4MappedToIPv6)
            remoteIp = remoteIp.MapToIPv4();

        if (allowedProxyIps.Count == 0)
            return IPAddress.IsLoopback(remoteIp);

        foreach (var entry in allowedProxyIps)
        {
            var trimmed = entry.Trim();
            if (trimmed.Length == 0)
                continue;

            var slashIndex = trimmed.IndexOf('/');
            if (slashIndex < 0)
            {
                if (IPAddress.TryParse(trimmed, out var singleIp))
                {
                    if (singleIp.IsIPv4MappedToIPv6)
                        singleIp = singleIp.MapToIPv4();
                    if (singleIp.Equals(remoteIp))
                        return true;
                }

                continue;
            }

            var addressPart = trimmed[..slashIndex];
            var prefixPart = trimmed[(slashIndex + 1)..];
            if (!IPAddress.TryParse(addressPart, out var networkIp) || !int.TryParse(prefixPart, out var prefixLength))
                continue;

            if (networkIp.IsIPv4MappedToIPv6)
                networkIp = networkIp.MapToIPv4();

            if (networkIp.AddressFamily != remoteIp.AddressFamily)
                continue;

            var networkBytes = networkIp.GetAddressBytes();
            var remoteBytes = remoteIp.GetAddressBytes();
            var fullBytes = prefixLength / 8;
            var remainingBits = prefixLength % 8;
            if (fullBytes > networkBytes.Length)
                continue;

            var matches = true;
            for (var index = 0; index < fullBytes; index++)
            {
                if (networkBytes[index] != remoteBytes[index])
                {
                    matches = false;
                    break;
                }
            }

            if (matches && remainingBits > 0 && fullBytes < networkBytes.Length)
            {
                var mask = (byte)(0xFF << (8 - remainingBits));
                matches = (networkBytes[fullBytes] & mask) == (remoteBytes[fullBytes] & mask);
            }

            if (matches)
                return true;
        }

        return false;
    }
}
