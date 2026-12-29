using System.Reflection;

namespace Reaparr.AppHost;

/// <summary>
/// Resolves the served frontend directory from physical wwwroot files or embedded single-file assets.
/// </summary>
internal static class FrontendAssets
{
    private const string EMBEDDED_RESOURCE_PREFIX = "ReaparrFrontend/";
    private const string INDEX_FILE_NAME = "index.html";

    /// <summary>
    /// Prefers a physical wwwroot directory next to the executable. When the frontend was embedded into the
    /// assembly (single-file publish), extracts the embedded resources into a versioned cache directory once.
    /// </summary>
    internal static string ResolveWebRootPath(IAppBuildInfo appBuildInfo, Serilog.ILogger log)
    {
        var physicalRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        if (File.Exists(Path.Combine(physicalRoot, INDEX_FILE_NAME)))
            return physicalRoot;

        var assembly = typeof(FrontendAssets).Assembly;
        var resources = assembly
            .GetManifestResourceNames()
            .Where(name => name.StartsWith(EMBEDDED_RESOURCE_PREFIX, StringComparison.Ordinal))
            .ToList();
        if (resources.Count == 0)
            return physicalRoot;

        var moduleVersion = assembly.ManifestModule.ModuleVersionId.ToString("N")[..8];
        var cacheRoot = Path.Combine(
            Path.GetTempPath(),
            "Reaparr",
            "frontend",
            $"{SanitizePathSegment(appBuildInfo.InformationalVersion)}-{moduleVersion}"
        );
        var markerPath = Path.Combine(cacheRoot, ".complete");
        if (File.Exists(markerPath) && File.Exists(Path.Combine(cacheRoot, INDEX_FILE_NAME)))
            return cacheRoot;

        try
        {
            var stagingRoot = $"{cacheRoot}.{Guid.NewGuid():N}";
            Directory.CreateDirectory(stagingRoot);
            foreach (var resource in resources)
            {
                var relativePath = resource[EMBEDDED_RESOURCE_PREFIX.Length..].Replace('\\', '/');
                if (string.IsNullOrWhiteSpace(relativePath) || relativePath.Split('/').Any(part => part is ".." or "."))
                    continue;

                var destinationPath = Path.Combine(stagingRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
                var destinationDirectory = Path.GetDirectoryName(destinationPath);
                if (!string.IsNullOrEmpty(destinationDirectory))
                    Directory.CreateDirectory(destinationDirectory);

                using var stream = assembly.GetManifestResourceStream(resource);
                if (stream is null)
                    continue;

                using var output = File.Create(destinationPath);
                stream.CopyTo(output);
            }

            File.WriteAllText(Path.Combine(stagingRoot, ".complete"), appBuildInfo.InformationalVersion);
            Directory.CreateDirectory(Path.GetDirectoryName(cacheRoot)!);
            if (Directory.Exists(cacheRoot))
                Directory.Delete(cacheRoot, recursive: true);

            try
            {
                Directory.Move(stagingRoot, cacheRoot);
            }
            catch (IOException) when (File.Exists(markerPath))
            {
                // Another process completed the extraction concurrently.
                Directory.Delete(stagingRoot, recursive: true);
                return cacheRoot;
            }
            log.Here()
                .Information(
                    "Extracted {ResourceCount} embedded frontend files to {CacheRoot}",
                    resources.Count,
                    cacheRoot
                );
            return cacheRoot;
        }
        catch (Exception exception)
        {
            log.Here()
                .Error(
                    exception,
                    "Failed to extract embedded frontend assets; falling back to {PhysicalRoot}",
                    physicalRoot
                );
            return physicalRoot;
        }
    }

    private static string SanitizePathSegment(string value)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars();
        return new string(value.Select(character => invalidCharacters.Contains(character) ? '_' : character).ToArray());
    }
}
