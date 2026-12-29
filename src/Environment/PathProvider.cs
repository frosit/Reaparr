using Xdg.Directories;

namespace Reaparr.Environment;

public class PathProvider : IPathProvider
{
    private readonly IAppBuildInfo _appBuildInfo;
    private readonly IAppRuntimeInfo _appRuntimeInfo;

    public PathProvider()
    {
        _appBuildInfo = new AppBuildInfo();
        _appRuntimeInfo = new AppRuntimeInfo();
    }

    public PathProvider(IAppBuildInfo appBuildInfo, IAppRuntimeInfo appRuntimeInfo)
    {
        _appBuildInfo = appBuildInfo;
        _appRuntimeInfo = appRuntimeInfo;
    }

    #region Properties

    #region FileNames

    /// <inheritdoc/>
    public string ConfigFileName => "ReaparrSettings.json";

    /// <inheritdoc/>
    public string DatabaseName => "ReaparrDB.db";

    /// <inheritdoc/>
    public string DatabaseShmName => $"{DatabaseName}-shm";

    /// <inheritdoc/>
    public string DatabaseWalName => $"{DatabaseName}-wal";

    #endregion

    /// <inheritdoc/>
    public string DefaultDownloadsDestinationFolder
    {
        get
        {
            var downloadsPath = _appRuntimeInfo.DownloadsPath;
            if (downloadsPath is not null)
                return downloadsPath;

            var dataPath = _appRuntimeInfo.DataPath;
            if (dataPath is not null)
                return Path.Combine(dataPath, IPathProvider.DefaultDownloadsFolderName);

            if (_appBuildInfo.IsDockerMode)
                return Path.Combine("/", IPathProvider.DefaultDownloadsFolderName);

            return Path.Combine(DataDirectory, IPathProvider.DefaultDownloadsFolderName);
        }
    }

    /// <inheritdoc/>
    public string DefaultMovieDestinationFolder
    {
        get
        {
            var perTypePath = _appRuntimeInfo.MoviesPath;
            if (perTypePath is not null)
                return perTypePath;

            var dataPath = _appRuntimeInfo.DataPath;
            if (dataPath is not null)
                return Path.Combine(dataPath, IPathProvider.DefaultMovieFolderName);

            if (_appBuildInfo.IsDockerMode)
                return Path.Combine("/", IPathProvider.DefaultMovieFolderName);

            return Path.Combine(DataDirectory, IPathProvider.DefaultMovieFolderName);
        }
    }

    /// <inheritdoc/>
    public string DefaultTvShowsDestinationFolder
    {
        get
        {
            var perTypePath = _appRuntimeInfo.TvShowsPath;
            if (perTypePath is not null)
                return perTypePath;

            var dataPath = _appRuntimeInfo.DataPath;
            if (dataPath is not null)
                return Path.Combine(dataPath, IPathProvider.DefaultTvShowsFolderName);

            if (_appBuildInfo.IsDockerMode)
                return Path.Combine("/", IPathProvider.DefaultTvShowsFolderName);

            return Path.Combine(DataDirectory, IPathProvider.DefaultTvShowsFolderName);
        }
    }

    /// <inheritdoc/>
    public string DefaultMusicDestinationFolder
    {
        get
        {
            var perTypePath = _appRuntimeInfo.MusicPath;
            if (perTypePath is not null)
                return perTypePath;

            var dataPath = _appRuntimeInfo.DataPath;
            if (dataPath is not null)
                return Path.Combine(dataPath, IPathProvider.DefaultMusicFolderName);

            if (_appBuildInfo.IsDockerMode)
                return Path.Combine("/", IPathProvider.DefaultMusicFolderName);

            return Path.Combine(DataDirectory, IPathProvider.DefaultMusicFolderName);
        }
    }

    /// <inheritdoc/>
    public string DefaultPhotosDestinationFolder
    {
        get
        {
            var perTypePath = _appRuntimeInfo.PhotosPath;
            if (perTypePath is not null)
                return perTypePath;

            var dataPath = _appRuntimeInfo.DataPath;
            if (dataPath is not null)
                return Path.Combine(dataPath, IPathProvider.DefaultPhotosFolderName);

            if (_appBuildInfo.IsDockerMode)
                return Path.Combine("/", IPathProvider.DefaultPhotosFolderName);

            return Path.Combine(DataDirectory, IPathProvider.DefaultPhotosFolderName);
        }
    }

