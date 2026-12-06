import test from 'node:test';
import assert from 'node:assert/strict';
import { createPsdk, fakeEnv, boot, call, loadAdapter, portals } from './helpers.mjs';

// ---- every adapter must actually call its portal SDK init, exactly once (cocos-platform-sdk fix 144de17)
function countingFakes() {
  const n = { poki: 0, crazygames: 0, playgama: 0, yandex: 0 };
  const g = {
    PokiSDK: { init: async () => { n.poki++; } },
    CrazyGames: { SDK: { init: async () => { n.crazygames++; }, data: { getItem: () => null } } },
    bridge: {
      EVENT_NAME: {}, platform: { on() {}, language: 'en' }, advertisement: { on() {} }, device: {},
      initialize: async () => { n.playgama++; }, storage: { get: async () => [null] },
    },
    YaGames: { init: async () => { n.yandex++; return { environment: { i18n: { lang: 'en' } }, getPlayer: async () => ({ getData: async () => ({}) }) }; } },
    GamePix: { lifecycle: {}, events: { on() {} }, ads: {} },
    gdsdk: {}, sdk: {},
  };
  return { n, g };
}

test('init of every adapter is invoked exactly once, even when PSDK.init is called repeatedly', async () => {
  for (const { id } of portals) {
    const { n, g } = countingFakes();
    const b = boot(id, g);
    const info = await b.psdk.init();
    await call(b, 'init'); await b.psdk.init();
    assert.equal(info.degraded, false, `${id} degraded: ${info.error}`);
    if (id in n) assert.equal(n[id], 1, `${id} SDK init call count`);
    else if (id === 'gamedistribution' || id === 'gamemonetize') assert.equal(b.scripts.length, 1, `${id} loads its SDK script once`);
  }
});

test('ad safety timeout: an SDK that never calls back releases the game (adHoldRewardedMs)', { timeout: 3000 }, async () => {
  const fe = fakeEnv({ portal: 'stub', adHoldRewardedMs: 20 });
  const psdk = createPsdk(fe.env);
  psdk.register({ id: 'stub', features: ['rewarded'], init: async () => ({}), rewarded: () => new Promise(() => {}) });
  await psdk.init();
  assert.equal(await call({ psdk }, 'rewarded', {}), false);
  assert.equal(fe.logs.error.length, 1);
  assert.match(String(fe.logs.error[0][0]), /no answer within 20 ms/);
});

test('poki: storage over the 1 MB limit logs an error instead of silently stopping', async () => {
  const { g } = { g: { PokiSDK: { init: async () => {} } } };
  const b = boot('poki', g);
  await b.psdk.init();
  b.psdk.callSync('storageSet', { key: 'big', value: 'x'.repeat(1024 * 1024 + 10) });
  await b.psdk.flush();
  assert.equal(b.logs.error.length, 1);
  assert.match(String(b.logs.error[0][0]), /over the 1048576 byte portal limit/);
  assert.equal(b.storage.getItem('psdk:big').length, 1024 * 1024 + 10, 'still written');
});

test('yandex: setData is held at 90 calls per 5 minutes, latest snapshot wins and is sent when the window frees', async () => {
  let calls = 0; let last = null; const timers = [];
  const ysdk = { environment: { i18n: { lang: 'en' } }, getPlayer: async () => ({ getData: async () => ({}), setData: async (d) => { calls++; last = d; } }) };
  const b = boot('yandex', { YaGames: { init: async () => ysdk } }, {}, { setTimeout: (fn, ms) => { timers.push({ fn, ms }); return timers.length; }, clearTimeout() {} });
  await b.psdk.init();
  for (let i = 0; i < 95; i++) { b.psdk.callSync('storageSet', { key: 'k', value: String(i) }); await b.psdk.flush(); }
  assert.equal(calls, 90);
  const retry = timers.filter((t) => t.ms > 1000).at(-1);
  assert.ok(retry, 'a retry is scheduled for when the window frees');
  b.clock.t += 5 * 60 * 1000 + 5;
  retry.fn();
  assert.equal(calls, 91);
  assert.equal(JSON.parse(last.psdk).k, '94');
});

test('yandex: onError after onRewarded keeps the reward', async () => {
  const ysdk = { environment: { i18n: { lang: 'en' } }, getPlayer: async () => ({ getData: async () => ({}) }),
    adv: { showRewardedVideo: ({ callbacks }) => { callbacks.onOpen(); callbacks.onRewarded(); callbacks.onError(new Error('late')); } } };
  const b = boot('yandex', { YaGames: { init: async () => ysdk } });
  await b.psdk.init();
  assert.equal(await call(b, 'rewarded', {}), true);
});

test('crazygames: dataLimitExcedeed (upstream spelling) is logged as an error and rethrown to the core', async () => {
  const data = { getItem: () => null, setItem: () => { const e = new Error('x'); e.code = 'dataLimitExcedeed'; throw e; } };
  const b = boot('crazygames', { CrazyGames: { SDK: { init: async () => {}, data } } });
  await b.psdk.init();
  b.psdk.callSync('storageSet', { key: 'a', value: 'b' });
  await b.psdk.flush();
  const messages = b.logs.error.map((e) => String(e[0]));
  assert.ok(messages.some((m) => /data limit/.test(m)), messages.join('|'));
  assert.ok(messages.some((m) => /storage save failed/.test(m)));
});

test('gamedistribution: preloadAd names its format, non-object events are ignored, reward only from the event', async () => {
  const preloads = []; const g = {};
  g.gdsdk = { preloadAd: async (kind) => { preloads.push(kind); }, showAd: async () => { g.GD_OPTIONS.onEvent('[object Object]'); g.GD_OPTIONS.onEvent(null); } };
  const b = boot('gamedistribution', g);
  await b.psdk.init();
  g.GD_OPTIONS.onEvent({ name: 'SDK_READY' });
  assert.deepEqual(preloads, ['rewarded']);
  assert.equal(await call(b, 'rewarded', {}), false, 'resolved showAd alone is not a reward');
  assert.deepEqual(preloads, ['rewarded', 'rewarded']);
  assert.deepEqual(b.events, []);
});
