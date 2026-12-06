// adapter-yandex: Yandex Games SDK (https://yandex.com/dev/games/doc/en/sdk/). /sdk.js is served by Yandex.
(function (root) {
  'use strict';

  var STORE_KEY = 'psdk';
  var SET_DATA_BUDGET = 90; // player.setData allows 100 calls per 5 minutes; keep 10 spare
  var SET_DATA_WINDOW_MS = 5 * 60 * 1000;

  function create(g) {
    var ctx = null, ysdk = null;

    function showFullscreen() {
      return new Promise(function (resolve) {
        // UNVERIFIED: the wrapper key "callbacks" is from memory; the fetched doc lists only the callback names.
        ysdk.adv.showFullscreenAdv({ callbacks: {
          onOpen: function () { ctx.emit('mute', true, 'ad'); },
          onClose: function (wasShown) { ctx.emit('mute', false, 'ad'); resolve(wasShown ? { outcome: 'shown' } : { outcome: 'notShown', reason: 'cooldown' }); },
          onError: function (e) { ctx.log.warn('[PSDK] Yandex interstitial error', e); ctx.emit('mute', false, 'ad'); resolve({ outcome: 'notShown', reason: 'error' }); },
          onOffline: function () { ctx.emit('mute', false, 'ad'); resolve({ outcome: 'notShown', reason: 'offline' }); }
        } });
      });
    }

    function showRewarded() {
      return new Promise(function (resolve) {
        var rewarded = false;
        ysdk.adv.showRewardedVideo({ callbacks: {
          onOpen: function () { ctx.emit('mute', true, 'ad'); },
          onRewarded: function () { rewarded = true; },
          onClose: function () { ctx.emit('mute', false, 'ad'); resolve(rewarded ? { outcome: 'shown' } : { outcome: 'notShown', reason: 'notRewarded' }); },
          // onRewarded alone decides the reward: an onError after it must not take the reward away.
          onError: function (e) { ctx.log.warn('[PSDK] Yandex rewarded error', e); ctx.emit('mute', false, 'ad'); resolve(rewarded ? { outcome: 'shown' } : { outcome: 'notShown', reason: 'error' }); }
        } });
      });
    }

    // player.setData: at most 90 calls per 5 minutes, the latest snapshot wins, a failed send keeps the snapshot pending.
    function makeStorage(player) {
      var sent = [], pending = null, timer = null;
      function drain(final) {
        if (!pending) return undefined;
        var t = ctx.now();
        while (sent.length && t - sent[0] >= SET_DATA_WINDOW_MS) sent.shift();
        if (!final && sent.length >= SET_DATA_BUDGET) {
          if (timer === null) timer = ctx.setTimer(function () { timer = null; Promise.resolve(drain(false)).catch(function (e) { ctx.log.error('[PSDK] Yandex setData failed', e); }); }, sent[0] + SET_DATA_WINDOW_MS - t + 1);
          return undefined;
        }
        var snapshot = pending, data = {};
        data[STORE_KEY] = JSON.stringify(snapshot);
        pending = null;
        // At unload the data must go out now: flush=true, even over the soft budget.
        return Promise.resolve(player.setData(data, !!final)).then(function () { sent.push(t); }, function (e) {
          if (!pending) pending = snapshot;
          throw e;
        });
      }
      return {
        load: function () {
          return player.getData([STORE_KEY]).then(function (data) { return data && data[STORE_KEY] ? JSON.parse(data[STORE_KEY]) : {}; });
        },
        save: function (snapshot, diff, final) { pending = snapshot; return drain(final); }
      };
    }

    var adapter = {
      id: 'yandex',
      features: ['interstitial', 'rewarded', 'cloudSave'],
      storage: null,
      init: function (c) {
        ctx = c;
        return ctx.waitFor(function () { return g.YaGames; }).then(function () { return g.YaGames.init(); }).then(function (sdk) {
          ysdk = sdk;
          // Startup ads run without callbacks: these events are the only pause/resume signal (docs 6.2).
          if (typeof ysdk.on === 'function') {
            ysdk.on('game_api_pause', function () { ctx.emit('pause', true); ctx.emit('mute', true); });
            ysdk.on('game_api_resume', function () { ctx.emit('pause', false); ctx.emit('mute', false); });
          }
          return Promise.resolve(ysdk.getPlayer()).then(function (player) { adapter.storage = makeStorage(player); }, function (e) {
            ctx.log.warn('[PSDK] Yandex getPlayer failed, using localStorage', e);
          });
        }).then(function () {
          var lang = ysdk.environment && ysdk.environment.i18n && ysdk.environment.i18n.lang;
          // UNVERIFIED: deviceInfo fields were not in the fetched docs; isMobile() is from memory.
          var mobile = ysdk.deviceInfo && typeof ysdk.deviceInfo.isMobile === 'function' ? ysdk.deviceInfo.isMobile() : undefined;
          return { language: lang, mobile: mobile };
        });
      },
      loadingFinished: function () { if (ysdk.features.LoadingAPI) ysdk.features.LoadingAPI.ready(); },
      gameplayStart: function () { if (ysdk.features.GameplayAPI) ysdk.features.GameplayAPI.start(); },
      gameplayStop: function () { if (ysdk.features.GameplayAPI) ysdk.features.GameplayAPI.stop(); },
      interstitial: showFullscreen,
      rewarded: showRewarded
    };
    return adapter;
  }

  if (typeof module !== 'undefined' && module.exports) module.exports = { create: create };
  if (root && root.PSDK) root.PSDK.register(create(root));
})(typeof window !== 'undefined' ? window : globalThis);
