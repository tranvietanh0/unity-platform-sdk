// Regression tests for the PR #1 round-2 review (N1-N4 and survivors). Each was written RED first.
import test from 'node:test';
import assert from 'node:assert/strict';
import { createPsdk, fakeEnv, boot, callAd, sleep } from './helpers.mjs';

const T = { timeout: 3000 };
const cloudStub = (over = {}) => ({ id: 'stub', features: ['interstitial', 'rewarded', 'cloudSave'], init: async () => ({}), ...over });
const infoOf = (psdk) => JSON.parse(psdk.callSync('info'));

// ---- N1: a slow cloud store is awaited by init, never served from an empty buffer
test('N1: slow cloud store: init waits, the game reads the remote save and never overwrites it', T, async () => {
  const fe = fakeEnv({ portal: 'stub', cloudStorageTimeoutMs: 500 });
  const psdk = createPsdk(fe.env); const saved = [];
  psdk.register(cloudStub({ storage: { load: async () => { await sleep(50); return { save: 'LEVEL_50' }; }, save: async (s) => { saved.push({ ...s }); } } }));
  await psdk.init();
  if (psdk.callSync('storageGet', { key: 'save' }) === null) psdk.callSync('storageSet', { key: 'save', value: 'LEVEL_1_NEW_PLAYER' });
  assert.equal(psdk.callSync('storageGet', { key: 'save' }), 'LEVEL_50');
  await psdk.flush();
  assert.ok(saved.every((s) => s.save === 'LEVEL_50'), 'the remote save was never overwritten');
  assert.equal(infoOf(psdk).storageBackend, 'portal');
});

test('N1: cloud load timeout adopts persisted localStorage for the whole session, a late answer is never merged', T, async () => {
  const fe = fakeEnv({ portal: 'stub', cloudStorageTimeoutMs: 20 });
  fe.storage.setItem('psdk:save', 'LOCAL_7');
  const psdk = createPsdk(fe.env); const saved = []; let release;
  psdk.register(cloudStub({ storage: { load: () => new Promise((r) => { release = r; }), save: async (s) => { saved.push({ ...s }); } } }));
  await psdk.init();
  assert.equal(infoOf(psdk).storageBackend, 'local');
  assert.ok(fe.logs.error.length >= 1);
  assert.equal(psdk.callSync('storageGet', { key: 'save' }), 'LOCAL_7');
  psdk.callSync('storageSet', { key: 'save', value: 'LOCAL_8' });
  await psdk.flush();
  assert.equal(fe.storage.getItem('psdk:save'), 'LOCAL_8', 'progress persists locally');
  release({ save: 'LEVEL_50' }); await sleep(30); await psdk.flush();
  assert.deepEqual(saved, [], 'nothing is ever written to the portal store');
  assert.equal(psdk.callSync('storageGet', { key: 'save' }), 'LOCAL_8');
});

test('N1: a rejected cloud load also falls back to local and says so', T, async () => {
  const fe = fakeEnv({ portal: 'stub' });
  const psdk = createPsdk(fe.env);
  psdk.register(cloudStub({ storage: { load: async () => { throw new Error('boom'); }, save: async () => {} } }));
  await psdk.init();
  assert.equal(infoOf(psdk).storageBackend, 'local');
});

// ---- N2: a late adapter attaches for ads and lifecycle only
test('N2: adapter init after the init timeout: ads and replayed lifecycle work, storage stays local', T, async () => {
  const fe = fakeEnv({ portal: 'stub', initTimeoutMs: 20, flushDelayMs: 5 });
  const psdk = createPsdk(fe.env); const saved = [], calls = []; let release;
  psdk.register(cloudStub({ init: () => new Promise((r) => { release = r; }), interstitial: async () => true,
    loadingStart: () => calls.push('loadingStart'), loadingFinished: () => calls.push('loadingFinished'), gameplayStart: () => calls.push('gameplayStart'),
    storage: { load: async () => ({ save: 'REMOTE' }), save: async (s) => { saved.push({ ...s }); } } }));
  await psdk.init();
  assert.equal(infoOf(psdk).storageBackend, 'local');
  await psdk.call('loadingFinished'); await psdk.call('gameplayStart');
  psdk.callSync('storageSet', { key: 'k', value: 'v' });
  release({}); await sleep(30); await psdk.flush();
  assert.deepEqual(saved, []);
  assert.equal(psdk.callSync('storageGet', { key: 'save' }), null);
  assert.equal(fe.storage.getItem('psdk:k'), 'v');
  assert.equal((await callAd({ psdk }, 'interstitial')).shown, true);
  assert.ok(calls.includes('loadingFinished') && calls.includes('gameplayStart'), 'late attach replays lifecycle: ' + calls);
});

test('N2: a portal global that appears after initTimeoutMs still attaches (waitFor outlives the init race)', T, async () => {
  const g = {}; setTimeout(() => { g.YaGames = { init: async () => ({ environment: { i18n: { lang: 'en' } }, getPlayer: async () => ({ getData: async () => ({}) }),
    adv: { showFullscreenAdv: ({ callbacks }) => callbacks.onClose(true) } }) }; }, 80);
  const b = boot('yandex', g, { initTimeoutMs: 20, scriptTimeoutMs: 300 });
  assert.equal((await b.psdk.init()).degraded, true);
  await sleep(150);
  assert.equal((await callAd(b, 'interstitial')).shown, true);
});

