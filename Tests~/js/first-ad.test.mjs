// v0.1.1: the minimum interstitial interval also covers the first ad.
import test from 'node:test';
import assert from 'node:assert/strict';
import { createPsdk, fakeEnv, callAd } from './helpers.mjs';

const T = { timeout: 3000 };
const stub = { id: 'stub', features: ['interstitial', 'rewarded'], init: async () => ({}), interstitial: async () => true, rewarded: async () => true };
async function boot(config) {
  const fe = fakeEnv({ portal: 'stub', ...config });
  const psdk = createPsdk(fe.env);
  psdk.register(stub);
  await psdk.init();
  return { psdk, fe };
}

test('first ad: an interstitial inside firstInterstitialDelayMs of page start is a cooldown, after it it is shown', T, async () => {
  const { psdk, fe } = await boot({ firstInterstitialDelayMs: 30000 });
  fe.clock.t += 29000;
  assert.equal((await callAd({ psdk }, 'interstitial')).reason, 'cooldown');
  fe.clock.t += 1500;
  assert.equal((await callAd({ psdk }, 'interstitial')).shown, true);
});

test('first ad: rewarded is never throttled', T, async () => {
  const { psdk } = await boot({ firstInterstitialDelayMs: 30000 });
  assert.equal((await callAd({ psdk }, 'rewarded')).shown, true);
});

test('first ad: the default is 30000 ms, a negative per-portal value falls back to it, 0 disables', T, async () => {
  assert.equal(createPsdk(fakeEnv().env).config.firstInterstitialDelayMs, 0, 'test env override');
  const neg = await boot({ firstInterstitialDelayMs: -1 });
  assert.equal((await callAd(neg, 'interstitial')).reason, 'cooldown');
  const off = await boot({ firstInterstitialDelayMs: 0 });
  assert.equal((await callAd(off, 'interstitial')).shown, true);
  assert.equal(createPsdk({ config: {}, console }).config.firstInterstitialDelayMs, 30000);
});
