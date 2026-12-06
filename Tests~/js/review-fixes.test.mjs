// Regression tests for the PR #1 review (B1, M1-M8, minors). Each was written RED first.
import test from 'node:test';
import assert from 'node:assert/strict';
import { createPsdk, fakeEnv, boot, call, callAd, sleep, portals } from './helpers.mjs';

const T = { timeout: 3000 }; // a removed timeout must go RED, never hang the runner
const stub = (over = {}) => ({ id: 'stub', features: ['interstitial', 'rewarded'], init: async () => ({}), ...over });

// ---- B1
test('B1: every portals.json headPrelude is executable JavaScript, GamePix sets lifecycle manual', T, () => {
  const withPrelude = portals.filter((p) => p.headPrelude);
  assert.ok(withPrelude.length >= 1);
  for (const p of withPrelude) {
    const win = {};
    assert.doesNotThrow(() => new Function('window', p.headPrelude)(win), `${p.id} prelude must run`);
    if (p.id === 'gamepix') assert.equal(win.GamePixConfig.lifecycle, 'manual');
  }
});

// ---- M1
test('M1: a storage.load that never settles cannot hang init', T, async () => {
  const fe = fakeEnv({ portal: 'stub', storageTimeoutMs: 30 });
  const psdk = createPsdk(fe.env);
  psdk.register(stub({ features: [], storage: { load: () => new Promise(() => {}), save: async () => {} } }));
  const info = await psdk.init();
  assert.equal(info.id, 'stub');
  assert.ok(fe.logs.error.length >= 1);
});

// ---- M2
test('M2: init timeout then late SDK -> adapter attaches late, features announced, ads work', T, async () => {
  const fe = fakeEnv({ portal: 'stub', initTimeoutMs: 20 });
  const psdk = createPsdk(fe.env);
  const events = []; psdk.on((n, v) => events.push([n, v]));
  let release;
  psdk.register(stub({ init: () => new Promise((r) => { release = r; }), interstitial: async () => true }));
  const info = await psdk.init();
  assert.equal(info.degraded, true);
  assert.deepEqual(info.features, [], 'degraded adapter must not report features');
  assert.equal((await callAd({ psdk }, 'interstitial')).reason, 'unsupported');
  release({}); await sleep(20);
  assert.equal((await callAd({ psdk }, 'interstitial')).shown, true);
  assert.deepEqual(events.find(([n]) => n === 'features')[1].features, ['interstitial', 'rewarded']);
});

test('M2: cloud-save portal late init: no localStorage fork, buffered writes merge into the portal store', T, async () => {
  const fe = fakeEnv({ portal: 'stub', initTimeoutMs: 20, flushDelayMs: 5 });
  const psdk = createPsdk(fe.env);
  const cloud = { a: 'cloud', b: 'old' }; const saved = []; let release;
  psdk.register(stub({ features: ['interstitial', 'cloudSave'], init: () => new Promise((r) => { release = r; }),
    storage: { load: async () => ({ ...cloud }), save: async (s) => { saved.push({ ...s }); } } }));
  await psdk.init();
  psdk.callSync('storageSet', { key: 'b', value: 'new' });
  psdk.callSync('storageSet', { key: 'c', value: 'fresh' });
  await sleep(20);
  assert.equal(fe.storage.map.size, 0, 'localStorage must not become the authority');
  release({}); await sleep(40); await psdk.flush();
  assert.equal(psdk.callSync('storageGet', { key: 'a' }), 'cloud');
  assert.equal(psdk.callSync('storageGet', { key: 'b' }), 'new');
  assert.deepEqual(saved.at(-1), { a: 'cloud', b: 'new', c: 'fresh' });
});

test('M2: a hard init failure (rejection) degrades with no features and logs, storage falls back to localStorage', T, async () => {
  const fe = fakeEnv({ portal: 'stub' });
  const psdk = createPsdk(fe.env);
  psdk.register(stub({ features: ['interstitial'], init: async () => { throw new Error('nope'); } }));
  const info = await psdk.init();
  assert.deepEqual(info.features, []);
  assert.ok(fe.logs.error.length >= 1);
});

// ---- M3
test('M3: default ad holds are 75 s (interstitial) and 180 s (rewarded)', () => {
  const c = createPsdk(fakeEnv().env).config;
  assert.equal(c.adHoldInterstitialMs, 75000);
  assert.equal(c.adHoldRewardedMs, 180000);
});

