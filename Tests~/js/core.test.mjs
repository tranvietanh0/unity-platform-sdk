import test from 'node:test';
import assert from 'node:assert/strict';
import { createPsdk, fakeEnv, boot, call, sleep } from './helpers.mjs';

const stubAdapter = (over = {}) => ({
  id: 'stub', features: ['interstitial', 'rewarded', 'happyTime'],
  init: async () => ({}), interstitial: async () => true, rewarded: async () => true, ...over,
});

test('init is idempotent, shares one promise and reports info', async () => {
  const fe = fakeEnv({ portal: 'stub' });
  const psdk = createPsdk(fe.env);
  let inits = 0;
  psdk.register(stubAdapter({ init: async () => { inits++; return { language: 'vi', mobile: true }; } }));
  const [a, b] = await Promise.all([call({ psdk }, 'init'), call({ psdk }, 'init')]);
  assert.equal(inits, 1);
  assert.deepEqual(a, b);
  assert.equal(a.language, 'vi');
  assert.equal(a.mobile, true);
  assert.deepEqual(a.features, ['interstitial', 'rewarded', 'happyTime']);
});

test('unknown portal rejects init, unknown method rejects', async () => {
  const psdk = createPsdk(fakeEnv({ portal: 'nope' }).env);
  await assert.rejects(call({ psdk }, 'init'), /no adapter registered/);
  await assert.rejects(call({ psdk }, 'bogus'), /unknown method/);
  assert.throws(() => psdk.callSync('bogus'), /unknown sync method/);
});

test('failed portal init degrades: error logged, ads resolve false, storage still works', async () => {
  const fe = fakeEnv({ portal: 'stub' });
  const psdk = createPsdk(fe.env);
  psdk.register(stubAdapter({ init: async () => { throw new Error('blocked'); } }));
  const info = await psdk.init();
  assert.equal(info.degraded, true);
  assert.match(info.error, /blocked/);
  assert.equal(fe.logs.error.length, 1);
  assert.equal(await call({ psdk }, 'interstitial', {}), false);
  psdk.callSync('storageSet', { key: 'a', value: '1' });
  assert.equal(psdk.callSync('storageGet', { key: 'a' }), '1');
});

test('default ads resolve false when the adapter has no ad support', async () => {
  const fe = fakeEnv({ portal: 'stub' });
  const psdk = createPsdk(fe.env);
  psdk.register({ id: 'stub', features: [], init: async () => ({}) });
  await psdk.init();
  assert.equal(await call({ psdk }, 'interstitial', {}), false);
  assert.equal(await call({ psdk }, 'rewarded', {}), false);
});

test('interstitial interval throttle: second ad inside the window is refused, allowed after it', async () => {
  const fe = fakeEnv({ portal: 'stub', minInterstitialSeconds: 30 });
  const psdk = createPsdk(fe.env);
  let shown = 0;
  psdk.register(stubAdapter({ interstitial: async () => { shown++; return true; } }));
  await psdk.init();
  assert.equal(await call({ psdk }, 'interstitial', {}), true);
  fe.clock.t += 10_000;
  assert.equal(await call({ psdk }, 'interstitial', {}), false);
  fe.clock.t += 21_000;
  assert.equal(await call({ psdk }, 'interstitial', {}), true);
  assert.equal(shown, 2);
});

test('rewarded is not throttled and a rejected ad resolves false with the error logged', async () => {
  const fe = fakeEnv({ portal: 'stub' });
  const psdk = createPsdk(fe.env);
  let n = 0;
  psdk.register(stubAdapter({ rewarded: async () => { if (n++ === 1) throw new Error('boom'); return true; } }));
  await psdk.init();
  assert.equal(await call({ psdk }, 'rewarded', {}), true);
  assert.equal(await call({ psdk }, 'rewarded', {}), false);
  assert.equal(fe.logs.error.length, 1);
});

