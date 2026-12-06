import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';
import path from 'node:path';

const require = createRequire(import.meta.url);
const webDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../Web~');

export const { createPsdk } = require(path.join(webDir, 'psdk-core.js'));
export const loadAdapter = (id) => require(path.join(webDir, 'adapters', `adapter-${id}.js`));
export const portals = require(path.join(webDir, 'portals.json')).portals;

export function fakeStorage() {
  const map = new Map();
  return {
    map,
    get length() { return map.size; },
    key: (i) => [...map.keys()][i] ?? null,
    getItem: (k) => (map.has(k) ? map.get(k) : null),
    setItem: (k, v) => map.set(k, String(v)),
    removeItem: (k) => map.delete(k),
  };
}

export function fakeEnv(config = {}, extra = {}) {
  const listeners = { window: {}, document: {} };
  const logs = { error: [], warn: [] };
  const clock = { t: 1_000_000 };
  const add = (bucket) => (name, fn) => { (listeners[bucket][name] ||= []).push(fn); };
  const storage = fakeStorage();
  const scripts = [];
  return {
    logs, clock, listeners, storage, scripts,
    fire: (bucket, name) => (listeners[bucket][name] || []).forEach((fn) => fn()),
    env: {
      window: { addEventListener: add('window') },
      document: { visibilityState: 'visible', addEventListener: add('document') },
      navigator: { language: 'en-US', userAgent: 'Mozilla desktop' },
      console: { error: (...a) => logs.error.push(a), warn: (...a) => logs.warn.push(a), log() {} },
      now: () => clock.t,
      getLocalStorage: () => storage,
      loadScript: async (url) => { scripts.push(url); },
      config: { flushDelayMs: 5, scriptTimeoutMs: 200, firstInterstitialDelayMs: 0, ...config },
      ...extra,
    },
  };
}

/** Boots core + one adapter against a fake portal global. Returns handles for assertions. */
export function boot(id, globals = {}, config = {}, extra = {}) {
  const fe = fakeEnv({ portal: id, sdkUrl: `https://sdk.test/${id}.js`, gameId: 'game123', ...config }, extra);
  const psdk = createPsdk(fe.env);
  psdk.register(loadAdapter(id).create(globals));
  const events = [];
  psdk.on((name, value) => events.push([name, value]));
  return { ...fe, psdk, events, globals };
}

const AD_METHODS = ['interstitial', 'rewarded'];
/** Ads answer { shown, outcome, reason }; call() unwraps the bool, callAd() keeps the verdict. */
export const callAd = (b, method, args) => b.psdk.call(method, args || {});
export const call = async (b, method, args) => {
  const result = await b.psdk.call(method, args);
  return AD_METHODS.includes(method) ? result.shown : result;
};
export const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
