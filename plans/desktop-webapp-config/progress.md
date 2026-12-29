# Desktop / WebApp configuration fixes — progress

Branch: `bugfix/assembly-loc-get-single-file-app`

## Tasks

- [x] [01-runtime-config-paths.md](01-runtime-config-paths.md) — runtime environment, paths, config persistence/validation, auth bypass guard
- [ ] [02-cli-overrides.md](02-cli-overrides.md) — CLI options for paths, env vars, ports, modes, help/version
- [ ] [03-desktop-window-frontend.md](03-desktop-window-frontend.md) — fix embedded window readiness, Nuxt runtime config, same-origin webapp
- [ ] [04-single-file-build.md](04-single-file-build.md) — single-file self-contained executables with embedded frontend, build workflow/docs
- [ ] [05-networking-settings.md](05-networking-settings.md) — network settings/port URLs, validation, header-auth validation

## Verification log

- Task 01: Environment `PathProviderUnitTests` 27/27 passed; Settings `ConfigManager*` 31/31 passed; Application `UpdateUserSettingsEndpointUnitTests` 39/39 passed. Build OK.
- Pending: frontend tests/typecheck, desktop publish smoke, standalone single-file web smoke.
