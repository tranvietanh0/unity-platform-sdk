# Changelog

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
