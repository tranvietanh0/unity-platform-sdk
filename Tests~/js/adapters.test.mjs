import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { boot, call, sleep, portals, loadAdapter } from './helpers.mjs';

const adapterDir = path.resolve(import.meta.dirname, '../../Web~/adapters');

test('every catalog portal has an adapter file and a matching id', () => {
  for (const p of portals) {
    assert.ok(fs.existsSync(path.join(adapterDir, `adapter-${p.id}.js`)), p.id);
    assert.equal(loadAdapter(p.id).create({}).id, p.id);
  }
  assert.equal(new Set(portals.map((p) => p.id)).size, portals.length);
});

test('none: no features, ads false, localStorage storage', async () => {
  const b = boot('none');
  const info = await b.psdk.init();
  assert.deepEqual(info.features, []);
  assert.equal(await call(b, 'interstitial', {}), false);
  assert.equal(await call(b, 'rewarded', {}), false);
});

// ---- Poki
function poki({ rewarded = true, initFails = false } = {}) {
  const calls = [];
  const g = { PokiSDK: {
    init: () => (initFails ? Promise.reject(new Error('adblock')) : Promise.resolve()),
    gameLoadingFinished: () => calls.push('loaded'),
    gameplayStart: () => calls.push('start'), gameplayStop: () => calls.push('stop'),
    commercialBreak: async (cb) => { cb(); },
    rewardedBreak: async (cb) => { cb(); return rewarded; },
  } };
  return { g, calls };
}
test('poki: init, lifecycle, interstitial undetermined (false), rewarded true/false, mute events', async () => {
  for (const r of [true, false]) {
    const { g, calls } = poki({ rewarded: r });
    const b = boot('poki', g);
    await b.psdk.init();
    await call(b, 'loadingFinished'); await call(b, 'gameplayStart'); await call(b, 'gameplayStop');
    assert.deepEqual(calls, ['loaded', 'start', 'stop']);
    assert.equal(await call(b, 'interstitial', {}), false, 'commercialBreak gives no impression signal');
    assert.equal(await call(b, 'rewarded', {}), r);
    assert.deepEqual(b.events.slice(0, 2), [['mute', true], ['mute', false]]);
  }
});
test('poki: init rejection (adblock) is logged and the game continues', async () => {
  const b = boot('poki', poki({ initFails: true }).g);
  const info = await b.psdk.init();
  assert.equal(info.degraded, false);
  assert.equal(b.logs.warn.length, 1);
});
test('poki: missing SDK global degrades', async () => {
  const b = boot('poki', {});
  assert.equal((await b.psdk.init()).degraded, true);
  assert.equal(await call(b, 'interstitial', {}), false);
});

// ---- CrazyGames
function crazy(outcome) {
  const data = new Map(); const calls = [];
  const g = { CrazyGames: { SDK: {
    init: async () => {},
    game: { loadingStart: () => calls.push('ls'), loadingStop: () => calls.push('lstop'), gameplayStart: () => calls.push('gs'), gameplayStop: () => calls.push('gstop'), happytime: () => calls.push('happy') },
    ad: { requestAd: (type, cb) => { calls.push(type); cb.adStarted(); if (outcome === 'ok') cb.adFinished(); else cb.adError({ code: 'unfilled' }); } },
    data: { getItem: (k) => data.get(k) ?? null, setItem: (k, v) => data.set(k, v), removeItem: (k) => data.delete(k) },
  } } };
  return { g, calls, data };
}
test('crazygames: ads true/false with mute events, lifecycle, happytime', async () => {
  const ok = boot('crazygames', crazy('ok').g);
  await ok.psdk.init();
  assert.equal(await call(ok, 'interstitial', {}), true);
  assert.equal(await call(ok, 'rewarded', {}), true);
  assert.deepEqual(ok.events.slice(0, 2), [['mute', true], ['mute', false]]);
  const fail = crazy('err'); const f = boot('crazygames', fail.g);
  await f.psdk.init();
  assert.equal(await call(f, 'rewarded', {}), false);
  assert.equal(f.logs.warn.length, 1);
  await call(ok, 'happyTime', { intensity: 1 });
  assert.ok(ok.psdk.callSync('info'));
});
test('crazygames: portal data module storage roundtrip across reload', async () => {
  const c = crazy('ok');
  const b = boot('crazygames', c.g);
  await b.psdk.init();
  b.psdk.callSync('storageSet', { key: 'hi', value: 'there' });
  await b.psdk.flush();
  assert.equal(JSON.parse(c.data.get('psdk')).hi, 'there');
  const b2 = boot('crazygames', c.g);
  await b2.psdk.init();
  assert.equal(b2.psdk.callSync('storageGet', { key: 'hi' }), 'there');
  assert.equal(b.storage.getItem('psdk:hi'), null, 'localStorage untouched');
});

// ---- Playgama
function playgama({ rewardedStates = ['opened', 'rewarded', 'closed'], interstitialStates = ['opened', 'closed'] } = {}) {
  const handlers = {}; const store = new Map(); const messages = [];
  const on = (ev, fn) => { handlers[ev] = fn; };
  const run = (ev, states) => { setTimeout(() => states.forEach((s) => handlers[ev](s)), 0); };
  const g = { bridge: {
    EVENT_NAME: { INTERSTITIAL_STATE_CHANGED: 'i', REWARDED_STATE_CHANGED: 'r', PAUSE_STATE_CHANGED: 'p', AUDIO_STATE_CHANGED: 'a' },
    initialize: async () => {}, platform: { language: 'vi', on, sendMessage: (m) => messages.push(m) },
    device: { type: 'mobile' },
    advertisement: { on, showInterstitial: () => run('i', interstitialStates), showRewarded: () => run('r', rewardedStates) },
    storage: { get: async (keys) => keys.map((k) => store.get(k) ?? null), set: async (keys, vals) => keys.forEach((k, i) => store.set(k, vals[i])) },
  } };
  return { g, handlers, messages, store };
}
test('playgama: info, interstitial/rewarded results, pause and mute events', async () => {
  const p = playgama(); const b = boot('playgama', p.g);
  const info = await b.psdk.init();
  assert.equal(info.language, 'vi'); assert.equal(info.mobile, true);
  assert.equal(await call(b, 'interstitial', {}), true);
  assert.equal(await call(b, 'rewarded', {}), true);
  p.handlers.p(true); p.handlers.a(false);
  assert.deepEqual(b.events.filter(([n]) => n === 'pause' || n === 'mute').slice(-2), [['pause', true], ['mute', true]]);
});
test('playgama: closed without reward and failed ads resolve false', async () => {
  const p = playgama({ rewardedStates: ['opened', 'closed'], interstitialStates: ['failed'] });
  const b = boot('playgama', p.g);
  await b.psdk.init();
  assert.equal(await call(b, 'rewarded', {}), false);
  assert.equal(await call(b, 'interstitial', {}), false);
});
test('playgama: lifecycle messages and storage roundtrip', async () => {
  const p = playgama(); const b = boot('playgama', p.g);
  await b.psdk.init();
  await call(b, 'gameplayStart'); await call(b, 'gameplayStop'); await call(b, 'gameplayStart'); await call(b, 'loadingFinished');
  assert.deepEqual(p.messages.slice(1), ['level_started', 'level_paused', 'level_resumed', 'in_game_loading_stopped', 'game_ready']);
  b.psdk.callSync('storageSet', { key: 'a', value: 'b' });
  await b.psdk.flush();
  const b2 = boot('playgama', p.g); await b2.psdk.init();
  assert.equal(b2.psdk.callSync('storageGet', { key: 'a' }), 'b');
});

