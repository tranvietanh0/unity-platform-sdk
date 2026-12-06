# VanhTran Platform SDK

One Unity WebGL game, many H5 portals. The C# game code never knows which portal it runs on:
build once, then package the same build for Poki, CrazyGames, Playgama, Yandex, GameDistribution,
GamePix and GameMonetize. Zero package dependencies (async uses Unity 6 `Awaitable`).

Package `com.vanhtran.platform-sdk`, Unity 6000.3+, namespace `VanhTran.PlatformSdk`.

## Install

`Packages/manifest.json`:

```json
"com.vanhtran.platform-sdk": "https://github.com/tranvietanh0/unity-platform-sdk.git#v0.2.0"
```

## Quick start (the whole API)

```csharp
using VanhTran.PlatformSdk;

await Platform.InitAsync();                       // 1. once, first. Never throws.
// ... load the game ...
Platform.LoadingFinished();                       // 2. game is playable
Platform.GameplayStart();                         // 3. player is playing (Stop when menu/level end)
if (await Platform.ShowInterstitialAsync("level_end")) { /* ad was shown */ }   // between levels
if (await Platform.ShowRewardedAsync("revive"))      GiveReward();              // true only if earned
if (Platform.Supports(PlatformFeature.Rewarded))     ShowRewardButton();
Platform.SetString("save", json); var s = Platform.GetString("save", "{}");     // sync storage
Platform.PauseChanged += paused => { /* tab hidden / ad */ };                   // optional
```

The SDK pauses audio and `Time.timeScale` during ads and wraps them in `GameplayStop`/`GameplayStart`
by itself. Read `Documentation~/AI-GUIDE.md` before writing game code.

## Public API

| Member | Meaning |
|---|---|
| `static PlatformInfo Platform.Info` | `Id`, `Features`, `Language`, `IsMobile`, `IsInitialized` |
| `Awaitable Platform.InitAsync()` | idempotent; awaits the portal SDK init the loader already started |
| `LoadingFinished()`, `GameplayStart()`, `GameplayStop()` | lifecycle signals (start/stop are idempotent pairs) |
| `Awaitable<bool> ShowInterstitialAsync(string placement = null)` | false if unavailable, blocked, throttled |
| `Awaitable<bool> ShowRewardedAsync(string placement = null)` | true only if the reward was earned |
| `HappyTime(float intensity = 0.5f)` | celebration hint, portals that support it use it |
| `bool Supports(PlatformFeature f)` | `Interstitial, Rewarded, HappyTime, CloudSave, User, Leaderboard, Purchase` (the last three are flags only in 0.1) |
| `AdOutcome LastAdOutcome`, `string LastAdReason` | what the last ad request really did (see below) |
| `GetString / SetString / DeleteKey` | synchronous string storage (portal data module or localStorage, PlayerPrefs in the Editor) |
| `event Action<bool> PauseChanged, MuteChanged` | tab hidden, portal pause, ads |

Pause and mute: `AudioListener.pause` covers Unity audio only. Audio you create in your own JavaScript
(a custom WebAudio graph) must listen to `MuteChanged` yourself.

## Portals

| id | SDK | Storage | Interstitial result | Rewarded | Unity build compression |
|---|---|---|---|---|---|
| `none` | - | localStorage | never shown | no | any (rides another build) |
| `poki` | `poki-sdk.js` | localStorage (about 1 MB mirrored, error logged above it) | `Undetermined`: `commercialBreak` gives no impression signal | yes | Disabled + hashed file names |
| `crazygames` | SDK v3 | portal data (one JSON item, 1 MiB; falls back to localStorage if "Progress Save" is off) | yes | yes | Brotli (CrazyGames supports only compressed builds) |
| `playgama` | Playgama Bridge | portal storage | yes (Bridge enforces 60 s) | yes (only the `rewarded` state grants) | Disabled (unknown, overridable) |
| `yandex` | `/sdk.js` | player data (90 writes / 5 min budget) | yes | yes | Disabled (unknown, overridable) |
| `gamedistribution` | `main.min.js` | localStorage | yes | yes (tick rewarded on the GD dashboard) | Disabled (unknown, overridable) |
| `gamepix` | SDK v3 | localStorage | `Undetermined` | yes | Disabled (unknown, overridable) |
| `gamemonetize` | `sdk.js` | localStorage | yes | no | Disabled (unknown, overridable) |

Per portal compression lives in `Web~/portals.json` and can be overridden per portal in the settings
asset. All portals together need at most two Unity builds (Disabled and Brotli); a portal with no
preference rides an existing build.

Ad results: the public methods return `bool`, `true` only for a confirmed impression / earned reward.
`Platform.LastAdOutcome` (`Shown`, `NotShown`, `Undetermined`) and `Platform.LastAdReason`
(`noFill`, `adblock`, `cooldown`, `notEnabled`, `notRewarded`, `error`, `busy`, `unsupported`, `unknown`) say what really happened;
CrazyGames error codes map to their own reasons.

