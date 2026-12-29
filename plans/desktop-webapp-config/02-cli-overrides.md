# Task 02 — CLI options and runtime overrides

## Scope
Implement startup CLI parsing before logging/path resolution:
- `--help` / `-h`, `--version` / `-v`.
- `--environment <Development|Production>`, `--port <port>`, `--host <host>`, `--urls <url>`.
- `--web` (server/webapp only, no window/browser), `--browser` / `--no-window` (browser fallback).
- Paths: `--config-dir`/`--config-path`, `--data-path`, `--downloads-path`, `--movies-path`, `--tvshows-path`, `--music-path`, `--photos-path`, `--other-path`, `--games-path`.
- Common env options: `--log-level`, `--unmasked`, `--no-telemetry`, `--seq-url`, `--seq-api-key`, `--auth-header`, `--github-token`, repeatable `--env KEY=VALUE`.
- Apply overrides to process environment before `PathProvider`/logger/ASP.NET builder; strict errors for unknown options; allow Velopack hook args.
- Frontend desktop/web uses actual server origin so CLI port works.

## Acceptance
- `Reaparr.AppHost.exe --help` and `--version` exit 0 without starting server.
- `--port` changes binding and browser/desktop URL.
- Path flags override defaults and env.
- Tests for parser + precedence.
