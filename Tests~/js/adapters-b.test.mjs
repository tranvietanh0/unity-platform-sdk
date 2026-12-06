import test from 'node:test';
import assert from 'node:assert/strict';
import { boot, call, callAd } from './helpers.mjs';

// ---- Yandex
function yandex({ close = true, reward = true, authed = true } = {}) {
  const data = {}; const calls = [];
  const ysdk = {
    environment: { i18n: { lang: 'ru' } }, deviceInfo: { isMobile: () => true },
    features: { LoadingAPI: { ready: () => calls.push('ready') }, GameplayAPI: { start: () => calls.push('start'), stop: () => calls.push('stop') } },
    getPlayer: async () => { if (!authed) throw new Error('guest'); return { getData: async () => ({ ...data }), setData: async (d) => Object.assign(data, d) }; },
    adv: {
      showFullscreenAdv: ({ callbacks }) => { callbacks.onOpen(); callbacks.onClose(close); },
      showRewardedVideo: ({ callbacks }) => { callbacks.onOpen(); if (reward) callbacks.onRewarded(); callbacks.onClose(true); },
    },
  };
  return { g: { YaGames: { init: async () => ysdk } }, calls, data };
}
test('yandex: info, lifecycle, ads, mute events', async () => {
  const y = yandex(); const b = boot('yandex', y.g);
  const info = await b.psdk.init();
  assert.equal(info.language, 'ru'); assert.equal(info.mobile, true);
  await call(b, 'loadingFinished'); await call(b, 'gameplayStart'); await call(b, 'gameplayStop');
  assert.deepEqual(y.calls, ['ready', 'start', 'stop']);
  assert.equal(await call(b, 'interstitial', {}), true);
  assert.equal(await call(b, 'rewarded', {}), true);
  assert.deepEqual(b.events[0], ['mute', true]);
});
test('yandex: not shown / not rewarded resolve false', async () => {
  const b = boot('yandex', yandex({ close: false, reward: false }).g);
  await b.psdk.init();
  assert.equal(await call(b, 'interstitial', {}), false);
  assert.equal(await call(b, 'rewarded', {}), false);
});
test('yandex: player data storage roundtrip, guest falls back to localStorage with a warning', async () => {
  const y = yandex(); const b = boot('yandex', y.g);
  await b.psdk.init();
  b.psdk.callSync('storageSet', { key: 'k', value: 'v' });
  await b.psdk.flush();
  assert.equal(JSON.parse(y.data.psdk).k, 'v');
  const guest = boot('yandex', yandex({ authed: false }).g);
  await guest.psdk.init();
  guest.psdk.callSync('storageSet', { key: 'k', value: 'v' });
  await guest.psdk.flush();
  assert.equal(guest.storage.getItem('psdk:k'), 'v');
  assert.equal(guest.logs.warn.length, 1);
});

// ---- GameDistribution
function gd({ rewardEvent = true, reject = false } = {}) {
  const g = {};
  g.gdsdk = { showAd: async (kind) => {
    if (reject) throw new Error('no ad');
    g.GD_OPTIONS.onEvent({ name: 'SDK_GAME_PAUSE' });
    if (kind === 'rewarded' && rewardEvent) g.GD_OPTIONS.onEvent({ name: 'SDK_REWARDED_WATCH_COMPLETE' });
    g.GD_OPTIONS.onEvent({ name: 'SDK_GAME_START' });
  } };
  return g;
}
test('gamedistribution: GD_OPTIONS before script load, pause/mute events, ad results', async () => {
  const g = gd(); const b = boot('gamedistribution', g);
  await b.psdk.init();
  assert.equal(g.GD_OPTIONS.gameId, 'game123');
  assert.deepEqual(b.scripts, ['https://sdk.test/gamedistribution.js']);
  assert.equal(await call(b, 'interstitial', {}), false, 'a resolved GD showAd is not an impression (undetermined)');
  assert.deepEqual(b.events.slice(0, 4), [['pause', true], ['mute', true], ['pause', false], ['mute', false]]);
  assert.equal(await call(b, 'rewarded', {}), true);
});
test('gamedistribution: no reward event or rejection -> false; missing gameId degrades', async () => {
  const noReward = boot('gamedistribution', gd({ rewardEvent: false })); await noReward.psdk.init();
  assert.equal(await call(noReward, 'rewarded', {}), false);
  const rej = boot('gamedistribution', gd({ reject: true })); await rej.psdk.init();
  assert.equal(await call(rej, 'interstitial', {}), false);
  const noId = boot('gamedistribution', gd(), { gameId: '' });
  assert.equal((await noId.psdk.init()).degraded, true);
});

