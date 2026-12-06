// Regression tests for the PR #1 review (B1, M1-M8, minors). Each was written RED first.
import test from 'node:test';
import assert from 'node:assert/strict';
import { createPsdk, fakeEnv, boot, call, callAd, sleep, portals } from './helpers.mjs';

const T = { timeout: 3000 }; // a removed timeout must go RED, never hang the runner
const stub = (over = {}) => ({ id: 'stub', features: ['interstitial', 'rewarded'], init: async () => ({}), ...over });

// ---- minors
test('m1: poki rewarded false is notShown', T, async () => {
  const b = boot('poki', { PokiSDK: { init: async () => {}, rewardedBreak: async () => false } });
  await b.psdk.init();
  assert.equal((await callAd(b, 'rewarded')).outcome, 'notShown');
});

test('m2: a failed ad does not start the interstitial cooldown', T, async () => {
  const fe = fakeEnv({ portal: 'stub', minInterstitialSeconds: 30 });
  const psdk = createPsdk(fe.env); let n = 0;
  psdk.register(stub({ interstitial: async () => (n++ === 0 ? { outcome: 'notShown', reason: 'noFill' } : true) }));
  await psdk.init();
  assert.equal((await callAd({ psdk }, 'interstitial')).shown, false);
  assert.equal((await callAd({ psdk }, 'interstitial')).shown, true, 'not blocked by cooldown after a failure');
  assert.equal((await callAd({ psdk }, 'interstitial')).reason, 'cooldown', 'cooldown after a shown ad');
});

test('m3: adapter promise rejections from lifecycle calls are logged, not unhandled', T, async () => {
  const fe = fakeEnv({ portal: 'stub' });
  const psdk = createPsdk(fe.env);
  psdk.register(stub({ loadingFinished: () => Promise.reject(new Error('second game_ready')) }));
  await psdk.init();
  let unhandled = 0; const h = () => { unhandled++; }; process.on('unhandledRejection', h);
  await call({ psdk }, 'loadingFinished'); await sleep(20); process.off('unhandledRejection', h);
  assert.equal(unhandled, 0);
  assert.ok(fe.logs.error.some((e) => /loadingFinished/.test(String(e[0]))));
});

test('m4: yandex keeps the pending snapshot after a failed setData and retries from the timer; pagehide sends at once with flush', T, async () => {
  const sets = []; let fail = true; const timers = [];
  const ysdk = { environment: { i18n: { lang: 'en' } }, getPlayer: async () => ({ getData: async () => ({}), setData: async (d, f) => { sets.push([JSON.parse(d.psdk), f]); if (fail) throw new Error('rate'); } }) };
  const b = boot('yandex', { YaGames: { init: async () => ysdk } }, {}, { setTimeout: (fn, ms) => { timers.push({ fn, ms }); return timers.length; }, clearTimeout() {} });
  await b.psdk.init();
  b.psdk.callSync('storageSet', { key: 'k', value: '1' });
  await b.psdk.flush();
  assert.equal(sets.length, 1);
  fail = false;
  b.psdk.callSync('storageSet', { key: 'k', value: '2' });
  b.fire('window', 'pagehide'); await sleep(10);
  assert.deepEqual(sets.at(-1), [{ k: '2' }, true], 'final flush is immediate and uses flush=true');
});

test('m7: GD interstitial resolve is undetermined, not shown', T, async () => {
  const g = {}; g.gdsdk = { showAd: async () => {} };
  const b = boot('gamedistribution', g);
  await b.psdk.init();
  assert.equal((await callAd(b, 'interstitial')).outcome, 'undetermined');
});

test('m8: local storage flush writes only the changed keys', T, async () => {
  const b = boot('none');
  await b.psdk.init();
  for (let i = 0; i < 50; i++) b.psdk.callSync('storageSet', { key: 'k' + i, value: 'v' });
  await b.psdk.flush();
  let writes = 0; const orig = b.storage.setItem; b.storage.setItem = (k, v) => { writes++; return orig(k, v); };
  b.psdk.callSync('storageSet', { key: 'k7', value: 'changed' });
  await b.psdk.flush();
  assert.equal(writes, 1);
  assert.equal(b.storage.getItem('psdk:k7'), 'changed');
});

test('m11: playgama show*() throwing synchronously does not leave a stale request', T, async () => {
  const handlers = {};
  const g = { bridge: { EVENT_NAME: { INTERSTITIAL_STATE_CHANGED: 'i', REWARDED_STATE_CHANGED: 'r' }, initialize: async () => {},
    platform: { on() {} }, storage: { get: async () => [null] },
    advertisement: { on: (e, f) => { handlers[e] = f; }, showInterstitial: () => { throw new Error('sync'); }, showRewarded: () => { setTimeout(() => { handlers.r('rewarded'); handlers.r('closed'); }, 0); } } } };
  const b = boot('playgama', g);
  await b.psdk.init();
  const bad = await callAd(b, 'interstitial');
  assert.deepEqual([bad.outcome, bad.reason], ['notShown', 'error']);
  assert.equal((await callAd(b, 'rewarded')).shown, true, 'next request is not confused by stale state');
});

test('survivor: playgama loading progress is sent as 0..100', T, async () => {
  const seen = [];
  const g = { bridge: { EVENT_NAME: {}, initialize: async () => {}, setGameLoadingProgress: (p) => seen.push(p), platform: { on() {}, sendMessage() {} }, advertisement: { on() {} }, storage: { get: async () => [null] } } };
  const b = boot('playgama', g);
  await b.psdk.init();
  b.psdk.loadingProgress(0.5);
  assert.deepEqual(seen, [50]);
});

test('m6: poki replays the last gameplay event requested during an ad', T, async () => {
  let release; const calls = [];
  const g = { PokiSDK: { init: async () => {}, gameplayStart: () => calls.push('start'), gameplayStop: () => calls.push('stop'), commercialBreak: () => new Promise((r) => { release = r; }) } };
  const b = boot('poki', g);
  await b.psdk.init();
  const ad = callAd(b, 'interstitial');
  await call(b, 'gameplayStart');
  release(); await ad;
  assert.deepEqual(calls, ['start'], 'start requested during the ad is replayed after it');
});
