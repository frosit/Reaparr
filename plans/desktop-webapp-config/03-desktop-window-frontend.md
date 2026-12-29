# Task 03 — Embedded desktop window and frontend runtime config

## Root causes / fixes
- `nuxt.config.ts` only read `PLATFORM`/`API_PORT`/`VERSION`, ignoring `NUXT_PUBLIC_*` used by build workflows; fix both names.
- Frontend sent `DesktopReady` only when `platform === 'desktop'` and only after full dependency setup; send early on app mount whenever Photino bridge exists.
- Desktop window set `SetMinSize(1920, 1080)` + OS default size; make responsive (min 960x640) so small/DPI-scaled displays are not off-screen.
- Desktop/web frontend uses same-origin API base for `desktop` and `docker` platforms; dev uses localhost:apiPort.
- Desktop web mode and browser fallback behavior; `ResolveBrowserUri`/`DesktopMode` actual server address.

## Acceptance
- Backend serves built ClientApp in production/desktop/web executable.
- Embedded Photino window renders and reports ready (no 5s browser fallback); browser fallback remains via `--browser`.
- ClientApp tests/typecheck pass; desktop UI window smoke.
