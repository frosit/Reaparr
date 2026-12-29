# Task 01 — Runtime configuration, paths, and config persistence

## Scope
- Non-docker/executable defaults: default build runtime mode is desktop, not docker.
- `AppRuntimeInfo`: case-insensitive/fallback environment, log level aliases/defaults, port parsing from URLs, auth bypass development-only.
- `PathProvider`: robust desktop data directory (no empty XDG DownloadDir relative path), absolute/normalized path overrides, consistent `REAPARR_DATA_PATH` behavior for downloads, safe fallback for unknown modes.
- `ConfigManager`: atomic writes, backup corrupt config before reset, sanitize/validate loaded settings (timezone, schedules, network entries, header auth).
- Settings update validation gaps.

## Files
- `Directory.Build.props`
- `src/Environment/AppRuntimeInfo.cs`, `PathProvider.cs`, interfaces, `EnvKeys.cs`
- `src/Settings/ConfigManager.cs`, `src/Settings.Contracts/Modules/*`
- `src/Application/UserSettings/Update/UpdateUserSettingsEndpoint.cs`
- `src/AppHost/Startup/Startup.Application.cs` (auth bypass guard)
- Tests under `tests/UnitTests/Environment.UnitTests`, `Settings.UnitTests`, `Application.UnitTests/UserSettings`.

## Acceptance
- Plain `dotnet run` on Windows resolves config to `%LOCALAPPDATA%\Reaparr` and data to rooted `<Downloads>\Reaparr` (or explicit env/CLI path).
- No crash for unknown runtime mode; safe desktop fallback.
- Corrupt config is backed up as `.corrupt-*.json` before reset.
- Invalid loaded settings are repaired with warnings; API rejects invalid values.
- Focused unit tests pass.