    /// <inheritdoc/>
    public string DefaultOtherDestinationFolder
    {
        get
        {
            var perTypePath = _appRuntimeInfo.OtherPath;
            if (perTypePath is not null)
                return perTypePath;

            var dataPath = _appRuntimeInfo.DataPath;
            if (dataPath is not null)
                return Path.Combine(dataPath, IPathProvider.DefaultOtherFolderName);

            if (_appBuildInfo.IsDockerMode)
                return Path.Combine("/", IPathProvider.DefaultOtherFolderName);

            return Path.Combine(DataDirectory, IPathProvider.DefaultOtherFolderName);
        }
    }

    /// <inheritdoc/>
    public string DefaultGamesDestinationFolder
    {
        get
        {
            var perTypePath = _appRuntimeInfo.GamesPath;
            if (perTypePath is not null)
                return perTypePath;

            var dataPath = _appRuntimeInfo.DataPath;
            if (dataPath is not null)
                return Path.Combine(dataPath, IPathProvider.DefaultGamesFolderName);

            if (_appBuildInfo.IsDockerMode)
                return Path.Combine("/", IPathProvider.DefaultGamesFolderName);

            return Path.Combine(DataDirectory, IPathProvider.DefaultGamesFolderName);
        }
    }

    /// <inheritdoc/>
    public string ConfigDirectory
    {
        get
        {
            var configPath = _appRuntimeInfo.ConfigPath;
            if (configPath != null)
                return configPath;

            if (_appBuildInfo.IsDockerMode)
                return Path.Combine("/", IPathProvider.DefaultConfigFolderName);

            return Path.Combine(GetDesktopConfigHome(), IPathProvider.DefaultReaparrFolderName);
        }
    }

    /// <inheritdoc/>
    public string ConfigFileLocation => Path.Combine(ConfigDirectory, ConfigFileName);

    /// <inheritdoc/>
    public string DatabaseBackupDirectory => Path.Combine(ConfigDirectory, "Database BackUp");

    /// <inheritdoc/>
    public string DatabasePath => Path.Combine(ConfigDirectory, DatabaseName);

    /// <inheritdoc/>
    // ReSharper disable once InconsistentNaming
    public string Database_SHM_Path => Path.Combine(ConfigDirectory, DatabaseShmName);

    /// <inheritdoc/>
    // ReSharper disable once InconsistentNaming
    public string Database_WAL_Path => Path.Combine(ConfigDirectory, DatabaseWalName);

    /// <inheritdoc/>
    public string LogsDirectory => Path.Combine(ConfigDirectory, IPathProvider.DefaultLogsFolderName);

    /// <inheritdoc/>
    public IReadOnlyList<string> DatabaseFiles => [DatabasePath, Database_SHM_Path, Database_WAL_Path];

    /// <inheritdoc/>
    public string DataDirectory
    {
        get
        {
            var dataPath = _appRuntimeInfo.DataPath;
            if (dataPath is not null)
                return dataPath;

            if (_appBuildInfo.IsDockerMode)
                return "/";

            return Path.Combine(GetDesktopDownloadDirectory(), IPathProvider.DefaultReaparrFolderName);
        }
    }

    private static string GetDesktopConfigHome()
    {
        var configHome = BaseDirectory.ConfigHome;
        if (!string.IsNullOrWhiteSpace(configHome) && Path.IsPathRooted(configHome))
            return configHome;

        var localApplicationData = System.Environment.GetFolderPath(
            System.Environment.SpecialFolder.LocalApplicationData
        );
        if (!string.IsNullOrWhiteSpace(localApplicationData))
            return localApplicationData;

        return System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData);
    }

    private static string GetDesktopDownloadDirectory()
    {
        var downloadDirectory = UserDirectory.DownloadDir;
        if (!string.IsNullOrWhiteSpace(downloadDirectory) && Path.IsPathRooted(downloadDirectory))
            return downloadDirectory;

        var userProfile = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(userProfile))
            return Path.Combine(userProfile, "Downloads");

        var localApplicationData = System.Environment.GetFolderPath(
            System.Environment.SpecialFolder.LocalApplicationData
        );
        if (!string.IsNullOrWhiteSpace(localApplicationData))
            return Path.Combine(localApplicationData, "Downloads");

        return Path.Combine(Path.GetTempPath(), "Downloads");
    }

    #endregion
}
