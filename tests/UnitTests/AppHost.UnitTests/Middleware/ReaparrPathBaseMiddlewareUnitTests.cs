using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Reaparr.Settings.Contracts;

namespace Reaparr.AppHost.UnitTests;

public class ReaparrPathBaseMiddlewareUnitTests
{
    private static DefaultHttpContext CreateContext(
        NetworkSettingsModule settings,
        IPAddress? remoteIp,
        string requestPath
    )
    {
        var services = new ServiceCollection();
        services.AddSingleton<INetworkSettings>(settings);
        var context = new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider(),
            Connection = { RemoteIpAddress = remoteIp },
        };
        context.Items[INetworkSettingsExtensions.OriginalRemoteIpItemKey] = remoteIp;
        context.Request.Path = requestPath;
        return context;
    }

    private static async Task InvokeAsync(DefaultHttpContext context)
    {
        var nextCalled = false;
        var middleware = new ReaparrPathBaseMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        await middleware.InvokeAsync(context);
        nextCalled.ShouldBeTrue();
    }

    [Test]
    public async Task ShouldStripTrustedForwardedPrefixAndSetPathBase()
    {
        // Arrange
        const string prefix = "/api/hassio_ingress/token";
        var settings = NetworkSettingsModule.Create();
        settings.TrustProxyHeaders = true;
        settings.AllowedProxyIps = ["127.0.0.1"];
        var context = CreateContext(settings, IPAddress.Loopback, $"{prefix}/api/Settings");
        context.Request.Headers["X-Forwarded-Prefix"] = prefix;

        // Act
        await InvokeAsync(context);

        // Assert
        context.Request.PathBase.Value.ShouldBe(prefix);
        context.Request.Path.Value.ShouldBe("/api/Settings");
    }

    [Test]
    public async Task ShouldPreserveStrippedPathWhenTrustedProxyRemovesPrefix()
    {
        // Arrange
        const string prefix = "/api/hassio_ingress/token";
        var settings = NetworkSettingsModule.Create();
        settings.TrustProxyHeaders = true;
        settings.AllowedProxyIps = ["127.0.0.1"];
        var context = CreateContext(settings, IPAddress.Loopback, "/api/Settings");
        context.Request.Headers["X-Forwarded-Prefix"] = prefix;

        // Act
        await InvokeAsync(context);

        // Assert
        context.Request.PathBase.Value.ShouldBe(prefix);
        context.Request.Path.Value.ShouldBe("/api/Settings");
    }

    [Test]
    public async Task ShouldIgnoreForwardedPrefixFromUntrustedProxy()
    {
        // Arrange
        var settings = NetworkSettingsModule.Create();
        settings.TrustProxyHeaders = true;
        settings.AllowedProxyIps = ["172.30.32.2"];
        var context = CreateContext(settings, IPAddress.Parse("10.0.0.1"), "/prefix/api/Settings");
        context.Request.Headers["X-Forwarded-Prefix"] = "/prefix";

        // Act
        await InvokeAsync(context);

        // Assert
        context.Request.PathBase.HasValue.ShouldBeFalse();
        context.Request.Path.Value.ShouldBe("/prefix/api/Settings");
    }

    [Test]
    public async Task ShouldUseIngressPathFallbackOnlyWhenForwardedPrefixIsAbsent()
    {
        // Arrange
        var settings = NetworkSettingsModule.Create();
        settings.TrustProxyHeaders = true;
        settings.AllowedProxyIps = ["172.30.32.2"];
        var context = CreateContext(settings, IPAddress.Parse("172.30.32.2"), "/legacy/api/Settings");
        context.Request.Headers["X-Ingress-Path"] = "/legacy";

        // Act
        await InvokeAsync(context);

        // Assert
        context.Request.PathBase.Value.ShouldBe("/legacy");
        context.Request.Path.Value.ShouldBe("/api/Settings");
    }

    [Test]
    public async Task ShouldPreferForwardedPrefixWhenBothPrefixHeadersArePresent()
    {
        // Arrange
        var settings = NetworkSettingsModule.Create();
        settings.TrustProxyHeaders = true;
        settings.AllowedProxyIps = ["172.30.32.2"];
        var context = CreateContext(settings, IPAddress.Parse("172.30.32.2"), "/modern/api/Settings");
        context.Request.Headers["X-Forwarded-Prefix"] = "/modern";
        context.Request.Headers["X-Ingress-Path"] = "/legacy";

        // Act
        await InvokeAsync(context);

        // Assert
        context.Request.PathBase.Value.ShouldBe("/modern");
        context.Request.Path.Value.ShouldBe("/api/Settings");
    }

    [Test]
    [Arguments("/reaparr/api/Settings", "/reaparr", "/api/Settings")]
    [Arguments("/api/Settings", "/reaparr", "/api/Settings")]
    public async Task ShouldApplyManualBasePathWithoutForwardedHeaders(
        string requestPath,
        string expectedPathBase,
        string expectedPath
    )
    {
        // Arrange
        var settings = NetworkSettingsModule.Create();
        settings.BasePath = "/reaparr";
        var context = CreateContext(settings, IPAddress.Loopback, requestPath);

        // Act
        await InvokeAsync(context);

        // Assert
        context.Request.PathBase.Value.ShouldBe(expectedPathBase);
        context.Request.Path.Value.ShouldBe(expectedPath);
    }

    [Test]
    [Arguments("//evil")]
    [Arguments("/../evil")]
    [Arguments("/prefix?x=1")]
    [Arguments("/prefix\\evil")]
    [Arguments("/bad prefix")]
    public async Task ShouldRejectInvalidForwardedPrefixes(string prefix)
    {
        // Arrange
        var settings = NetworkSettingsModule.Create();
        settings.TrustProxyHeaders = true;
        settings.AllowedProxyIps = ["127.0.0.1"];
        var context = CreateContext(settings, IPAddress.Loopback, "/api/Settings");
        context.Request.Headers["X-Forwarded-Prefix"] = prefix;

        // Act
        await InvokeAsync(context);

        // Assert
        context.Request.PathBase.HasValue.ShouldBeFalse();
        context.Request.Path.Value.ShouldBe("/api/Settings");
    }

    [Test]
    public void ShouldRewriteRootRelativeHtmlAndNuxtRuntimeConfigForPrefix()
    {
        // Arrange
        const string prefix = "/api/hassio_ingress/token";
        const string html =
            "<html><head><base href=\"/\"><link href=\"/_nuxt/entry.css\"><script src=\"/_nuxt/entry.js\"></script></head>"
            + "<body><script>window.__NUXT__.config={public:{posthog:{host:\"/e\"}},app:{baseURL:\"/\",buildId:\"1\",buildAssetsDir:\"/_nuxt/\"}}</script></body></html>";

        // Act
        var rewritten = ReaparrSpaPrefixHtml.Rewrite(html, prefix);

        // Assert
        rewritten.ShouldContain($"<base href=\"{prefix}/\">");
        rewritten.ShouldContain($"href=\"{prefix}/_nuxt/entry.css\"");
        rewritten.ShouldContain($"src=\"{prefix}/_nuxt/entry.js\"");
        rewritten.ShouldContain($"window.__REAPARR_BASE_PATH__=\"{prefix}\"");
        rewritten.ShouldContain($"app:{{baseURL:\"{prefix}/\"");
        rewritten.ShouldContain("buildAssetsDir:\"/_nuxt/\"");
        rewritten.ShouldContain("host:\"/e\"");
    }

    [Test]
    public void ShouldReturnOriginalHtmlWhenPathBaseIsRoot()
    {
        // Arrange
        const string html = "<html><head><link href=\"/_nuxt/entry.css\"></head></html>";

        // Act
        var rewritten = ReaparrSpaPrefixHtml.Rewrite(html, "/");

        // Assert
        rewritten.ShouldBe(html);
    }

    [Test]
    public void ShouldInsertBaseAndRuntimeScriptWhenBaseTagIsMissing()
    {
        // Arrange
        const string prefix = "/prefix";
        const string html = "<html><head><meta charset=\"utf-8\"></head><body></body></html>";

        // Act
        var rewritten = ReaparrSpaPrefixHtml.Rewrite(html, prefix);

        // Assert
        rewritten.ShouldContain($"<head><base href=\"{prefix}/\">");
        rewritten.ShouldContain($"window.__REAPARR_BASE_PATH__=\"{prefix}\"");
    }
}
