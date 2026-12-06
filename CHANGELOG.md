# Changelog

## 0.2.2

- Fix: the WebGL template installer rewrote `.psdk-installed-hash` on every build when the installed copy was unchanged, so a read-only or locked hash file failed a no-op build. It now writes the hash only when it is missing or differs.

## 0.2.1

- Fix: the installed `Assets/WebGLTemplates/PlatformSdk/index.html` was reported as "has local edits" (and never updated) when it differed from the packaged template only by line endings, which git `autocrlf` on Windows causes on either side. The installer now compares and hashes LF-normalized text, writes the copy as LF, accepts a stored hash written by 0.2.0 in any line-ending form, and records the hash when the copy already equals the packaged template. A real edit is still kept, with the warning.
- `.gitattributes`: `Web~/** text eol=lf`, so the shipped web payload is LF on every checkout.

## 0.2.0

- **Build Window** (`Tools/Platform SDK/Build Window`, UI Toolkit): max WebGL optimize with a live "Optimized / N settings differ" badge, a diff list (setting, current -> target, why) shown before anything changes, and Revert (previous values kept in `Library/PlatformSdk/optimize-snapshot.json`); portal checklist (enable, compression override, `gameId` fields, inline warnings); Build & Package with a cancellable progress bar; result table from `size-report.json` (portal, compression, initial MB, zip MB, budget gate) with open folder / open zip / copy path.
- **One settings table in two tiers** (`Editor/Optimize/OptimizeTable.cs`, one row per setting). **Safe** rows cannot change visuals or behavior: they are the one-click default and the H5 release preset (`-applyH5Preset`, now through the same engine: snapshot plus a log of every old -> new value). **Aggressive** rows each carry a warning and run only when ticked; ticks are saved in the committed `ProjectSettings/PlatformSdkOptimize.json`. Aggressive: wasm arithmetic exceptions, decompression fallback, initial memory (lowered only if above 32 MB), color space Gamma, graphics API pin, quality (the WebGL level only), allow unsafe code, optimize mesh data. The template's `H5ReleaseSettings.ApplyExtras` knowledge lives here; the always-included-shader trim was dropped (a runtime `Shader.Find` would return null).
- CLI `-applyOptimize`: Safe + the rows ticked in `ProjectSettings/PlatformSdkOptimize.json`, with snapshot and old -> new logging. `-applyH5Preset` stays Safe-only.
- Revert is exact per row: each row snapshots only its own fields (no whole-asset JSON, no instance ids), skips and reports a row you changed since Apply, asks for confirmation, and an unreadable snapshot turns Revert off instead of throwing. Snapshot and tick files are written atomically.
- `<out>/build-manifest.json` (schema 1) is written by every run that is not `-listPortals` (CLI or window), however early it stops, after deleting the previous manifest and size report: game, version, sdk/unity version, commit, timestamp, exit code, per portal zip path, sizes, compression, gate result. Documented in the README.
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
