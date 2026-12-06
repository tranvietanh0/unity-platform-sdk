# AI guide: rules for writing a game on the Platform SDK

You are writing a Unity WebGL game that will be published on several H5 portals from one build.
Follow these rules exactly; portal QA rejects games that break them.

## Call order (never reorder)

1. `await Platform.InitAsync();` in the very first scene, before anything reads storage or shows an ad.
2. Load the game (assets, scenes).
3. `Platform.LoadingFinished();` once, when the first playable frame is ready.
4. `Platform.GameplayStart();` on the player's first input and every time play resumes (Poki wants it on first input, not on load); `Platform.GameplayStop();` when a menu,
   pause screen or level-complete screen opens. Calling twice in a row is safe.
5. Ads only at natural breaks (see below). Never during active gameplay.

Calling any API before `InitAsync` completes logs an error and does nothing.

## Never

- Never call a portal SDK directly (no `PokiSDK`, `CrazyGames`, `ysdk`, ...). Only `Platform`.
- Never write `PlayerPrefs`, `localStorage` or files for progress. Use `Platform.SetString/GetString`
  (one JSON string per key is fine; keep the total small, Poki mirrors only about 1 MB).
- Never pause audio or set `Time.timeScale` around ads yourself: the SDK does it and restores the old values.
  Never call `GameplayStop/Start` around an ad: automatic.
- Never add external links, "more games" buttons, social links, rating prompts, own ad networks,
  analytics endpoints or any other network request to a non-portal host. Portals block or reject them.
- Never assume a feature exists. Check `Platform.Supports(PlatformFeature.Rewarded)` before showing a reward button.
- Never block on an ad. `ShowInterstitialAsync` / `ShowRewardedAsync` are `await`ed and always return a bool.

## Ad etiquette

- Interstitial: only between levels or after a failure, never in the first 30 seconds, never twice in a row,
  never on a button the player just pressed to continue the action. The SDK refuses interstitials that come too
  early (minimum interval), then returns `false`: ignore it and carry on.
- Rewarded: only after an explicit player choice ("Watch ad to revive"). Grant the reward only when
  `ShowRewardedAsync` returns `true`. If `false`, do nothing and keep the player where they were.
- Pass a short placement name (`"level_end"`, `"revive"`) so portals can report per placement.
- Poki cannot tell whether an interstitial ran, so its interstitial returns `false`. Never gate game logic
  on the interstitial result; only rewarded results carry meaning.

## Audio

`AudioListener.pause` (done by the SDK during ads) covers Unity audio. If you create audio outside Unity
(your own WebAudio in a jslib), subscribe to `Platform.MuteChanged` and `Platform.PauseChanged` and silence it.
Do not start music before the first user input (browser autoplay rules).

## Size and loading

- Keep the initial download small: 50 MB desktop and 20 MB mobile are the strictest portal limits.
  Prefer few large atlases, compressed audio, no unused packages. Check the size report after every build.
- No full screen splash images from your own assets in the template; the template draws a plain progress bar.

## Mobile

Support touch and a portrait or landscape layout that never needs a keyboard. Never rely on hover.
Never request fullscreen or pointer lock yourself on load.

## Checklist before shipping

- [ ] `InitAsync` first, `LoadingFinished` once, `GameplayStart/Stop` correct on every screen
- [ ] No portal SDK reference, no `PlayerPrefs`, no external URL in the project
- [ ] Rewarded reward granted only on `true`
- [ ] Works with ads unavailable (`Supports` false and ad calls returning false)
- [ ] `Tools/Platform SDK/Build & Package All` ends with exit code 0 (size budget respected)

## Exceptions in WebGL builds

The H5 release preset uses `ExplicitlyThrownExceptionsOnly`. Exception support `None` aborts the player on a throw, so a
`catch` never runs. With the preset an explicit `throw` is catchable but a hardware fault (null dereference, index out of
range, divide by zero) is not: never use `catch` to recover from those, validate inputs and check for null instead.
The SDK itself only catches exceptions that code throws explicitly (provider and init failures).

## Build Window and manifest (0.2.0)

- Optimizing WebGL settings: add a row to `Editor/Optimize/OptimizeTable.cs`. **Safe** = cannot change visuals or behavior (one-click default, CLI `-applyH5Preset`). Anything that can goes **Aggressive** with a `warning` naming the concrete risk; the table test fails an Aggressive row without one. Never set these settings in game code: two owners fight.
- A project opts into Aggressive rows by ticking them in the window; ticks live in the committed `ProjectSettings/PlatformSdkOptimize.json` (`{"version":1,"aggressive":["<row id>", ...]}`). Row ids and risks are in the README.
- Each row captures and restores only its own fields (never whole assets or instance ids); Revert skips a row whose value changed since Apply.
- Build Window code (`Editor/Window`) must stay a view: logic goes to `OptimizeService`, `PortalChecklist`, `BuildService`; a test pins this (no EditorPrefs, no EditorUtility except dialogs, no engine calls).
- Tooling reads `<out>/build-manifest.json` (schema in README; written by every run, stale ones are deleted first) and `size-report.json`, never the Console log.