test('overlapping ads: second request is refused while the first runs', async () => {
  const fe = fakeEnv({ portal: 'stub' });
  const psdk = createPsdk(fe.env);
  let release;
  psdk.register(stubAdapter({ rewarded: () => new Promise((r) => { release = r; }) }));
  await psdk.init();
  const first = call({ psdk }, 'rewarded', {});
  assert.equal(await call({ psdk }, 'rewarded', {}), false);
  release(true);
  assert.equal(await first, true);
});

test('visibilitychange emits pause and flushes storage', async () => {
  const b = boot('none');
  await b.psdk.init();
  b.psdk.callSync('storageSet', { key: 'k', value: 'v' });
  b.env.document.visibilityState = 'hidden';
  b.fire('document', 'visibilitychange');
  b.env.document.visibilityState = 'visible';
  b.fire('document', 'visibilitychange');
  assert.deepEqual(b.events, [['pause', true], ['pause', false]]);
  assert.equal(b.storage.getItem('psdk:k'), 'v'); // flushed synchronously on hide, before the debounce
});

test('storage: roundtrip, missing key is null, delete, debounce coalesces writes, pagehide flushes', async () => {
  const b = boot('none');
  await b.psdk.init();
  assert.equal(b.psdk.callSync('storageGet', { key: 'x' }), null);
  b.psdk.callSync('storageSet', { key: 'x', value: '1' });
  b.psdk.callSync('storageSet', { key: 'x', value: '2' });
  assert.equal(b.psdk.callSync('storageGet', { key: 'x' }), '2');
  assert.equal(b.storage.getItem('psdk:x'), null, 'not persisted before the debounce');
  await sleep(30);
  assert.equal(b.storage.getItem('psdk:x'), '2');
  b.psdk.callSync('storageDelete', { key: 'x' });
  b.psdk.callSync('storageSet', { key: 'y', value: 'z' });
  b.fire('window', 'pagehide');
  assert.equal(b.storage.getItem('psdk:x'), null);
  assert.equal(b.storage.getItem('psdk:y'), 'z');
});

test('storage persists across a reload (new core, same localStorage)', async () => {
  const first = boot('none');
  await first.psdk.init();
  first.psdk.callSync('storageSet', { key: 'save', value: '{"lvl":3}' });
  await first.psdk.flush();
  const second = boot('none', {}, {}, { getLocalStorage: () => first.storage });
  await second.psdk.init();
  assert.equal(second.psdk.callSync('storageGet', { key: 'save' }), '{"lvl":3}');
});

test('storage before init throws', () => {
  const psdk = createPsdk(fakeEnv().env);
  assert.throws(() => psdk.callSync('storageGet', { key: 'a' }), /before init/);
});

test('a failing portal save is logged and retried on the next write', async () => {
  const fe = fakeEnv({ portal: 'stub' });
  const psdk = createPsdk(fe.env);
  let fail = true; const saved = [];
  psdk.register(stubAdapter({ storage: { load: async () => ({}), save: async (s) => { if (fail) throw new Error('quota'); saved.push(s); } } }));
  await psdk.init();
  psdk.callSync('storageSet', { key: 'a', value: '1' });
  await psdk.flush();
  assert.equal(fe.logs.error.length, 1);
  fail = false;
  psdk.callSync('storageSet', { key: 'b', value: '2' });
  await psdk.flush();
  assert.deepEqual(saved, [{ a: '1', b: '2' }]);
});

test('loadingProgress is clamped and forwarded', async () => {
  const fe = fakeEnv({ portal: 'stub' });
  const psdk = createPsdk(fe.env);
  const seen = [];
  psdk.register(stubAdapter({ loadingProgress: (p) => seen.push(p) }));
  await psdk.init();
  psdk.loadingProgress(-1); psdk.loadingProgress(0.5); psdk.loadingProgress(7);
  assert.deepEqual(seen, [0, 0.5, 1]);
});
