// psdk-core.js: portal-agnostic runtime, defines window.PSDK (adapters call PSDK.register). Needs psdk-storage.js first.
// Contract: README.md "JS adapter contract". The same file runs under node for tests.
(function (root) {
  'use strict';

  var Storage = (typeof module !== 'undefined' && module.exports && typeof require === 'function') ? require('./psdk-storage.js') : root.PsdkStorage;
  var DEFAULTS = {
    portal: 'none', gameId: '', sdkUrl: '', minInterstitialSeconds: 30, firstInterstitialDelayMs: 30000, flushDelayMs: 1000, storagePrefix: 'psdk:',
    scriptTimeoutMs: 30000, initTimeoutMs: 8000, cloudStorageTimeoutMs: 15000, adHoldInterstitialMs: 75000, adHoldRewardedMs: 180000, debug: false
  };
  var MOBILE_UA = /Android|iPhone|iPad|iPod|Mobile/i;

  function createPsdk(env) {
    var config = Object.assign({}, DEFAULTS, env.config || {});
    var doc = env.document, win = env.window, nav = env.navigator || {};
    var log = env.console || console, now = env.now || Date.now;
    var setTimer = env.setTimeout || setTimeout, clearTimer = env.clearTimeout || clearTimeout;
    if (win && win.location && /[?&]psdk_debug=1/.test(win.location.search || '')) config.debug = true;
    var storage = Storage.createStorage({ config: config, log: log, setTimer: setTimer, clearTimer: clearTimer, getLocalStorage: env.getLocalStorage });
    var adapters = {}, listeners = [], adapter = null, info = null, initPromise = null, ctx = null;
    var adBusy = false, lastAdEnd = -Infinity, pageStart = now(), life = { loadingFinished: false, gameplay: false };
    var sources = { pause: {}, mute: {} }, state = { pause: null, mute: null };

    function broadcast(name, value) { listeners.forEach(function (fn) { try { fn(name, value); } catch (e) { log.error('[PSDK] event listener failed', e); } }); }
    // pause/mute are ref-counted over their sources (ad, platform, tab): "false" goes out only when every source is clear.
    function setSource(channel, source, value) {
      sources[channel][source] = !!value;
      var any = Object.keys(sources[channel]).some(function (k) { return sources[channel][k]; });
      if ((state[channel] || false) === any) return;
      state[channel] = any;
      broadcast(channel, any);
    }
    // Adapters name the source: 'ad' (an ad is running) or 'platform' (the portal's own pause / audio setting, the default); 'tab' is the page visibility.
    function emit(name, value, source) { if (name === 'pause' || name === 'mute') setSource(name, source || 'platform', value); else broadcast(name, value); }
    function race(promise, ms, what) {
      return new Promise(function (resolve, reject) {
        var t = setTimer(function () { var e = new Error(what + ' timed out after ' + ms + ' ms'); e.timeout = true; reject(e); }, ms);
        Promise.resolve(promise).then(function (v) { clearTimer(t); resolve(v); }, function (e) { clearTimer(t); reject(e); });
      });
    }
    function waitFor(test, timeoutMs) {
      return new Promise(function (resolve, reject) {
        var waited = 0, limit = timeoutMs || config.scriptTimeoutMs;
        (function poll() {
          var value = test();
          if (value) return resolve(value);
          if (waited > limit) return reject(new Error('[PSDK] timed out waiting for portal SDK'));
          waited += 25; setTimer(poll, 25);
        })();
      });
    }
    function loadScript(url) {
      if (env.loadScript) return env.loadScript(url);
      return new Promise(function (resolve, reject) {
        var el = doc.createElement('script');
        el.src = url; el.onload = resolve; el.onerror = function () { reject(new Error('[PSDK] failed to load ' + url)); };
        doc.head.appendChild(el);
      });
    }
    function safe(name, arg) {
      if (!adapter || typeof adapter[name] !== 'function') return;
      var fail = function (e) { log.error('[PSDK] adapter.' + name + ' failed', e); };
      try { var r = adapter[name](arg); if (r && typeof r.then === 'function') r.then(null, fail); } catch (e) { fail(e); }
    }
    function isCloud(a) { return (a.features || []).indexOf('cloudSave') >= 0; }

    // Chooses the one authoritative store for the whole session. A portal store is awaited (bounded by cloudStorageTimeoutMs);
    // when it is unreachable the session runs on persisted localStorage and the portal store is never merged into later.
    async function setupStorage(a, mode, meta) {
      var quota = +meta.storageQuotaBytes || 0, local = storage.makeLocalBackend(), b = mode === 'ok' && a.storage ? a.storage : local, data;
      if (b !== local) {
        try { data = await race(Promise.resolve().then(function () { return b.load(); }), config.cloudStorageTimeoutMs, 'portal storage load'); } catch (e) {
          log.error('[PSDK] portal storage unavailable, using localStorage for this session', e);
          b = local;
        }
      }
      if (b === local) data = local.load();
      info.storageBackend = b === local ? 'local' : 'portal';
      storage.adopt(b, data || {}, quota);
    }

    function attachLate(a, meta) {
      adapter = a; info.degraded = false; info.error = '';
      // Storage is already the local one for this session, so a late portal does not advertise cloud saves.
      info.features = (meta.features || a.features || []).filter(function (f) { return f !== 'cloudSave'; });
      if (meta.language) info.language = meta.language;
      broadcast('features', { features: info.features });
      safe('loadingStart');
      if (life.loadingFinished) safe('loadingFinished');
      if (life.gameplay) safe('gameplayStart');
    }

    async function doInit() {
      var a = adapters[config.portal];
      if (!a) throw new Error('[PSDK] no adapter registered for portal "' + config.portal + '"');
      ctx = { config: config, emit: emit, log: log, waitFor: waitFor, loadScript: loadScript, setTimer: setTimer, clearTimer: clearTimer, now: now };
      var meta = {}, mode = 'ok', error = '';
      var initP = Promise.resolve().then(function () { return a.init(ctx); });
      try { meta = (await race(initP, config.initTimeoutMs, 'portal SDK init')) || {}; adapter = a; } catch (e) {
        mode = e.timeout ? 'timeout' : 'failed'; error = String((e && e.message) || e);
        log.error('[PSDK] portal "' + config.portal + '" init ' + mode + ', running degraded (a late SDK still attaches for ads and lifecycle, storage stays local)', e);
      }
      info = { id: config.portal, degraded: mode !== 'ok', error: error, features: adapter ? (meta.features || adapter.features || []) : [],
        language: meta.language || (nav.language || 'en').slice(0, 2).toLowerCase(),
        mobile: meta.mobile !== undefined ? !!meta.mobile : MOBILE_UA.test(nav.userAgent || ''), storageBackend: 'local' };
      await setupStorage(a, mode, meta);
      if (doc && doc.addEventListener) doc.addEventListener('visibilitychange', onVisibility);
      if (win && win.addEventListener) win.addEventListener('pagehide', function () { storage.flush(true); });
      safe('loadingStart');
      if (mode === 'timeout') initP.then(function (m) { attachLate(a, m || {}); }, function (e) { log.error('[PSDK] portal SDK init failed after the timeout', e); });
      return info;
    }

    function onVisibility() {
      var hidden = doc.visibilityState === 'hidden';
      setSource('pause', 'tab', hidden);
      if (hidden) storage.flush(true);
    }

    function hasFeature(name) { return !!info && info.features.indexOf(name) >= 0; }
    function verdict(outcome, reason) { return { shown: outcome === 'shown', outcome: outcome, reason: reason || '' }; }
    // Adapters answer true/false or { outcome, reason }; "shown" means a confirmed impression or an earned reward.
    function normalize(r) {
      if (r === true) return verdict('shown');
      if (!r) return verdict('notShown', 'unknown');
      return verdict(r.outcome === 'shown' || r.outcome === 'undetermined' ? r.outcome : 'notShown', r.reason);
    }

    async function showAd(kind, placement) {
      if (!hasFeature(kind) || !adapter || typeof adapter[kind] !== 'function') return verdict('notShown', 'unsupported');
      if (adBusy) { log.warn('[PSDK] ad request ignored: another ad is running'); return verdict('notShown', 'busy'); }
      // The minimum interval also covers the first interstitial (counted from page start); a negative delay means "use the default". Rewarded is never throttled.
      var firstDelay = config.firstInterstitialDelayMs < 0 ? DEFAULTS.firstInterstitialDelayMs : config.firstInterstitialDelayMs;
      if (kind === 'interstitial' && (now() - lastAdEnd < config.minInterstitialSeconds * 1000 || now() - pageStart < firstDelay)) return verdict('notShown', 'cooldown');
      adBusy = true;
      var holdMs = kind === 'rewarded' ? config.adHoldRewardedMs : config.adHoldInterstitialMs, holdTimer, result;
      // Safety net: a portal SDK that never calls back must not freeze the game.
      var hold = new Promise(function (resolve) {
        holdTimer = setTimer(function () {
          log.error('[PSDK] ' + kind + ' gave no answer within ' + holdMs + ' ms, releasing the game');
          setSource('pause', 'ad', false); setSource('mute', 'ad', false); resolve(verdict('undetermined', 'timeout'));
        }, holdMs);
      });
      try { result = normalize(await Promise.race([Promise.resolve(adapter[kind](placement || '')), hold])); } catch (e) {
        log.error('[PSDK] ' + kind + ' failed', e); result = verdict('notShown', 'error');
      } finally { clearTimer(holdTimer); adBusy = false; }
      if (result.outcome !== 'notShown') lastAdEnd = now();
      return result;
    }

    function init() { return initPromise || (initPromise = doInit()); }
    function ready() { if (!storage.ready()) throw new Error('[PSDK] storage used before init()'); return storage; }
    var asyncMethods = {
      init: init,
      loadingFinished: function () { life.loadingFinished = true; safe('loadingFinished'); },
      gameplayStart: function () { life.gameplay = true; safe('gameplayStart'); },
      gameplayStop: function () { life.gameplay = false; safe('gameplayStop'); },
      happyTime: function (a) { if (hasFeature('happyTime')) safe('happyTime', a.intensity); },
      interstitial: function (a) { return showAd('interstitial', a.placement); },
      rewarded: function (a) { return showAd('rewarded', a.placement); }
    };
    var syncMethods = {
      info: function () { return JSON.stringify(info); },
      storageGet: function (a) { return ready().get(a.key); },
      storageSet: function (a) { ready().set(a.key, a.value); return null; },
      storageDelete: function (a) { ready().del(a.key); return null; }
    };

    return {
      config: config,
      register: function (a) { adapters[a.id] = a; },
      configure: function (c) { Object.assign(config, c); },
      init: init,
      flush: function () { return storage.flush(false); },
      // New listeners get the last known pause/mute state, so early portal events (a preroll) are never lost.
      on: function (fn) { listeners.push(fn); Object.keys(state).forEach(function (k) { if (state[k] !== null) fn(k, state[k]); }); },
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
