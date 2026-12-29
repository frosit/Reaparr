using System.IO.Abstractions;
using Autofac;
using Reaparr.Environment;
using Reaparr.Settings.Contracts;

namespace Reaparr.Settings.UnitTests;

public class ConfigManagerSetupUnitTests : BaseUnitTest<ConfigManager>
{
    [Test]
    public void ShouldLoadConfigDuringSetup_WhenConfigFileAlreadyExists()
    {
        // Arrange
        SetupFileSystem();
        var settings = new UserSettings();
        var persisted = new UserSettings();
        persisted.DateTimeSettings.TimeZone = "Asia/Kathmandu";
        persisted.DownloadManagerSettings.DownloadSchedule = new DownloadSchedule
        {
            Enabled = true,
            Days = new() { ["Monday"] = new() { ["09:30"] = 123 } },
        };
        var persistedServerSchedule = new ServerDownloadSchedule
        {
            Enabled = true,
            Days = new()
            {
                ["Tuesday"] = new() { ["00:00"] = DownloadSchedule.Pause, ["06:00"] = 400 },
            },
        };
        persisted.ServerSettings.Data.Add(
            PlexServerSettingItemModule.Create("Retained", "retained") with
            {
                DownloadSchedule = persistedServerSchedule,
            }
        );
        SetupDependencies(builder => builder.RegisterInstance(settings).As<IUserSettings>());
        var paths = Mock.Container.Resolve<IPathProvider>();
        var file = Mock.Container.Resolve<IFile>();
        Mock.Container.Resolve<IDirectory>().CreateDirectory(paths.ConfigDirectory);
        var json = UserSettingsSerializer.Serialize(persisted);
        file.WriteAllText(paths.ConfigFileLocation, json);

        // Act
        var result = Sut.Setup();

        // Assert
        result.IsSuccess.ShouldBeTrue();
        settings.DateTimeSettings.TimeZone.ShouldBe("Asia/Kathmandu");
        settings.DownloadManagerSettings.DownloadSchedule.Enabled.ShouldBeTrue();
        settings.DownloadManagerSettings.DownloadSchedule.Days.Keys.ShouldBe(["Monday"]);
        settings
            .DownloadManagerSettings.DownloadSchedule.Days["Monday"]
            .ShouldBe(new Dictionary<string, int?> { ["09:30"] = 123 }, ignoreOrder: true);
        settings.ServerSettings.GetDownloadSchedule("retained").ShouldBe(persistedServerSchedule);
        file.ReadAllText(paths.ConfigFileLocation).ShouldBe(json);
    }

    [Test]
    public void ShouldCreateConfigFile_WhenConfigFileDoesNotExists()
    {
        // Arrange
        SetupFileSystem();
        var settings = new UserSettings();
        settings.DateTimeSettings.TimeZone = "America/New_York";
        settings.DownloadManagerSettings.DownloadSchedule = new DownloadSchedule
        {
            Enabled = true,
            Days = new() { ["Sunday"] = new() { ["23:30"] = 321 } },
        };
        var serverSchedule = new ServerDownloadSchedule
        {
            Enabled = true,
            Days = new()
            {
                ["Wednesday"] = new() { ["00:00"] = DownloadSchedule.Pause, ["06:00"] = 450 },
            },
        };
        settings.ServerSettings.Data.Add(
            PlexServerSettingItemModule.Create("Retained", "retained") with
            {
                DownloadSchedule = serverSchedule,
            }
        );
        SetupDependencies(builder => builder.RegisterInstance(settings).As<IUserSettings>());
        var path = Mock.Container.Resolve<IPathProvider>().ConfigFileLocation;
        var file = Mock.Container.Resolve<IFile>();

        // Act
        var result = Sut.Setup();

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var saved = UserSettingsSerializer.Deserialize(file.ReadAllText(path));
        saved.DateTimeSettings.TimeZone.ShouldBe("America/New_York");
        saved.DownloadManagerSettings.DownloadSchedule.Enabled.ShouldBeTrue();
        saved.DownloadManagerSettings.DownloadSchedule.Days.Keys.ShouldBe(["Sunday"]);
        saved
            .DownloadManagerSettings.DownloadSchedule.Days["Sunday"]
            .ShouldBe(new Dictionary<string, int?> { ["23:30"] = 321 }, ignoreOrder: true);
        saved.ServerSettings.GetDownloadSchedule("retained").ShouldBe(serverSchedule);
    }

