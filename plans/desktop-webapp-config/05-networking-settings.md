# Task 05 — Network settings, validation, header auth

## Scope
- `NetworkSettingsModule`/DTO fallback URL uses actual configured port instead of hardcoded 5000.
- Shared IP/CIDR validation; fix IPv6 prefix validation in `HeaderAuthenticationSettings`.
- Validate `NetworkSettings`, `DownloadSegments`, server data and debug/display settings on API update and config load.
- Header auth invalid settings warn/disable safely; ensure `HeaderAuthenticationMiddleware` uses current settings reference semantics.
- Reverse proxy/forwarded header restart behavior documented.

## Acceptance
- Network URL reflects `--port`/env port.
- Invalid network/header auth settings rejected by API and sanitized on load.
- Unit tests updated/pass.