// ---- N3: ad, platform and tab are separate ref-counted sources
test('N3: platform audio off, then an ad opens and closes: the game stays muted', T, async () => {
  const h = {};
  const g = { bridge: { EVENT_NAME: { INTERSTITIAL_STATE_CHANGED: 'i', AUDIO_STATE_CHANGED: 'a' }, initialize: async () => {},
    platform: { on: (e, f) => { h[e] = f; }, isAudioEnabled: false }, storage: { get: async () => [null] },
    advertisement: { on: (e, f) => { h[e] = f; }, showInterstitial: () => {} } } };
  const b = boot('playgama', g);
  await b.psdk.init();
  const ad = callAd(b, 'interstitial'); await sleep(5); h.i('opened'); h.i('closed'); await ad;
  assert.deepEqual(b.events, [['mute', true]], 'no mute=false while the platform audio is off');
  h.a(true);
  assert.deepEqual(b.events.at(-1), ['mute', false]);
});

test('N3: pause sources ad, platform and tab are independent', T, async () => {
  const b = boot('none'); let c;
  b.psdk.register({ id: 'none', features: [], init: async (ctx) => { c = ctx; return {}; } });
  await b.psdk.init();
  c.emit('pause', true, 'platform'); c.emit('pause', true, 'ad'); c.emit('pause', false, 'ad');
  assert.deepEqual(b.events, [['pause', true]]);
  c.emit('pause', false, 'platform');
  assert.deepEqual(b.events, [['pause', true], ['pause', false]]);
});

// ---- survivors
test('survivor: poki commercialBreak throwing synchronously resets the ad state', T, async () => {
  const calls = [];
  const b = boot('poki', { PokiSDK: { init: async () => {}, gameplayStart: () => calls.push('start'), commercialBreak: () => { throw new Error('sync'); } } });
  await b.psdk.init();
  const r = await callAd(b, 'interstitial');
  assert.deepEqual([r.outcome, r.reason], ['notShown', 'error']);
  await b.psdk.call('gameplayStart');
  assert.deepEqual(calls, ['start'], 'gameplay events are not held back after the failed break');
});

test('survivor: playgama late close of a request that threw synchronously is ignored', T, async () => {
  const h = {};
  const g = { bridge: { EVENT_NAME: { INTERSTITIAL_STATE_CHANGED: 'i' }, initialize: async () => {}, platform: { on() {} }, storage: { get: async () => [null] },
    advertisement: { on: (e, f) => { h[e] = f; }, showInterstitial: () => { throw new Error('sync'); } } } };
  const b = boot('playgama', g);
  await b.psdk.init();
  await callAd(b, 'interstitial');
  h.i('closed');
  assert.deepEqual(b.events, [], 'a stale close must not unmute or resolve anything');
});

test('survivor: yandex budget exhausted: the timer sends the latest snapshot, a failing timer send is logged, final ignores the budget', T, async () => {
  const sets = []; const timers = []; let fail = false;
  const ysdk = { environment: { i18n: { lang: 'en' } }, getPlayer: async () => ({ getData: async () => ({}), setData: async (d, f) => { sets.push([JSON.parse(d.psdk), f]); if (fail) throw new Error('rate'); } }) };
  const b = boot('yandex', { YaGames: { init: async () => ysdk } }, {}, { setTimeout: (fn, ms) => { timers.push({ fn, ms }); return timers.length; }, clearTimeout() {} });
  await b.psdk.init();
  for (let i = 0; i < 90; i++) { b.psdk.callSync('storageSet', { key: 'k', value: String(i) }); await b.psdk.flush(); }
  assert.equal(sets.length, 90);
  b.psdk.callSync('storageSet', { key: 'k', value: 'latest' }); await b.psdk.flush();
  assert.equal(sets.length, 90, 'over budget: held back');
  const t = timers.at(-1); assert.ok(t.ms > 0);
  b.clock.t += 5 * 60 * 1000 + 10; fail = true;
  t.fn(); await sleep(10);
  assert.deepEqual(sets.at(-1), [{ k: 'latest' }, false], 'timer sent the latest snapshot');
  assert.ok(b.logs.error.some((e) => /setData failed|storage save failed/.test(String(e[0]))), 'failure surfaced');
  fail = false;
  for (let i = 0; i < 90; i++) { b.psdk.callSync('storageSet', { key: 'k', value: 'x' + i }); await b.psdk.flush(); }
  b.psdk.callSync('storageSet', { key: 'k', value: 'final' }); b.fire('window', 'pagehide'); await sleep(10);
  assert.deepEqual(sets.at(-1), [{ k: 'final' }, true], 'final flush ignores the budget');
});

test('survivor: deletions reach the backend and survive a reload', T, async () => {
  const fe = fakeEnv({ portal: 'stub', flushDelayMs: 5 });
  const psdk = createPsdk(fe.env); const diffs = [];
  psdk.register(cloudStub({ storage: { load: async () => ({ a: '1', b: '2' }), save: async (s, d) => { diffs.push([{ ...s }, d]); } } }));
  await psdk.init();
  psdk.callSync('storageDelete', { key: 'a' });
  await psdk.flush();
  assert.equal(psdk.callSync('storageGet', { key: 'a' }), null);
  assert.deepEqual(diffs.at(-1)[1].removed, ['a']);
  assert.deepEqual(diffs.at(-1)[0], { b: '2' });
});

test('N2: the default waitFor limit is above the init timeout so a slow async SDK tag can still attach', () => {
  const c = createPsdk({ config: {}, console }).config;
  assert.ok(c.scriptTimeoutMs > c.initTimeoutMs);
  assert.equal(c.cloudStorageTimeoutMs, 15000);
});
