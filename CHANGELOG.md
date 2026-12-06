# Changelog

## 0.2.0

- **Build Window** (`Tools/Platform SDK/Build Window`, UI Toolkit): max WebGL optimize with a live "Optimized / N settings differ" badge, a diff list (setting, current -> target, why) shown before anything changes, and Revert (previous values kept in `Library/PlatformSdk/optimize-snapshot.json`); portal checklist (enable, compression override, `gameId` fields, inline warnings); Build & Package with a cancellable progress bar; result table from `size-report.json` (portal, compression, initial MB, zip MB, budget gate) with open folder / open zip / copy path.
- **One settings table** (`Editor/Optimize/OptimizeTable.cs`, data-driven, one row per setting) is now the SSOT for the lightest build. Its `Core` group is the H5 release preset (`-applyH5Preset`, unchanged behavior); `Extras` (IL2CPP code generation and compiler configuration, wasm arithmetic exceptions, debug symbols, linker target, threads, wasm2023, decompression fallback, initial memory, splash, color space, graphics API, mesh data, collision meshes, incremental GC, unsafe code, always-included shaders, quality ladder) moved here from the template's `H5ReleaseSettings.ApplyExtras`; the template can delete its copy.
- `<out>/build-manifest.json` (schema 1) is written by every package run, CLI or window: game, version, sdk/unity version, commit, timestamp, exit code, per portal zip path, sizes, compression, gate result. Documented in the README.
- `size-report.json` entries gain `compression`. New exit code `8` (Cancelled), only from the window.
- Fix vs. the template's script: quality `softParticles` / `realtimeReflectionProbes` are bool properties; the old code set them through `intValue`, which logged an error and changed nothing.

## 0.1.1

- Packaging rejects a missing, blank, `REPLACE_WITH*` or non-id `gameId` before any build (exit code 7, message names the portal and `PlatformSdkSettings.portals['<id>'].gameId`).
- First interstitial grace: the minimum interstitial interval also covers the first ad, counted from page start (`firstInterstitialDelayMs`, default 30000, optional per-portal override in `portals.json`). Rewarded ads are never throttled.
- CLI: `-portals all` = every portal enabled in `PlatformSdkSettings` (`portals.json` is the catalog); `-listPortals` writes `<out>/portals.json` and logs `PSDK_PORTALS <json>` (`{id, enabled, compression, configured}`); every package run writes `<out>/size-report.json` and logs `PSDK_SIZE_REPORT <json>`. The size budget comes only from `maxInitialMB` (and the portal's own cap).

## 0.1.0

- Static `Platform` facade: init, loading, gameplay, interstitial, rewarded, happy time, string key-value storage, pause/mute events.
- Ad lifecycle handled by the SDK (audio pause, `Time.timeScale = 0`, automatic GameplayStop/Start), toggle in settings.
- One generic `PlatformSdk.jslib` plus portal-agnostic `psdk-core.js` and adapters: none, poki, crazygames, playgama, yandex, gamedistribution, gamepix, gamemonetize.
- Editor pipeline: `PlatformSdkSettings`, "Build & Package All", "Package Only", "Apply H5 Release Preset", batchmode `PlatformBuild.BuildAndPackageCli`, size report with budget gate.
- Minimal WebGL template (no images, inline progress bar).
- Editor simulation of ads and storage (PlayerPrefs).
- Ad outcome tri-state (`Platform.LastAdOutcome`), ref-counted pause/mute with replay, late attach of a slow portal SDK (ads and lifecycle only; storage is decided once per session, `Platform.Info.StorageBackend`), ad hold limits plus a C# ceiling.
