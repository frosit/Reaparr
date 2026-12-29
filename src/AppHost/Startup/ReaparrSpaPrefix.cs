using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Reaparr.AppHost;

internal static class ReaparrSpaPrefixHtml
{
    private static readonly Regex RootRelativeAttributeRegex = new(
        @"(?<attr>\b(?:href|src|action|poster)\s*=\s*[""'])/(?!/)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        TimeSpan.FromSeconds(1)
    );
    private static readonly Regex BaseTagRegex = new(
        @"<base\b[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        TimeSpan.FromSeconds(1)
    );
    private static readonly Regex HeadTagRegex = new(
        @"<head(?<attrs>[^>]*)>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        TimeSpan.FromSeconds(1)
    );
    private static readonly Regex InlineCssRootUrlRegex = new(
        @"url\((?<quote>[""']?)/(?!/)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        TimeSpan.FromSeconds(1)
    );

    public static string Rewrite(string html, string? rawPathBase)
    {
        var prefix = ReaparrPathBaseUtility.NormalizePathBase(rawPathBase);
        if (prefix is null)
            return html;

        html = RootRelativeAttributeRegex.Replace(html, match => match.Groups["attr"].Value + prefix + "/");
        html = InlineCssRootUrlRegex.Replace(html, match => "url(" + match.Groups["quote"].Value + prefix + "/");

        // Nuxt joins app.baseURL with buildAssetsDir and public asset paths at runtime; only the base URL changes.
        html = html.Replace("app:{baseURL:\"/\"", $"app:{{baseURL:\"{prefix}/\"", StringComparison.Ordinal);

        var baseTag = $"<base href=\"{prefix}/\">";
        var runtimeScript = $"<script>window.__REAPARR_BASE_PATH__={JsonSerializer.Serialize(prefix)};</script>";
        if (BaseTagRegex.IsMatch(html))
            html = BaseTagRegex.Replace(html, baseTag + runtimeScript, 1);
        else
            html = HeadTagRegex.Replace(html, match => match.Value + baseTag + runtimeScript, 1);

        return html;
    }
}

internal sealed class ReaparrSpaPrefixResponseMiddleware
{
    private readonly RequestDelegate _next;

    public ReaparrSpaPrefixResponseMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var pathBase = context.Request.PathBase.Value;
        if (string.IsNullOrEmpty(pathBase))
        {
            await _next(context);
            return;
        }

        var originalBody = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await _next(context);
            buffer.Position = 0;
            if (
                context.Response.StatusCode == StatusCodes.Status200OK
                && context.Response.ContentType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true
                && buffer.Length > 0
            )
            {
                using var reader = new StreamReader(
                    buffer,
                    Encoding.UTF8,
                    detectEncodingFromByteOrderMarks: false,
                    leaveOpen: true
                );
                var html = await reader.ReadToEndAsync(context.RequestAborted);
                var rewritten = ReaparrSpaPrefixHtml.Rewrite(html, pathBase);
                var bytes = Encoding.UTF8.GetBytes(rewritten);
                context.Response.ContentLength = bytes.Length;
                await originalBody.WriteAsync(bytes, context.RequestAborted);
            }
            else
            {
                await buffer.CopyToAsync(originalBody, context.RequestAborted);
            }
        }
        finally
        {
            context.Response.Body = originalBody;
        }
    }
}