// ---- GamePix
function gamepix({ success = true } = {}) {
  const calls = []; const handlers = {};
  const g = { GamePix: {
    lifecycle: { loading: (p) => calls.push(['loading', p]), loaded: () => calls.push('loaded'), gameStart: () => calls.push('start') },
    gameStop: () => calls.push('stop'), happyMoment: () => calls.push('happy'),
    events: { on: (n, fn) => { handlers[n] = fn; } },
    ads: { interstitial: async () => ({ success }), reward: async () => ({ success }) },
  } };
  return { g, calls, handlers };
}
test('gamepix: manual lifecycle config, progress, ads, pause/resume events', async () => {
  const p = gamepix(); const b = boot('gamepix', p.g);
  await b.psdk.init();
  b.psdk.loadingProgress(0.42);
  await call(b, 'loadingFinished'); await call(b, 'gameplayStart'); await call(b, 'gameplayStop'); await call(b, 'happyTime', { intensity: 1 });
  assert.deepEqual(p.calls, [['loading', 42], 'loaded', 'start', 'stop', 'happy']);
  assert.equal(await call(b, 'interstitial', {}), false, 'interstitial outcome is undetermined');
  assert.equal(await call(b, 'rewarded', {}), true);
  p.handlers.pause(); p.handlers.pause(); p.handlers.resume(); p.handlers.resume();
  assert.deepEqual(b.events.slice(0, 4), [['pause', true], ['mute', true], ['pause', false], ['mute', false]]);
});
test('gamepix: success=false resolves false', async () => {
  const b = boot('gamepix', gamepix({ success: false }).g);
  await b.psdk.init();
  assert.equal(await call(b, 'interstitial', {}), false);
  assert.equal(await call(b, 'rewarded', {}), false);
});

// ---- GameMonetize
function gamemonetize({ pauses = true } = {}) {
  const g = {};
  g.sdk = { showBanner: () => { if (!pauses) return; setTimeout(() => g.SDK_OPTIONS.onEvent({ name: 'SDK_GAME_PAUSE' }), 0); setTimeout(() => g.SDK_OPTIONS.onEvent({ name: 'SDK_GAME_START' }), 5); } };
  return g;
}
test('gamemonetize: ad ran (pause then start) -> true with events; interstitial only', async () => {
  const g = gamemonetize(); const b = boot('gamemonetize', g);
  const info = await b.psdk.init();
  assert.deepEqual(info.features, ['interstitial']);
  assert.equal(await call(b, 'interstitial', {}), true);
  assert.deepEqual(b.events, [['pause', true], ['mute', true], ['pause', false], ['mute', false]]);
  assert.equal(await call(b, 'rewarded', {}), false);
});
test('gamemonetize: no pause event within the grace period -> false', async () => {
  const b = boot('gamemonetize', gamemonetize({ pauses: false }));
  await b.psdk.init();
  b.psdk.configure({ minInterstitialSeconds: 0 });
  const started = Date.now();
  assert.equal(await call(b, 'interstitial', {}), false);
  assert.ok(Date.now() - started >= 2500);
});

test('gamepix: SDK absent at init -> manual lifecycle config is set before the script loads it', async () => {
  const p = gamepix(); const g = {}; const order = [];
  const b = boot('gamepix', g, {}, { loadScript: async () => { order.push(g.GamePixConfig && g.GamePixConfig.lifecycle); g.GamePix = p.g.GamePix; } });
  await b.psdk.init();
  assert.deepEqual(order, ['manual']);
});