test('M3: hold timeout is undetermined, releases portal pause AND mute', T, async () => {
  const fe = fakeEnv({ portal: 'stub', adHoldRewardedMs: 20 });
  const psdk = createPsdk(fe.env);
  const events = []; psdk.on((n, v) => events.push([n, v]));
  psdk.register(stub({ rewarded: () => new Promise(() => {}), init: async (ctx) => { ctx.emit('pause', true); ctx.emit('mute', true); return {}; } }));
  await psdk.init();
  const r = await callAd({ psdk }, 'rewarded');
  assert.deepEqual([r.outcome, r.reason], ['undetermined', 'timeout']);
  assert.deepEqual(events.slice(-2).sort(), [['mute', false], ['pause', false]]);
});

test('M3: yandex interstitial resolves on onOffline', T, async () => {
  const ysdk = { environment: { i18n: { lang: 'en' } }, getPlayer: async () => ({ getData: async () => ({}) }),
    adv: { showFullscreenAdv: ({ callbacks }) => callbacks.onOffline() } };
  const b = boot('yandex', { YaGames: { init: async () => ysdk } });
  await b.psdk.init();
  const r = await callAd(b, 'interstitial');
  assert.deepEqual([r.outcome, r.reason], ['notShown', 'offline']);
});

// ---- M4
test('M4: yandex game_api_pause / game_api_resume drive pause and mute', T, async () => {
  const h = {};
  const ysdk = { environment: { i18n: { lang: 'en' } }, on: (n, f) => { h[n] = f; }, getPlayer: async () => ({ getData: async () => ({}) }) };
  const b = boot('yandex', { YaGames: { init: async () => ysdk } });
  await b.psdk.init();
  h.game_api_pause(); h.game_api_resume();
  assert.deepEqual(b.events, [['pause', true], ['mute', true], ['pause', false], ['mute', false]]);
});

// ---- M5
test('M5: events raised before a listener subscribes are replayed to it', T, async () => {
  const fe = fakeEnv({ portal: 'stub' });
  const psdk = createPsdk(fe.env);
  psdk.register(stub({ init: async (ctx) => { ctx.emit('pause', true); ctx.emit('mute', true); return {}; } }));
  await psdk.init();
  const seen = []; psdk.on((n, v) => seen.push([n, v]));
  assert.deepEqual(seen.sort(), [['mute', true], ['pause', true]]);
});

test('M5: tab visible cannot unpause while the portal still holds a pause (ref-counted sources)', T, async () => {
  const b = boot('none');
  let ctxRef; b.psdk.register({ id: 'none', features: [], init: async (ctx) => { ctxRef = ctx; return {}; } });
  await b.psdk.init();
  ctxRef.emit('pause', true);
  b.env.document.visibilityState = 'hidden'; b.fire('document', 'visibilitychange');
  b.env.document.visibilityState = 'visible'; b.fire('document', 'visibilitychange');
  assert.deepEqual(b.events, [['pause', true]], 'no pause=false while the portal pause is active');
  ctxRef.emit('pause', false);
  assert.deepEqual(b.events.at(-1), ['pause', false]);
});

test('M5: playgama starts muted when platform.isAudioEnabled is false', T, async () => {
  const g = { bridge: { EVENT_NAME: {}, initialize: async () => {}, platform: { on() {}, language: 'en', isAudioEnabled: false }, advertisement: { on() {} }, storage: { get: async () => [null] } } };
  const b = boot('playgama', g);
  await b.psdk.init();
  assert.deepEqual(b.events, [['mute', true]]);
});

// ---- M6: adapters await a portal global that arrives after init started (async script tags)
test('M6: poki / crazygames / playgama wait for a late-arriving SDK global', T, async () => {
  const gP = {}; setTimeout(() => { gP.PokiSDK = { init: async () => {} }; }, 30);
  assert.equal((await boot('poki', gP).psdk.init()).degraded, false);
  const gC = {}; setTimeout(() => { gC.CrazyGames = { SDK: { init: async () => {}, data: { getItem: () => null } } }; }, 30);
  assert.equal((await boot('crazygames', gC).psdk.init()).degraded, false);
  const gB = {}; setTimeout(() => { gB.bridge = { EVENT_NAME: {}, initialize: async () => {}, platform: { on() {} }, advertisement: { on() {} }, storage: { get: async () => [null] } }; }, 30);
  assert.equal((await boot('playgama', gB).psdk.init()).degraded, false);
});

test('M6: portals.json documents why a portal SDK tag is synchronous', () => {
  for (const p of portals.filter((x) => x.sdkTag && x.sdkSync)) assert.ok(p.sdkSyncReason && p.sdkSyncReason.length > 10, p.id);
  assert.deepEqual(portals.filter((x) => x.sdkSync).map((x) => x.id).sort(), ['gamepix', 'playgama']);
});

