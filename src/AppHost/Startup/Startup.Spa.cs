namespace Reaparr.AppHost;

public static partial class Startup
{
    internal static void UseProductionSpa(this IApplicationBuilder app)
    {
        app.UseWhen(ShouldRewritePrefixHtml, branch => branch.UseMiddleware<ReaparrSpaPrefixResponseMiddleware>());

        var files = new StaticFileOptions
        {
            OnPrepareResponse = static response =>
            {
                // These entry points reference hashed assets that can disappear on the next deployment.
                if (
                    response.File.Name.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
                    || response.Context.Request.Path == "/_nuxt/builds/latest.json"
                )
                    response.Context.Response.Headers.CacheControl = "no-store";
            },
        };
        app.UseSpaStaticFiles(files);

        // Never rewrite a missing asset to index.html: the browser would try to load HTML as a module.
        app.UseWhen(
            context =>
                (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
                && !context.Request.Path.StartsWithSegments("/api")
                && !context.Request.Path.StartsWithSegments("/_nuxt")
                && !Path.HasExtension(context.Request.Path.Value),
            navigation =>
                navigation.UseSpa(spa =>
                {
                    spa.Options.SourcePath = "ClientApp";
                    spa.Options.DefaultPageStaticFileOptions = files;
                })
        );
    }

    private static bool ShouldRewritePrefixHtml(HttpContext context)
    {
        if (
            !context.Request.PathBase.HasValue
            || !HttpMethods.IsGet(context.Request.Method)
            || context.WebSockets.IsWebSocketRequest
        )
            return false;

        var path = context.Request.Path;
        if (
            path.StartsWithSegments("/api")
            || path.StartsWithSegments("/e")
            || path.StartsWithSegments("/progress")
            || path.StartsWithSegments("/download")
            || path.StartsWithSegments("/notifications")
            || path.StartsWithSegments("/logs")
        )
            return false;

        var value = path.Value ?? "/";
        return value == "/" || value.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || !Path.HasExtension(value);
    }
}