test('ads answer a tri-state verdict: poki and gamepix interstitials are undetermined', async () => {
  const pk = boot('poki', { PokiSDK: { init: async () => {}, commercialBreak: async () => {}, rewardedBreak: async () => false } });
  await pk.psdk.init();
  assert.deepEqual(await callAd(pk, 'interstitial'), { shown: false, outcome: 'undetermined', reason: 'noImpressionSignal' });
  assert.equal((await callAd(pk, 'rewarded')).outcome, 'notShown');
  const gp = boot('gamepix', gamepix().g);
  await gp.psdk.init();
  assert.equal((await callAd(gp, 'interstitial')).outcome, 'undetermined');
  assert.equal((await callAd(gp, 'reward' === 'x' ? '' : 'rewarded')).outcome, 'shown');
});

test('crazygames: every vendor error code maps to its own reason', async () => {
  const codes = { unfilled: 'noFill', adblock: 'adblock', adCooldown: 'cooldown', adsDisabled: 'notEnabled', adsDisabledBasicLaunch: 'notEnabled', other: 'unknown', brandNew: 'unknown' };
  for (const [code, reason] of Object.entries(codes)) {
    const g = { CrazyGames: { SDK: { init: async () => {}, data: { getItem: () => null }, ad: { requestAd: (t, cb) => cb.adError({ code }) } } } };
    const b = boot('crazygames', g);
    await b.psdk.init();
    assert.deepEqual(await callAd(b, 'rewarded'), { shown: false, outcome: 'notShown', reason }, code);
  }
});

test('crazygames: data module disabled falls back to localStorage with an error log', async () => {
  const data = { getItem: () => { const e = new Error('off'); e.code = 'dataModuleDisabled'; throw e; }, setItem() { throw new Error('should not be used'); } };
  const b = boot('crazygames', { CrazyGames: { SDK: { init: async () => {}, data } } });
  await b.psdk.init();
  b.psdk.callSync('storageSet', { key: 'a', value: 'b' });
  await b.psdk.flush();
  assert.equal(b.storage.getItem('psdk:a'), 'b');
  assert.ok(b.logs.error.some((e) => /Progress Save/.test(String(e[0]))));
});

test('gamemonetize: onEvent and pauseGame/resumeGame feed one idempotent switch', async () => {
  const g = { sdk: { showBanner() {} } };
  const b = boot('gamemonetize', g);
  await b.psdk.init();
  g.SDK_OPTIONS.pauseGame(); g.SDK_OPTIONS.onEvent({ name: 'SDK_GAME_PAUSE' }); g.SDK_OPTIONS.resumeGame(); g.SDK_OPTIONS.onEvent({ name: 'SDK_GAME_START' });
  assert.deepEqual(b.events, [['pause', true], ['mute', true], ['pause', false], ['mute', false]]);
});

test('poki: gameplay events are held while an ad runs (no SDK events during an ad) and replayed after', async () => {
  let release; const calls = [];
  const g = { PokiSDK: { init: async () => {}, gameplayStart: () => calls.push('start'), gameplayStop: () => calls.push('stop'), commercialBreak: () => new Promise((r) => { release = r; }) } };
  const b = boot('poki', g);
  await b.psdk.init();
  const ad = callAd(b, 'interstitial');
  await call(b, 'gameplayStart'); await call(b, 'gameplayStop');
  release(); await ad;
  await call(b, 'gameplayStart');
  assert.deepEqual(calls, ['stop', 'start'], 'events requested during the ad are replayed after it');
});

test('init timeout: a portal SDK that never answers degrades instead of hanging', async () => {
  const b = boot('poki', { PokiSDK: { init: () => new Promise(() => {}) } }, { initTimeoutMs: 20 });
  const info = await b.psdk.init();
  assert.equal(info.degraded, true);
  assert.match(info.error, /timed out/);
});
