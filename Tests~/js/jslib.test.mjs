import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';

const src = fs.readFileSync(path.resolve(import.meta.dirname, '../../Plugins/WebGL/PlatformSdk.jslib'), 'utf8')
  .replace(/\{\{\{\s*makeDynCall\('vii',\s*'cb'\)\s*\}\}\}/g, 'cb');

function load(psdk) {
  const heap = new Map(); let next = 1; const results = [];
  const lib = {};
  const env = {
    LibraryManager: { library: lib }, mergeInto: (t, o) => Object.assign(t, o), autoAddDeps() {},
    lengthBytesUTF8: (s) => Buffer.byteLength(s), _malloc: () => next++, _free: (p) => heap.delete(p),
    stringToUTF8: (s, p) => heap.set(p, s), UTF8ToString: (p) => heap.get(p),
    window: { PSDK: psdk }, console: { error() {} }, PSDKBridge: {},
  };
  new Function(...Object.keys(env), src)(...Object.values(env));
  const bridge = env.PSDKBridge;
  Object.assign(bridge, lib.$PSDKBridge);
  bridge.resultCb = (id, ptr) => results.push([id, JSON.parse(heap.get(ptr))]);
  const str = (s) => { const p = next++; heap.set(p, s); return p; };
  return { lib, results, str };
}

test('m5: PSDK_Call with malformed JSON answers ok:false instead of leaving the request pending', () => {
  const { lib, results, str } = load({ call: async () => 1 });
  lib.PSDK_Call(7, str('interstitial'), str('{not json'));
  assert.equal(results.length, 1);
  assert.equal(results[0][0], 7);
  assert.equal(results[0][1].ok, false);
});

test('m5: PSDK_CallSync with malformed JSON returns null pointer', () => {
  const { lib, str } = load({ callSync: () => 'x' });
  assert.equal(lib.PSDK_CallSync(str('storageGet'), str('{bad')), 0);
});