Local ad testing: GameDistribution shows no ads off-portal; open the page with `?psdk_debug=1` (sets
`advertisementSettings.debug`) or call `gdsdk.openConsole()`. CrazyGames: `?useLocalSdk=true`. GamePix:
`?gpx_ad=success`. Poki: no official local mode.

Portal facts live in `Web~/portals.json` (single source of truth for the packager).

## Build Window

`Tools/Platform SDK/Build Window` is the in-Editor front end of the pipeline below; it adds no pipeline of its own.

1. **Max WebGL optimize**: the badge reads "Optimized" or "N settings differ" (live). The list shows every setting that would change (current -> target, and why). `Apply` asks once, saves the previous values to
   `Library/PlatformSdk/optimize-snapshot.json` (never committed) and applies them; `Revert` restores exactly those values (applying again keeps the ORIGINAL values). The table is `Editor/Optimize/OptimizeTable.cs`:
   its `Core` rows are the H5 release preset, `Extras` only run from the window.
2. **Portals**: one row per `portals.json` entry (enable, compression override, `gameId`), with the same validation the CLI uses shown inline; Build is disabled while an enabled portal is not fit to ship.
3. **Build & Package**: runs `PlatformBuild.Run` with a progress bar. Cancel stops at the next step (between Unity builds and between portals; the Unity build's own dialog cancels a build in flight), restores Player Settings and still writes the size report and manifest.
   The table is read from `size-report.json`: portal, compression, initial MB, zip MB, budget, gate. Per row: open the zip, copy its path; plus "Open dist folder".

### build-manifest.json (schema 1)

Written to `<out>/build-manifest.json` by every package run (window or CLI), including failed, over-budget and cancelled ones, so a reader never sees a stale file after a run reached packaging.

| Field | Meaning |
|---|---|
| `schemaVersion` | `1`; bumped only on a breaking change |
| `game`, `version` | `PlayerSettings.productName`, `bundleVersion` |
| `sdkVersion`, `unityVersion` | package version, `Application.unityVersion` |
| `commit` | `git rev-parse HEAD` of the project, `""` when not a git repo or git is missing |
| `timestampUtc` | `yyyy-MM-ddTHH:mm:ssZ` |
| `outDir` | absolute output folder |
| `exitCode`, `result` | `PlatformExitCode` value and name (`Ok`, `OverBudget`, `Cancelled`, ...) |
| `passed` | `true` only when `result` is `Ok` and every portal passed its gate |
| `portals[]` | `portal`, `compression` (`Disabled`/`Gzip`/`Brotli`, the Unity build it was packaged from), `initialBytes`, `totalBytes`, `zipBytes` (0 when no zip), `budgetBytes` (0 = none), `passed`, `message` (why it failed), `zip` (path relative to `outDir`, forward slashes; `""` when none) |

## Build and package

1. Open `Tools/Platform SDK/Select Settings`: enable portals, set `gameId` where required.
2. Optional, opt-in: `Tools/Platform SDK/Apply H5 Release Preset` (IL2CPP, Disk Size LTO, High stripping,
   explicitly thrown exceptions only, data caching, hashed file names, compression Disabled, no development build).
3. `Tools/Platform SDK/Build & Package All` (or `Package Only (last build)`).

Output in `dist/`: `dist/<portal>/` (index.html, `Build/`, `psdk-core.js`, `adapter-<portal>.js`) and
`dist/<game>-<portal>-<version>.zip`, then a size report (raw, gzip and brotli estimates per file; the
initial download is the brotli estimate for uncompressed builds). Over budget fails the run.

Batchmode:

```
Unity -batchmode -nographics -projectPath <p> -buildTarget WebGL \
  -executeMethod VanhTran.PlatformSdk.Editor.PlatformBuild.BuildAndPackageCli -quit \
  -portals poki,crazygames|all -out dist [-packageOnly] [-applyH5Preset]
```

`-portals all` (or no `-portals`) packages every portal enabled in `PlatformSdkSettings`; `portals.json` is the catalog. A portal with a missing, blank,
`REPLACE_WITH*` or malformed `gameId` fails before building (exit 7). `-listPortals -out dist` prints `PSDK_PORTALS [{id, enabled, compression, configured}]`
and writes `dist/portals.json`, so tooling never hard-codes the portal list. Each package run writes `dist/size-report.json` (per portal: initial and total bytes,
budget, pass/fail, zip path, per-file raw/gzip/brotli) and logs it as one `PSDK_SIZE_REPORT <json>` line. The only budget setting is `maxInitialMB`.

Exit codes: `0` ok, `2` bad arguments, `3` Unity build failed, `4` packaging failed, `5` over budget, `6` unknown/no portal, `7` invalid portal settings, `8` cancelled (Build Window only).

Compression is chosen per portal (table above): one Unity build per distinct mode, at most two for the
current catalog, reused by every portal sharing the mode. The Brotli build must be served with
`Content-Encoding: br` (CrazyGames does).

Portal SDK script tags are `async` so the Unity download starts at once and adapters wait for the global; a portal that needs a
synchronous tag says why in `portals.json` (`sdkSync` + `sdkSyncReason`: GamePix and Playgama). Poki requires hashed file names: the build
sets Name Files As Hashes for any build group containing it and the packager refuses a Poki zip without them. The zip is written only after
the size gate passes. A WebGL template you edited locally is never overwritten silently (the menu item forces it).

The WebGL template is copied into `Assets/WebGLTemplates/PlatformSdk` (Unity cannot load templates
from a package path) and refreshed whenever the packaged copy changes.

## JS adapter contract

`Web~/psdk-storage.js` (key-value mirror) and `Web~/psdk-core.js` define `window.PSDK`; an adapter `Web~/adapters/adapter-<id>.js` calls
`PSDK.register(adapter)`:

```js
{ id, features: ['interstitial','rewarded','happyTime','cloudSave'],
  init(ctx) -> Promise<{language?, mobile?, features?, storageQuotaBytes?}>,   // starts with the page, parallel to the Unity download
  loadingStart?(), loadingProgress?(p01), loadingFinished?(), gameplayStart?(), gameplayStop?(),
  interstitial?(placement) / rewarded?(placement) -> Promise<boolean | { outcome: 'shown'|'notShown'|'undetermined', reason? }>, happyTime?(x),
  storage?: { load() -> Promise<{key:string}>, save(snapshot) -> Promise } }
// ctx = { config, emit(name, value), log, waitFor(fn, ms), loadScript(url), setTimer, clearTimer, now }
```

Core defaults: localStorage storage (debounced, flushed on `pagehide` and when the tab hides), ads resolve
`false`, `visibilitychange` emits `pause`, minimum interstitial interval, ad hold limits (75 s interstitial, 180 s rewarded, plus a C# ceiling of 90 s / 200 s that always restores `Time.timeScale`, audio and pause) so a
portal SDK that never answers cannot freeze the game, ref-counted pause/mute over three separate sources (ad, platform, tab) with replay to late subscribers,
an init timeout that degrades (logged, no features reported) and still attaches the portal for ads and lifecycle when its SDK answers late.
Cloud-save portals (crazygames, yandex, playgama): init waits for the portal store (`cloudStorageTimeoutMs`, default 15 s) and the game never reads
from an empty buffer. If the store times out, rejects, or the adapter attaches only after its init timeout, the whole session runs on persisted
localStorage (logged as an error, `Platform.Info.StorageBackend == Local`) and the portal store is never merged into later.
Add a portal by adding an entry to `portals.json`, an adapter file, and a node test.

## Tests

- JS: `node --test --test-timeout=10000 "Tests~/js/*.test.mjs"` (fake portal SDKs). Always pass `--test-timeout`: a removed timeout must fail a test, not hang the runner.
- C#: Unity Test Runner, EditMode, assembly `VanhTran.PlatformSdk.Tests.Editor` (add the package to `testables`).

## Unverified

Open questions from the official-doc research (2026-12-06). Each is also marked `// UNVERIFIED` in the code where it matters:

1. CrazyGames: whether the 50 MB "initial download" is measured compressed or raw (the size report prints both).
2. Yandex, GameDistribution, GamePix, GameMonetize: compression / decompression-fallback handling and size caps (default Disabled, overridable).
3. GamePix: acceptance of a raw WebGL zip versus the `.gpx` plugin output.
4. GameMonetize: no rewarded API found; whether `onEvent` or `pauseGame/resumeGame` is authoritative (both are registered).
5. Poki: official local-QA method; Unity exception-support setting (their page contradicts itself); exact placement of the `<!-- poki include body -->` markers (wrapped around the page body here).
6. GameDistribution: numeric ad interval and payout minimum; `showAd()` resolve payload.
7. Playgama: return values of `show*()`, storage size limits, acceptance of `gameplay_started/stopped` (not used: `level_*` messages are), whether an empty `playgama-bridge-config.json` is accepted, value semantics of `PAUSE_STATE_CHANGED` / `AUDIO_STATE_CHANGED`.
8. Y8: not implemented in 0.1.
9. Yandex: `environment.tld`; exact `deviceInfo` fields; the `callbacks` wrapper key of the ad calls is taken from the docs example, not byte-checked.

Portal behaviour is also reasoned from vendor docs and SDK sources, not from a live portal review.

## License

MIT, see `LICENSE`.
