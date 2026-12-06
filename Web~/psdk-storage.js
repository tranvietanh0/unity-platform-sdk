/*
 * psdk-storage.js - in-memory key-value mirror with dirty-key tracking, debounced flush and pluggable backends.
 * Loaded before psdk-core.js. The same file runs under node for tests.
 */
(function (root) {
  'use strict';

  function createStorage(deps) {
    var config = deps.config, log = deps.log, setTimer = deps.setTimer, clearTimer = deps.clearTimer;
    var mirror = {}, changed = {}, removed = {}, bytes = 0, quota = 0;
    var backend = null, dirty = false, saving = false, savePending = false, timer = null;

    function size(k, v) { return k.length + String(v).length; }
    function recount() { bytes = Object.keys(mirror).reduce(function (n, k) { return n + size(k, mirror[k]); }, 0); }

    function makeLocalBackend() {
      var prefix = config.storagePrefix, store = null;
      try { store = deps.getLocalStorage ? deps.getLocalStorage() : null; } catch (e) { log.error('[PSDK] localStorage blocked, progress will not persist', e); }
      if (!store) { log.error('[PSDK] localStorage unavailable, using memory only'); return { volatile: true, load: function () { return {}; }, save: function () {} }; }
      return {
        load: function () {
          var out = {};
          for (var i = 0; i < store.length; i++) {
            var k = store.key(i);
            if (k.indexOf(prefix) === 0) out[k.slice(prefix.length)] = store.getItem(k);
          }
          return out;
        },
        save: function (snapshot, diff) {
          diff.changed.forEach(function (k) { store.setItem(prefix + k, snapshot[k]); });
          diff.removed.forEach(function (k) { store.removeItem(prefix + k); });
        }
      };
    }

    // Writes are only buffered (never persisted) while the real store is unreachable.
    function makeBufferBackend() { return { volatile: true, load: function () { return {}; }, save: function () {} }; }

    function schedule() {
      dirty = true;
      if (timer === null) timer = setTimer(function () { timer = null; flush(false); }, config.flushDelayMs);
    }

    function flush(final) {
      if (timer !== null) { clearTimer(timer); timer = null; }
      if (!dirty || !backend || backend.volatile) return Promise.resolve();
      if (saving) { savePending = true; return Promise.resolve(); }
      if (quota && bytes > quota) log.error('[PSDK] storage is ' + bytes + ' bytes, over the ' + quota + ' byte portal limit; the portal may stop syncing it');
      var diff = { changed: Object.keys(changed), removed: Object.keys(removed) };
      changed = {}; removed = {}; dirty = false; saving = true;
      var p;
      try { p = Promise.resolve(backend.save(Object.assign({}, mirror), diff, !!final)); } catch (e) { p = Promise.reject(e); }
      return p.catch(function (e) {
        log.error('[PSDK] storage save failed', e);
        diff.changed.forEach(function (k) { if (!(k in removed)) changed[k] = true; });
        diff.removed.forEach(function (k) { if (!(k in changed)) removed[k] = true; });
        dirty = true;
      }).then(function () { saving = false; if (savePending) { savePending = false; return flush(false); } });
    }

    // Takes over a loaded backend. Writes buffered while no backend was reachable win over the remote copy
    // and are flushed to it (so a late portal store is merged, never overwritten).
    function adopt(newBackend, data, newQuota) {
      var merged = Object.assign({}, data || {});
      Object.keys(changed).forEach(function (k) { merged[k] = mirror[k]; });
      Object.keys(removed).forEach(function (k) { delete merged[k]; });
      mirror = merged; backend = newBackend; quota = newQuota || 0; recount();
      if (Object.keys(changed).length || Object.keys(removed).length) schedule();
    }

    return {
      makeLocalBackend: makeLocalBackend, makeBufferBackend: makeBufferBackend, adopt: adopt, flush: flush,
      ready: function () { return !!backend; },
      setQuota: function (q) { quota = q || 0; },
      get: function (k) { return Object.prototype.hasOwnProperty.call(mirror, k) ? mirror[k] : null; },
      set: function (k, v) {
        v = String(v);
        bytes += size(k, v) - (k in mirror ? size(k, mirror[k]) : 0);
        mirror[k] = v; changed[k] = true; delete removed[k]; schedule();
      },
      del: function (k) {
        if (k in mirror) bytes -= size(k, mirror[k]);
        delete mirror[k]; delete changed[k]; removed[k] = true; schedule();
      }
    };
  }

  var api = { createStorage: createStorage };
  if (typeof module !== 'undefined' && module.exports) module.exports = api;
  if (root) root.PsdkStorage = api;
})(typeof window !== 'undefined' ? window : (typeof globalThis !== 'undefined' ? globalThis : this));
