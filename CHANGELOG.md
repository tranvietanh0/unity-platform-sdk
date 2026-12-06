# Changelog

## 0.1.0

- Static `Platform` facade: init, loading, gameplay, interstitial, rewarded, happy time, string key-value storage, pause/mute events.
- Ad lifecycle handled by the SDK (audio pause, `Time.timeScale = 0`, automatic GameplayStop/Start), toggle in settings.
- One generic `PlatformSdk.jslib` plus portal-agnostic `psdk-core.js` and adapters: none, poki, crazygames, playgama, yandex, gamedistribution, gamepix, gamemonetize.
- Editor pipeline: `PlatformSdkSettings`, "Build & Package All", "Package Only", "Apply H5 Release Preset", batchmode `PlatformBuild.BuildAndPackageCli`, size report with budget gate.
- Minimal WebGL template (no images, inline progress bar).
- Editor simulation of ads and storage (PlayerPrefs).
- Ad outcome tri-state (`Platform.LastAdOutcome`), ref-counted pause/mute with replay, late attach of a slow portal SDK (ads and lifecycle only; storage is decided once per session, `Platform.Info.StorageBackend`), ad hold limits plus a C# ceiling.
