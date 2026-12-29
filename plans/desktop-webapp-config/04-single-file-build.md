# Task 04 — Single-file executables and build process

## Scope
- Embed generated ClientApp output (`wwwroot`) as assembly resources at publish using `ReaparrFrontendSource` / default `src/AppHost/ClientApp/.output/public`; extract to cache at startup only when no physical `wwwroot/index.html` exists (Docker/desktop dev keep physical priority).
- Publish profiles: self-contained single-file executable with native libraries extracted (`IncludeNativeLibrariesForSelfExtract=true`) so Photino/WebView2/SQLite work from one exe.
- Build workflow: pass frontend source path to publish, keep copied `wwwroot` for Velopack/CI compatibility; update workflow tests.
- Dockerfile: feed frontend stage into backend build so embedded assets also exist there.
- Documentation: `Docs/Install-Build.md`, `Docs/Configuration.md`, `tools/Build/README.md` if allowed? (README edit requires permission; only `tools/Build/README.md` is tool README, skill says edit only with explicit permission — document build instructions in `Docs/Install-Build.md` and task files instead; mention `tools/Build` behavior changes in progress).
- Verify `tools/Build desktop publish/run` for win-x64 and run produced single exe standalone (`--version`, `--web` or `--browser` smoke).

## Acceptance
- `desktop publish --rid win-x64 ...` emits self-contained single-file `Reaparr.AppHost.exe` that serves embedded ClientApp without adjacent files.
- `--web` mode serves ClientApp + API on configurable port; embedded Photino works on Windows.
- Build tool unit tests updated/pass; documented commands for all RIDs/platforms.
