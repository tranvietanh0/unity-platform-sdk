/*
 * psdk-core.js - portal-agnostic runtime for VanhTran Platform SDK.
 * Defines window.PSDK. A portal adapter (adapter-<id>.js) registers itself with PSDK.register().
 * Contract: see README.md "JS adapter contract". The same file runs under node for tests.
 */
(function (root) {
  'use strict';

  var DEFAULTS = {
    portal: 'none', gameId: '', sdkUrl: '', minInterstitialSeconds: 30,
    flushDelayMs: 1000, storagePrefix: 'psdk:', scriptTimeoutMs: 8000, initTimeoutMs: 8000, adMaxHoldMs: 300000, debug: false
  };
  var MOBILE_UA = /Android|iPhone|iPad|iPod|Mobile/i;

  function createPsdk(env) {
    var config = Object.assign({}, DEFAULTS, env.config || {});
    var doc = env.document, win = env.window, nav = env.navigator || {};
    var log = env.console || console;
    var now = env.now || Date.now;
    var setTimer = env.setTimeout || setTimeout, clearTimer = env.clearTimeout || clearTimeout;
    if (win && win.location && /[?&]psdk_debug=1/.test(win.location.search || '')) config.debug = true;
    var adapters = {}, listeners = [];
    var adapter = null, info = null, initPromise = null;
    var adBusy = false, lastAdEnd = -Infinity;
    var storageQuota = 0;
    var backend = null, mirror = {}, dirty = false, saving = false, savePending = false, flushTimer = null;
    function emit(name, value) {
      listeners.forEach(function (fn) {
        try { fn(name, value); } catch (e) { log.error('[PSDK] event listener failed', e); }
      });
    }
    function waitFor(test, timeoutMs) {
      return new Promise(function (resolve, reject) {
        var started = now();
        (function poll() {
          var value = test();
          if (value) return resolve(value);
          if (now() - started > (timeoutMs || config.scriptTimeoutMs)) return reject(new Error('[PSDK] timed out waiting for portal SDK'));
          setTimer(poll, 25);
        })();
      });
    }
    function loadScript(url) {
      if (env.loadScript) return env.loadScript(url);
      return new Promise(function (resolve, reject) {
        var el = doc.createElement('script');
        el.src = url;
        el.onload = resolve;
        el.onerror = function () { reject(new Error('[PSDK] failed to load ' + url)); };
        doc.head.appendChild(el);
      });
    }
    function makeLocalBackend() {
      var prefix = config.storagePrefix, store = null;
      try { store = env.getLocalStorage ? env.getLocalStorage() : null; } catch (e) { log.error('[PSDK] localStorage blocked, progress will not persist', e); }
      if (!store) { log.error('[PSDK] localStorage unavailable, using memory only'); return { load: function () { return {}; }, save: function () {} }; }
      return {
        load: function () {
          var out = {};
          for (var i = 0; i < store.length; i++) {
            var k = store.key(i);
            if (k.indexOf(prefix) === 0) out[k.slice(prefix.length)] = store.getItem(k);
          }
          return out;
        },
        save: function (snapshot) {
          var stale = [];
          for (var i = 0; i < store.length; i++) {
            var k = store.key(i);
            if (k.indexOf(prefix) === 0 && !(k.slice(prefix.length) in snapshot)) stale.push(k);
          }
          stale.forEach(function (k) { store.removeItem(k); });
          Object.keys(snapshot).forEach(function (k) { store.setItem(prefix + k, snapshot[k]); });
        }
      };
    }
    function byteSize(obj) {
      return Object.keys(obj).reduce(function (n, k) { return n + k.length + String(obj[k]).length; }, 0);
    }
    function flush() {
      if (flushTimer !== null) { clearTimer(flushTimer); flushTimer = null; }
      if (!dirty || !backend) return Promise.resolve();
      if (saving) { savePending = true; return Promise.resolve(); }
      var bytes = byteSize(mirror);
      if (storageQuota && bytes > storageQuota) {
        log.error('[PSDK] storage is ' + bytes + ' bytes, over the ' + storageQuota + ' byte limit of portal "' + config.portal + '"; the portal may stop syncing it');
      }
      dirty = false; saving = true;
      var p;
      try { p = Promise.resolve(backend.save(Object.assign({}, mirror))); } catch (e) { p = Promise.reject(e); }
      return p.catch(function (e) { dirty = true; log.error('[PSDK] storage save failed', e); }).then(function () {
        saving = false;
        if (savePending) { savePending = false; return flush(); }
      });
    }
    function markDirty() {
      dirty = true;
      if (flushTimer === null) flushTimer = setTimer(function () { flushTimer = null; flush(); }, config.flushDelayMs);
    }
    function requireStorage() { if (!backend) throw new Error('[PSDK] storage used before init()'); }
    function safe(name, arg) {
      if (!adapter || typeof adapter[name] !== 'function') return;
      try { adapter[name](arg); } catch (e) { log.error('[PSDK] adapter.' + name + ' failed', e); }
    }
    async function doInit() {
      var a = adapters[config.portal];
      if (!a) throw new Error('[PSDK] no adapter registered for portal "' + config.portal + '"');
      var meta = {}, degraded = false, error = '';
      var ctx = { config: config, emit: emit, log: log, waitFor: waitFor, loadScript: loadScript, setTimer: setTimer, clearTimer: clearTimer, now: now };
      // A portal SDK that is blocked or offline can leave its promises pending forever: bound the wait.
      var initTimer, limit = new Promise(function (resolve, reject) {
        initTimer = setTimer(function () { reject(new Error('portal SDK init timed out after ' + config.initTimeoutMs + ' ms')); }, config.initTimeoutMs);
      });
      try { meta = (await Promise.race([Promise.resolve(a.init(ctx)), limit])) || {}; adapter = a; clearTimer(initTimer); } catch (e) {
        clearTimer(initTimer);
        degraded = true; error = String((e && e.message) || e);
        log.error('[PSDK] portal "' + config.portal + '" init failed, running degraded (no ads/portal storage)', e);
      }
      storageQuota = +meta.storageQuotaBytes || 0;
      backend = (adapter && adapter.storage) || makeLocalBackend();
      try { mirror = (await backend.load()) || {}; } catch (e) {
        log.error('[PSDK] portal storage load failed, using localStorage', e);
        backend = makeLocalBackend(); mirror = backend.load() || {};
      }
      if (doc && doc.addEventListener) doc.addEventListener('visibilitychange', onVisibility);
      if (win && win.addEventListener) win.addEventListener('pagehide', flush);
      info = {
        id: config.portal, degraded: degraded, error: error,
        features: adapter ? (meta.features || adapter.features || []) : [],
        language: meta.language || (nav.language || 'en').slice(0, 2).toLowerCase(),
        mobile: meta.mobile !== undefined ? !!meta.mobile : MOBILE_UA.test(nav.userAgent || '')
      };
      safe('loadingStart');
      return info;
    }
    function onVisibility() {
      var hidden = doc.visibilityState === 'hidden';
      emit('pause', hidden);
      if (hidden) flush();
    }
    function hasFeature(name) { return !!info && info.features.indexOf(name) >= 0; }
    // Adapters answer true/false or { outcome: 'shown'|'notShown'|'undetermined', reason? }. The core always
    // answers { shown, outcome, reason }; shown is true only for a confirmed impression (interstitial) or earned reward (rewarded).
    function verdict(outcome, reason) { return { shown: outcome === 'shown', outcome: outcome, reason: reason || '' }; }
    function normalize(r) {
      if (r === true) return verdict('shown');
      if (r === false || r === undefined || r === null) return verdict('notShown', 'unknown');
      return verdict(r.outcome === 'shown' || r.outcome === 'undetermined' ? r.outcome : 'notShown', r.reason);
    }

    async function showAd(kind, placement) {
      if (!hasFeature(kind) || !adapter || typeof adapter[kind] !== 'function') return verdict('notShown', 'unsupported');
      if (adBusy) { log.warn('[PSDK] ad request ignored: another ad is running'); return verdict('notShown', 'busy'); }
      if (kind === 'interstitial' && now() - lastAdEnd < config.minInterstitialSeconds * 1000) return verdict('notShown', 'cooldown');
      adBusy = true;
      var holdTimer;
      // Safety net: a portal SDK that never calls back must not freeze the game forever.
      var hold = new Promise(function (resolve) {
        holdTimer = setTimer(function () {
          log.error('[PSDK] ' + kind + ' gave no answer within ' + config.adMaxHoldMs + ' ms, releasing the game');
          emit('mute', false);
          resolve(verdict('undetermined', 'timeout'));
        }, config.adMaxHoldMs);
      });
      try { return normalize(await Promise.race([Promise.resolve(adapter[kind](placement || '')), hold])); } catch (e) {
        log.error('[PSDK] ' + kind + ' failed', e); return verdict('notShown', 'error');
      } finally { clearTimer(holdTimer); adBusy = false; lastAdEnd = now(); }
    }
    function init() { return initPromise || (initPromise = doInit()); }

    var asyncMethods = {
      init: init,
      loadingFinished: function () { safe('loadingFinished'); },
      gameplayStart: function () { safe('gameplayStart'); },
      gameplayStop: function () { safe('gameplayStop'); },
      happyTime: function (a) { if (hasFeature('happyTime')) safe('happyTime', a.intensity); },
      interstitial: function (a) { return showAd('interstitial', a.placement); },
      rewarded: function (a) { return showAd('rewarded', a.placement); }
    };
    var syncMethods = {
      info: function () { return JSON.stringify(info); },
      storageGet: function (a) { requireStorage(); return Object.prototype.hasOwnProperty.call(mirror, a.key) ? mirror[a.key] : null; },
      storageSet: function (a) { requireStorage(); mirror[a.key] = String(a.value); markDirty(); return null; },
      storageDelete: function (a) { requireStorage(); delete mirror[a.key]; markDirty(); return null; }
    };

    return {
      config: config,
      register: function (a) { adapters[a.id] = a; },
      configure: function (c) { Object.assign(config, c); },
      init: init,
      flush: flush,
      on: function (fn) { listeners.push(fn); },
      loadingProgress: function (p) { safe('loadingProgress', Math.max(0, Math.min(1, +p || 0))); },
      call: function (method, args) {
        var fn = asyncMethods[method];
        if (!fn) return Promise.reject(new Error('[PSDK] unknown method "' + method + '"'));
        return Promise.resolve().then(function () { return fn(args || {}); });
      },
      callSync: function (method, args) {
        var fn = syncMethods[method];
        if (!fn) throw new Error('[PSDK] unknown sync method "' + method + '"');
        return fn(args || {});
      }
    };
  }
  var api = { createPsdk: createPsdk, DEFAULTS: DEFAULTS };
  if (typeof module !== 'undefined' && module.exports) module.exports = api;
  if (root && root.document) {
    root.PSDK = createPsdk({
      window: root, document: root.document, navigator: root.navigator, console: root.console,
      config: root.PSDK_CONFIG, getLocalStorage: function () { return root.localStorage; }
    });
  }
})(typeof window !== 'undefined' ? window : (typeof globalThis !== 'undefined' ? globalThis : this));