    [Test]
    [NotInParallel]
    public void ShouldApplyEnvironmentOverridesInMemoryWithoutPersistingThem()
    {
        // Arrange
        var keys = new[]
        {
            EnvKeys.TrustProxyHeaders,
            EnvKeys.AllowedProxyIps,
            EnvKeys.HeaderAuthEnabled,
            EnvKeys.HeaderAuthTrustedProxies,
            EnvKeys.HeaderAuthRequireHttps,
            EnvKeys.HeaderAuthMapToFirstUser,
        };
        var previous = keys.ToDictionary(key => key, System.Environment.GetEnvironmentVariable);
        SetupFileSystem();
        var settings = new UserSettings();
        SetupDependencies(builder => builder.RegisterInstance(settings).As<IUserSettings>());
        var paths = Mock.Container.Resolve<IPathProvider>();
        var file = Mock.Container.Resolve<IFile>();
        var directory = Mock.Container.Resolve<IDirectory>();
        directory.CreateDirectory(paths.ConfigDirectory);
        file.WriteAllText(paths.ConfigFileLocation, UserSettingsSerializer.Serialize(new UserSettings()));
        try
        {
            System.Environment.SetEnvironmentVariable(EnvKeys.TrustProxyHeaders, "true");
            System.Environment.SetEnvironmentVariable(EnvKeys.AllowedProxyIps, "127.0.0.1, ::1, invalid");
            System.Environment.SetEnvironmentVariable(EnvKeys.HeaderAuthEnabled, "true");
            System.Environment.SetEnvironmentVariable(EnvKeys.HeaderAuthTrustedProxies, "127.0.0.1;::1");
            System.Environment.SetEnvironmentVariable(EnvKeys.HeaderAuthRequireHttps, "false");
            System.Environment.SetEnvironmentVariable(EnvKeys.HeaderAuthMapToFirstUser, "true");

            // Act
            var result = Sut.Setup();
            Thread.Sleep(700);

            // Assert
            result.IsSuccess.ShouldBeTrue();
            settings.NetworkSettings.TrustProxyHeaders.ShouldBeTrue();
            settings.NetworkSettings.AllowedProxyIps.ShouldBe(["127.0.0.1", "::1"]);
            settings.AuthenticationSettings.HeaderAuthentication.Enabled.ShouldBeTrue();
            settings.AuthenticationSettings.HeaderAuthentication.TrustedProxies.ShouldBe(["127.0.0.1", "::1"]);
            settings.AuthenticationSettings.HeaderAuthentication.RequireHttps.ShouldBeFalse();
            settings.AuthenticationSettings.HeaderAuthentication.MapToFirstUser.ShouldBeTrue();

            var persisted = UserSettingsSerializer.Deserialize(file.ReadAllText(paths.ConfigFileLocation));
            persisted.NetworkSettings.TrustProxyHeaders.ShouldBeFalse();
            persisted.AuthenticationSettings.HeaderAuthentication.Enabled.ShouldBeFalse();
            persisted.AuthenticationSettings.HeaderAuthentication.MapToFirstUser.ShouldBeFalse();

            settings.GeneralSettings.FirstTimeSetup = false;
            Thread.Sleep(700);

            persisted = UserSettingsSerializer.Deserialize(file.ReadAllText(paths.ConfigFileLocation));
            persisted.GeneralSettings.FirstTimeSetup.ShouldBeFalse();
            persisted.NetworkSettings.TrustProxyHeaders.ShouldBeFalse();
            persisted.NetworkSettings.AllowedProxyIps.ShouldBeEmpty();
            persisted.AuthenticationSettings.HeaderAuthentication.Enabled.ShouldBeFalse();
            persisted.AuthenticationSettings.HeaderAuthentication.TrustedProxies.ShouldBeEmpty();
            persisted.AuthenticationSettings.HeaderAuthentication.RequireHttps.ShouldBeTrue();
            persisted.AuthenticationSettings.HeaderAuthentication.MapToFirstUser.ShouldBeFalse();
        }
        finally
        {
            foreach (var (key, value) in previous)
                System.Environment.SetEnvironmentVariable(key, value);
        }
    }
}
