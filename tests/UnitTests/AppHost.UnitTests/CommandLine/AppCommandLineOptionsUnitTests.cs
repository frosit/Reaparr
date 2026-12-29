using Reaparr.Environment;

namespace Reaparr.AppHost.UnitTests;

public class AppCommandLineOptionsUnitTests
{
    [Test]
    [Arguments("--help")]
    [Arguments("-h")]
    public void ShouldShowHelpWithoutStartingServer(string argument)
    {
        var result = AppCommandLineOptions.Parse([argument]);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShowHelp.ShouldBeTrue();
        result.Value.ShowVersion.ShouldBeFalse();
    }

    [Test]
    [Arguments("--version")]
    [Arguments("-v")]
    public void ShouldShowVersionWithoutStartingServer(string argument)
    {
        var result = AppCommandLineOptions.Parse([argument]);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShowVersion.ShouldBeTrue();
        result.Value.ShowHelp.ShouldBeFalse();
    }

    [Test]
    public void ShouldMapPathAndCommonOptionsToEnvironmentKeys()
    {
        var result = AppCommandLineOptions.Parse(
            [
                "--config-dir",
                @"C:\data\config",
                "--data-path",
                @"D:\media",
                "--downloads-path",
                @"D:\downloads",
                "--movies-path",
                @"D:\movies",
                "--tvshows-path",
                @"D:\tv",
                "--music-path",
                @"D:\music",
                "--photos-path",
                @"D:\photos",
                "--other-path",
                @"D:\other",
                "--games-path",
                @"D:\games",
                "--environment=Production",
                "--log-level",
                "info",
                "--unmasked",
                "--no-telemetry",
                "--seq-url",
                "http://localhost:5341",
                "--seq-api-key",
                "seq-key",
                "--auth-header",
                "X-Custom-User",
                "--github-token",
                "ghp_token",
                "--browser",
                "--env",
                "CUSTOM_FLAG=value=with=equals",
            ]
        );

        result.IsSuccess.ShouldBeTrue();
        var options = result.Value;
        options.EnvironmentOverrides[EnvKeys.ReaparrConfigPath].ShouldBe(@"C:\data\config");
        options.EnvironmentOverrides[EnvKeys.ReaparrDataPath].ShouldBe(@"D:\media");
        options.EnvironmentOverrides[EnvKeys.ReaparrDownloadsPath].ShouldBe(@"D:\downloads");
        options.EnvironmentOverrides[EnvKeys.ReaparrMoviesPath].ShouldBe(@"D:\movies");
        options.EnvironmentOverrides[EnvKeys.ReaparrTvShowsPath].ShouldBe(@"D:\tv");
        options.EnvironmentOverrides[EnvKeys.ReaparrMusicPath].ShouldBe(@"D:\music");
        options.EnvironmentOverrides[EnvKeys.ReaparrPhotosPath].ShouldBe(@"D:\photos");
        options.EnvironmentOverrides[EnvKeys.ReaparrOtherPath].ShouldBe(@"D:\other");
        options.EnvironmentOverrides[EnvKeys.ReaparrGamesPath].ShouldBe(@"D:\games");
        options.EnvironmentOverrides[EnvKeys.DotNetEnvironment].ShouldBe("Production");
        options.EnvironmentOverrides[EnvKeys.LogLevel].ShouldBe("info");
        options.EnvironmentOverrides[EnvKeys.Unmasked].ShouldBe("true");
        options.EnvironmentOverrides[EnvKeys.DisableTelemetry].ShouldBe("true");
        options.EnvironmentOverrides[EnvKeys.SeqUrl].ShouldBe("http://localhost:5341");
        options.EnvironmentOverrides[EnvKeys.SeqApiKey].ShouldBe("seq-key");
        options.EnvironmentOverrides[EnvKeys.AuthHeaderTokenName].ShouldBe("X-Custom-User");
        options.EnvironmentOverrides[EnvKeys.GitHubToken].ShouldBe("ghp_token");
        options.EnvironmentOverrides[EnvKeys.DesktopEmbeddedDisabled].ShouldBe("true");
        options.EnvironmentOverrides["CUSTOM_FLAG"].ShouldBe("value=with=equals");
    }

    [Test]
    public void ShouldMapWebModeAndPortHostFlags()
    {
        var result = AppCommandLineOptions.Parse(["--web", "--host", "0.0.0.0", "--port", "8080"]);

        result.IsSuccess.ShouldBeTrue();
        var options = result.Value;
        options.EnvironmentOverrides[EnvKeys.DesktopWebMode].ShouldBe("true");
        options.Host.ShouldBe("0.0.0.0");
        options.Port.ShouldBe(8080);
    }

    [Test]
    [Arguments("--unknown-option")]
    [Arguments("--port")]
    [Arguments("--port", "0")]
    [Arguments("--port", "70000")]
    [Arguments("--port", "abc")]
    [Arguments("--log-level", "nonsense")]
    [Arguments("--env", "MISSING_VALUE")]
    [Arguments("--env", "1INVALID=value")]
    [Arguments("--config-path", "")]
    public void ShouldRejectInvalidArguments(params string[] arguments)
    {
        var result = AppCommandLineOptions.Parse(arguments);

        result.IsFailed.ShouldBeTrue();
    }

    [Test]
    [NotInParallel]
    public void ShouldApplyPortAndHostToProcessEnvironment()
    {
        var names = new[] { EnvKeys.DotNetUrls, EnvKeys.DotNetHttpPorts };
        var previous = names.ToDictionary(name => name, System.Environment.GetEnvironmentVariable);
        try
        {
            var result = AppCommandLineOptions.Parse(["--host", "0.0.0.0", "--port", "8080"]);
            result.IsSuccess.ShouldBeTrue();

            result.Value.ApplyToEnvironment();

            System.Environment.GetEnvironmentVariable(EnvKeys.DotNetUrls).ShouldBe("http://0.0.0.0:8080");
            System.Environment.GetEnvironmentVariable(EnvKeys.DotNetHttpPorts).ShouldBe("8080");
        }
        finally
        {
            foreach (var (name, value) in previous)
                System.Environment.SetEnvironmentVariable(name, value);
        }
    }
}
